using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using StreamStudio.App.Shell;
using StreamStudio.Core.Presentation.Recording;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Studio;

namespace StreamStudio.App.Recording;

/// <summary>
/// The window that records a sound (0.13.0). The recorder session does all the work and knows what the window should
/// show; this only draws <see cref="RecorderSession.View"/> and passes on what she presses.
/// </summary>
internal sealed partial class RecorderWindow : Window
{
    private static readonly TimeSpan TickEvery = TimeSpan.FromMilliseconds(50);

    // How long after a preview should have finished the Play button goes back to saying Play.
    private static readonly TimeSpan PreviewSlack = TimeSpan.FromMilliseconds(150);

    private readonly RecorderSession _session;
    private readonly ILogger _logger;
    private readonly DispatcherTimer _tick;
    private readonly DispatcherTimer _previewEnds;
    private readonly Brush _problemBrush;
    private readonly Brush _softBrush;
    private readonly Geometry _circle;
    private readonly Geometry _square;
    private int _refreshQueued;
    private bool _updating;
    private bool _updatingGroups;
    private bool _hostClosing;
    private bool _closed;
    private bool _ticking;
    private RecorderView? _shown;
    private SoundPlayer? _player;
    private MemoryStream? _previewData;
    private bool _previewing;

    public RecorderWindow(RecorderSession session, ILogger logger)
    {
        _session = session;
        _logger = logger;
        InitializeComponent();

        _problemBrush = (Brush)FindResource("Problem");
        _softBrush = (Brush)FindResource("InkSoft");
        _circle = (Geometry)FindResource("CircleIcon");
        _square = (Geometry)FindResource("SquareIcon");

        Title = RecorderPresenter.Title;
        TitleText.Text = RecorderPresenter.Title;
        AutomationProperties.SetName(CloseButton, RecorderPresenter.CloseName);
        HeadphonesHint.Text = RecorderPresenter.HeadphonesHint;
        StartLabel.Text = RecorderPresenter.StartLabel;
        EndLabel.Text = RecorderPresenter.EndLabel;
        AutomationProperties.SetName(StartSlider, RecorderPresenter.StartLabel);
        AutomationProperties.SetName(EndSlider, RecorderPresenter.EndLabel);
        NameLabel.Text = RecorderPresenter.NameLabel;
        AutomationProperties.SetName(NameBox, RecorderPresenter.NameLabel);
        NameBox.MaxLength = RecordingNames.MaxLength;
        AgainButton.Content = RecorderPresenter.RecordAgainLabel;
        DiscardButton.Content = RecorderPresenter.DiscardLabel;
        ConfirmText.Text = RecorderPresenter.ConfirmText;
        ThrowAwayButton.Content = RecorderPresenter.ThrowAwayLabel;
        MicrophoneRow.Identify("Microphone");
        SpeakersRow.Identify("Speakers");
        ShowPlayState();

        MicrophoneRow.EnabledChanged += (_, on) => Fire(() => _session.SetEnabledAsync(RecorderSource.Microphone, on));
        MicrophoneRow.DeviceChosen += (_, id) => Fire(() => _session.SelectDeviceAsync(RecorderSource.Microphone, id));
        MicrophoneRow.RetryRequested += (_, _) => Fire(() => _session.RetryAsync(RecorderSource.Microphone));
        MicrophoneRow.PrivacyRequested += (_, _) => OpenPrivacySettings();
        SpeakersRow.EnabledChanged += (_, on) => Fire(() => _session.SetEnabledAsync(RecorderSource.Speakers, on));
        SpeakersRow.DeviceChosen += (_, id) => Fire(() => _session.SelectDeviceAsync(RecorderSource.Speakers, id));
        SpeakersRow.RetryRequested += (_, _) => Fire(() => _session.RetryAsync(RecorderSource.Speakers));
        SpeakersRow.PrivacyRequested += (_, _) => OpenPrivacySettings();

        if (_session.SoundboardGroups is { } groups)
        {
            GroupRow.Visibility = Visibility.Visible;
            GroupCombo.SelectionChanged += OnGroupChanged;
            groups.Changed += OnGroupsChanged;
            RefreshGroups();
        }

        _tick = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TickEvery };
        _tick.Tick += (_, _) => _session.Tick();
        _previewEnds = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
        _previewEnds.Tick += (_, _) => StopPreview();

        Loaded += OnLoaded;
        SizeChanged += OnSizeChanged;
        _session.Changed += OnSessionChanged;
        Apply(_session.View);
    }

    /// <summary>Shows it, where the game keeps running and the stream doesn't see it.</summary>
    public void Open()
    {
        var handle = new WindowInteropHelper(this).EnsureHandle();
        var exclusion = User32.KeepOutOfCaptures(handle);
        Show();

        // Showing can undo it, so it's said again.
        if (!exclusion.KeptOut)
        {
            exclusion = User32.KeepOutOfCaptures(handle);
        }

        if (exclusion.KeptOut)
        {
            _logger.LogInformation("Recorder window is left out of screen captures and screenshots.");
        }
        else
        {
            _logger.LogWarning("Couldn't keep the recorder window out of screen captures (error {Error}).", exclusion.Error);
        }

        Activate();
    }

    public void BringToFront()
    {
        if (_closed)
        {
            return;
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = false;
        Topmost = true;
    }

    /// <summary>The recorder is finished with the window; it closes without asking.</summary>
    public void CloseForHost()
    {
        if (_closed)
        {
            return;
        }

        _hostClosing = true;
        Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        // While it listens, a click works but never makes this the active window: a game that goes quiet or pauses when
        // it loses the keyboard would otherwise record nothing. Once she is trimming and naming, it is an ordinary window.
        if (msg == User32.WmMouseActivate && _shown?.Phase is RecorderPhase.Ready or RecorderPhase.Recording)
        {
            handled = true;
            return User32.MaNoActivate;
        }

        return 0;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_hostClosing)
        {
            return;
        }

        // Whoever closes it (the X, Alt+F4, the taskbar), the recorder decides: it may need to ask first.
        e.Cancel = true;
        AskToClose();
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _session.Changed -= OnSessionChanged;
        if (_session.SoundboardGroups is { } groups) groups.Changed -= OnGroupsChanged;
        _tick.Stop();
        _previewEnds.Stop();
        StopPreview();
        base.OnClosed(e);

        // Closed by Windows shutting the app down rather than by the recorder: let go of the devices.
        if (!_hostClosing)
        {
            _session.Cancel();
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Escape || e.Handled || MicrophoneRow.IsPickingDevice || SpeakersRow.IsPickingDevice || GroupCombo.IsDropDownOpen)
        {
            return;
        }

        e.Handled = true;
        if (_shown?.Confirming == true)
        {
            _session.KeepRecording();
        }
        else
        {
            AskToClose();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (CapturePanel.Visibility == Visibility.Visible)
        {
            FocusFirst(RecordButton);
        }
    }

    // It's taller when she's trimming than when she's choosing; keep the bottom on the screen it's on.
    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!e.HeightChanged)
        {
            return;
        }

        var handle = new WindowInteropHelper(this).Handle;
        if (handle == nint.Zero)
        {
            return;
        }

        var area = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
        var toDips = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var top = toDips.Transform(new Point(area.Left, area.Top)).Y;
        var bottom = toDips.Transform(new Point(area.Right, area.Bottom)).Y;
        var overflow = Top + ActualHeight - bottom;
        if (overflow > 0)
        {
            Top = Math.Max(top, Top - overflow);
        }
    }

    private void OnTitleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The button was let go before the move began.
        }
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        // It can be raised from any thread, many times a second. One refresh covers all that came before it.
        if (Interlocked.Exchange(ref _refreshQueued, 1) == 1)
        {
            return;
        }

        try
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Normal, (Action)Refresh);
        }
        catch (InvalidOperationException)
        {
            Volatile.Write(ref _refreshQueued, 0);
        }
    }

    private void Refresh()
    {
        Volatile.Write(ref _refreshQueued, 0);
        if (!_closed)
        {
            Apply(_session.View);
        }
    }

    private void Apply(RecorderView view)
    {
        var before = _shown;
        if (view.Equals(before))
        {
            return;
        }

        _shown = view;
        var phaseChanged = before is null || before.Phase != view.Phase;
        if (phaseChanged)
        {
            _logger.LogInformation("Recorder phase: {Phase}", view.Phase);
        }

        // It is about to close; leave what's showing as it is rather than flash an empty window.
        if (view.Phase == RecorderPhase.Done)
        {
            StopPreview();
            SetTicking(false);
            return;
        }

        var capture = view.Phase is RecorderPhase.Ready or RecorderPhase.Recording;
        var review = view.Phase is RecorderPhase.Review or RecorderPhase.Saving;
        var editing = view.Phase == RecorderPhase.Review;

        _updating = true;
        try
        {
            CapturePanel.Visibility = capture ? Visibility.Visible : Visibility.Collapsed;
            ReviewPanel.Visibility = review ? Visibility.Visible : Visibility.Collapsed;
            ConfirmBar.Visibility = view.Confirming ? Visibility.Visible : Visibility.Collapsed;
            ShowMessage(view);

            MicrophoneRow.Apply(view.Microphone);
            SpeakersRow.Apply(view.Speakers);
            HeadphonesHint.Visibility = view.ShowsHeadphonesHint ? Visibility.Visible : Visibility.Collapsed;
            RecordText.Text = view.RecordLabel;
            RecordIcon.Data = view.Phase == RecorderPhase.Recording ? _square : _circle;
            RecordButton.IsEnabled = view.CanRecord;
            AutomationProperties.SetName(RecordButton, view.RecordLabel);
            TimeText.Text = view.TimeText;

            if (before is null || before.WaveformVersion != view.WaveformVersion)
            {
                Wave.Bars = view.Waveform;
                Wave.InvalidateVisual();
            }

            var length = Math.Max(1, view.LengthMs);
            Wave.Start = (double)view.StartMs / length;
            Wave.End = (double)view.EndMs / length;
            StartSlider.Maximum = length;
            StartSlider.Value = view.StartMs;
            EndSlider.Maximum = length;
            EndSlider.Value = view.EndMs;
            StartValue.Text = view.StartText;
            EndValue.Text = view.EndText;
            AutomationProperties.SetHelpText(StartSlider, view.StartText);
            AutomationProperties.SetHelpText(EndSlider, view.EndText);
            SelectionText.Text = view.SelectionText;

            // What she is typing is the truth: the box is only set from the recorder when it isn't hers to change.
            if (NameBox.Text != view.Name && (phaseChanged || !NameBox.IsKeyboardFocused))
            {
                NameBox.Text = view.Name;
            }

            StartSlider.IsEnabled = editing;
            EndSlider.IsEnabled = editing;
            PlayButton.IsEnabled = editing;
            NameBox.IsEnabled = editing;
            GroupCombo.IsEnabled = editing;
            AgainButton.IsEnabled = editing;
            DiscardButton.IsEnabled = editing;
            SaveButton.Content = view.Phase == RecorderPhase.Saving ? RecorderPresenter.SavingLabel : RecorderPresenter.SaveLabel;
            SaveButton.IsEnabled = editing && view.CanSave;
            KeepButton.Content = view.KeepLabel;
        }
        finally
        {
            _updating = false;
        }

        if (!review)
        {
            StopPreview();
        }

        SetTicking(capture);
        MoveFocus(before, view, phaseChanged);
    }

    private void ShowMessage(RecorderView view)
    {
        var message = view.Message ?? string.Empty;
        MessageRow.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        MessageGlyph.Visibility = view.MessageIsProblem ? Visibility.Visible : Visibility.Collapsed;
        MessageText.Foreground = view.MessageIsProblem ? _problemBrush : _softBrush;
        if (MessageText.Text != message)
        {
            MessageText.Text = message;
            if (message.Length > 0)
            {
                RecorderAutomation.Announce(MessageText);
            }
        }
    }

    // The keyboard follows what she is doing, so the next key press does what she'd expect.
    private void MoveFocus(RecorderView? before, RecorderView view, bool phaseChanged)
    {
        if (view.Confirming)
        {
            if (before?.Confirming != true)
            {
                FocusFirst(KeepButton);
            }

            return;
        }

        var confirmClosed = before?.Confirming == true;
        if (!phaseChanged && !confirmClosed)
        {
            // The devices open after the window shows, so Record may only be usable now. It gets the keyboard then,
            // unless she has already put it somewhere else.
            if (view.Phase == RecorderPhase.Ready && IsActive && Keyboard.FocusedElement is null or Window)
            {
                FocusFirst(RecordButton);
            }

            return;
        }

        switch (view.Phase)
        {
            case RecorderPhase.Ready:
                FocusFirst(RecordButton);
                break;
            case RecorderPhase.Recording:
                if (confirmClosed)
                {
                    FocusFirst(RecordButton);
                }

                break;
            case RecorderPhase.Review:
                FocusFirst(PlayButton);
                break;
        }
    }

    private static void FocusFirst(params Control[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (candidate.IsVisible && candidate.IsEnabled && candidate.Focusable)
            {
                candidate.Focus();
                return;
            }
        }
    }

    private void SetTicking(bool on)
    {
        if (on == _ticking)
        {
            return;
        }

        _ticking = on;
        if (on)
        {
            _tick.Start();
        }
        else
        {
            _tick.Stop();
        }
    }

    private void AskToClose()
    {
        StopPreview();
        try
        {
            // True means it closed straight away and the recorder takes the window down; false means it's asking first.
            _session.RequestClose();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The recorder couldn't be closed.");
        }
    }

    private void Fire(Func<Task> action) => _ = RunAsync(action);

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The recorder couldn't do what was asked.");
        }
    }

    private void OpenPrivacySettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo(RecorderPresenter.PrivacyUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't open the Windows privacy settings.");
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => AskToClose();

    private void OnRecordClick(object sender, RoutedEventArgs e)
    {
        if (_shown?.Phase == RecorderPhase.Recording)
        {
            _session.Stop();
        }
        else
        {
            _session.Record();
        }
    }

    private void OnStartChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_updating)
        {
            StopPreview();
            _session.SetStart((int)Math.Round(e.NewValue));
        }
    }

    private void OnEndChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_updating)
        {
            StopPreview();
            _session.SetEnd((int)Math.Round(e.NewValue));
        }
    }

    private void OnNameChanged(object sender, TextChangedEventArgs e)
    {
        if (!_updating)
        {
            _session.SetName(NameBox.Text);
        }
    }

    private void OnGroupsChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.CheckAccess()) RefreshGroups();
        else _ = Dispatcher.BeginInvoke(DispatcherPriority.Normal, (Action)RefreshGroups);
    }

    private void RefreshGroups()
    {
        if (_closed || _session.SoundboardGroups is not { } groups) return;
        _updatingGroups = true;
        try
        {
            var choices = groups.Choices;
            var selected = choices.FirstOrDefault(c => !c.IsNew && c.Id == groups.GroupId);
            if (GroupCombo.ItemsSource is IReadOnlyList<SoundboardGroupChoice> old && old.SequenceEqual(choices) && Equals(GroupCombo.SelectedItem, selected)) return;
            GroupCombo.ItemsSource = choices;
            GroupCombo.SelectedItem = selected;
        }
        finally
        {
            _updatingGroups = false;
        }
    }

    private void OnGroupChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingGroups || _session.SoundboardGroups is not { } groups || GroupCombo.SelectedItem is not SoundboardGroupChoice choice) return;
        if (!choice.IsNew)
        {
            groups.GroupId = choice.Id;
            return;
        }

        RefreshGroups();
        var dialog = new SoundboardGroupNameWindow(this, null, groups.NameProblem, name => groups.Create(name).Problem, _logger);
        dialog.ShowDialog();
        RefreshGroups();
    }

    // The suggested name is all selected when she tabs in or clicks in for the first time, so typing replaces it.
    // Coming back to the window (no old focus) must not select what she had already typed.
    private void OnNameGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _logger.LogInformation("Recorder name field has the keyboard");
        if (e.OldFocus is not null)
        {
            NameBox.SelectAll();
        }
    }

    private void OnNameMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!NameBox.IsKeyboardFocusWithin)
        {
            e.Handled = NameBox.Focus();
        }
    }

    private void OnNameKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            Save();
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e) => Save();

    private void Save()
    {
        if (_shown is { Phase: RecorderPhase.Review, CanSave: true })
        {
            StopPreview();
            Fire(_session.SaveAsync);
        }
    }

    private void OnAgainClick(object sender, RoutedEventArgs e)
    {
        StopPreview();
        Fire(_session.RecordAgainAsync);
    }

    private void OnDiscardClick(object sender, RoutedEventArgs e) => AskToClose();

    private void OnKeepClick(object sender, RoutedEventArgs e) => _session.KeepRecording();

    private void OnThrowAwayClick(object sender, RoutedEventArgs e)
    {
        StopPreview();
        Fire(_session.ConfirmDiscardAsync);
    }

    private void OnPlayClick(object sender, RoutedEventArgs e)
    {
        if (_previewing)
        {
            StopPreview();
            return;
        }

        var wav = _session.RenderPreview();
        if (wav is null || _shown is null)
        {
            return;
        }

        try
        {
            _previewData = new MemoryStream(wav, writable: false);
            _player = new SoundPlayer(_previewData);
            _player.Play();
            _previewing = true;
            _previewEnds.Interval = TimeSpan.FromMilliseconds(Math.Max(0, _shown.EndMs - _shown.StartMs)) + PreviewSlack;
            _previewEnds.Start();
            ShowPlayState();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't play the recording back.");
            StopPreview();
        }
    }

    private void StopPreview()
    {
        _previewEnds.Stop();
        if (_player is not null)
        {
            try
            {
                _player.Stop();
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Couldn't stop the playback.");
            }

            _player.Dispose();
            _player = null;
        }

        _previewData?.Dispose();
        _previewData = null;
        if (_previewing)
        {
            _previewing = false;
            ShowPlayState();
        }
    }

    private void ShowPlayState()
    {
        PlayGlyph.Text = _previewing ? "\uE71A" : "\uE768";
        PlayText.Text = _previewing ? RecorderPresenter.StopPlayLabel : RecorderPresenter.PlayLabel;
        AutomationProperties.SetName(PlayButton, PlayText.Text);
    }
}
