using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Presentation.Sounds;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Sounds;

namespace StreamStudio.App.Shell.Windows;

/// <summary>
/// The pop-out soundboard (0.10.0): her sound buttons in a small window on top of her game, out of its way like every
/// <see cref="OverlayGameWindow"/>. A click plays the sound the same way the Soundboard page does. It only draws when
/// something it shows changes: while she tests her keys, that's the countdown, once a second.
/// </summary>
internal sealed partial class GameSoundboardWindow : OverlayGameWindow
{
    /// <summary>How long a sound's button lights up after she clicks it.</summary>
    private static readonly TimeSpan PlayingLength = TimeSpan.FromMilliseconds(350);

    /// <summary>How often the test's countdown is worked out again (only while she's testing).</summary>
    private static readonly TimeSpan CountdownTick = TimeSpan.FromSeconds(1);

    private const string PlayingTag = "playing";
    private const string SoundDragFormat = "StreamStudio.Soundboard.Sound";
    private const int ShadeCacheLimit = 64;

    private static readonly FontFamily EmojiFont = new("Segoe UI Emoji");
    private static readonly SolidColorBrush KeyBrush = Frozen(Parse(SoundboardWindowPresenter.KeyColor));
    private static readonly SolidColorBrush DropBrush = Frozen(Parse("#DDD6FE"));
    private static readonly SolidColorBrush ProblemBrush = Frozen(Parse("#FCA5A5"));
    private static readonly SolidColorBrush StatusBrush = Frozen(Parse("#C9C1D9"));

    private readonly SoundboardWindowModel _model;
    private readonly Action<string> _editSound;
    private readonly DispatcherTimer _playingTimer;
    private readonly DispatcherTimer _countdownTimer;
    private readonly Dictionary<string, (Brush Fill, Brush Border)> _shades = new(StringComparer.Ordinal);
    private readonly HashSet<string> _openGroups = new(StringComparer.Ordinal);
    private readonly List<Button> _visibleSoundButtons = [];
    private readonly Style _toolButton;
    private readonly Style _accentButton;
    private readonly Style _recordingButton;
    private readonly Style _soundButton;
    private long _renders;
    private int _plays;
    private SoundboardWindowView? _shown;
    private Button? _playing;
    private Button? _soundDragSource;
    private Point _soundDragStart;
    private string? _soundDragId;
    private string? _suppressSoundClick;
    private bool _unassignedOpen = true;
    private bool _recordActionBusy;
    private string? _recordGroupId;

    public GameSoundboardWindow(SoundboardWindowModel model, ISettingsService settings, ILogger logger, Action<string>? editSound = null)
        : base(settings, logger, "soundboard window")
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        _editSound = editSound ?? (_ => { });

        InitializeComponent();
        _toolButton = (Style)Resources["ToolButton"];
        _accentButton = (Style)Resources["AccentButton"];
        _recordingButton = (Style)Resources["RecordingButton"];
        _soundButton = (Style)Resources["SoundButton"];
        TitleText.Text = SoundboardWindowPresenter.Title;
        StopAllText.Text = SoundboardWindowPresenter.StopAllLabel;
        AutomationProperties.SetName(StopAllButton, SoundboardWindowPresenter.StopAllName);
        AutomationProperties.SetName(CloseButton, SoundboardWindowPresenter.CloseName);
        _model.Changed += OnModelChanged;
        SoundButtons.AllowDrop = true;
        SoundButtons.DragOver += (_, e) => AcceptSoundDrag(e);
        SoundButtons.Drop += (_, e) => DropSound(e, null, null);
        _playingTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = PlayingLength };
        _playingTimer.Tick += OnPlayingTick;
        _countdownTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = CountdownTick };
        _countdownTimer.Tick += OnCountdownTick;
    }

    /// <summary>How many times it was drawn (for checks): only when something it shows changed.</summary>
    internal long Renders => _renders;

    /// <summary>How many sounds were played from it (for checks).</summary>
    internal int Plays => _plays;

    /// <summary>The buttons of the sounds showing (for checks).</summary>
    internal IReadOnlyList<Button> SoundButtonsShowing => _visibleSoundButtons;

    protected override Size SmallestSize => new(WindowPlacementMath.SoundboardWindowMinWidth, WindowPlacementMath.SoundboardWindowMinHeight);

    /// <summary>Plays a sound as if she clicked its button (for checks).</summary>
    internal bool ClickSound(int index)
    {
        if (IsClosed || index < 0 || index >= _visibleSoundButtons.Count) return false;
        var button = _visibleSoundButtons[index];
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        return true;
    }

    protected override WindowPlacement Fit(WindowPlacement? saved, IReadOnlyList<ScreenBounds> screens, double scale) =>
        WindowPlacementMath.SoundboardWindow(saved, screens, scale);

    protected override IPopOutWindowSettings Saved(AppSettings settings) => settings.SoundboardWindow;

    protected override void TidyUp()
    {
        _playingTimer.Stop();
        _countdownTimer.Stop();
        _model.Changed -= OnModelChanged;
    }

    protected override void LogClosed() =>
        Logger.LogInformation("Soundboard window closed. It was drawn {Renders} times and played {Plays} sounds.", _renders, _plays);

    private void OnModelChanged(object? sender, EventArgs e) => QueueRender();

    /// <summary>Shows the model's view. Only the parts that changed are built again; nothing happens when none did.</summary>
    protected override void Render()
    {
        if (IsClosed) return;
        var view = _model.View;
        var shown = _shown;
        if (view.Equals(shown)) return;
        _shown = view;
        _renders++;

        if (shown is null || !shown.Boards.SequenceEqual(view.Boards))
        {
            RenderBoards(view.Boards);
        }

        if (shown is null || shown.BoardId != view.BoardId || !shown.Sounds.SequenceEqual(view.Sounds) || !shown.Groups.SequenceEqual(view.Groups))
        {
            RenderSounds(view);
        }

        if (shown is not null && shown.BoardId != view.BoardId)
        {
            Scroller.ScrollToTop();
            _recordGroupId = null;
        }

        if (shown?.Empty != view.Empty)
        {
            EmptyText.Text = view.Empty ?? string.Empty;
            EmptyText.Visibility = view.Empty is null ? Visibility.Collapsed : Visibility.Visible;
        }

        if (shown?.KeysStatus != view.KeysStatus)
        {
            KeysStatusText.Text = view.KeysStatus;
        }

        if (shown is null || shown.Recording != view.Recording)
        {
            RenderRecording(view.Recording);
        }

        if (shown is null || shown.ShowsTest != view.ShowsTest || shown.TestLabel != view.TestLabel || shown.Testing != view.Testing)
        {
            TestButton.Visibility = view.ShowsTest ? Visibility.Visible : Visibility.Collapsed;
            TestText.Text = view.TestLabel;
            TestButton.Style = view.Testing ? _accentButton : _toolButton;
            AutomationProperties.SetName(TestButton, view.TestLabel);
        }

        // The countdown only ticks while she's testing.
        if (view.Testing)
        {
            if (!_countdownTimer.IsEnabled) _countdownTimer.Start();
        }
        else
        {
            _countdownTimer.Stop();
        }
    }

    private void RenderBoards(IReadOnlyList<SoundboardTabView> boards)
    {
        BoardTabs.Children.Clear();
        BoardTabs.Visibility = boards.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (boards.Count <= 1) return;
        foreach (var board in boards)
        {
            // Names are only ever plain text.
            var tab = new Button
            {
                Style = board.Selected ? _accentButton : _toolButton,
                Margin = new Thickness(0, 0, 4, 4),
                Content = new TextBlock { Text = board.Name, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 140 },
            };
            AutomationProperties.SetName(tab, board.Name);
            var id = board.Id;
            tab.Click += (_, _) => OnBoardClick(id);
            BoardTabs.Children.Add(tab);
        }
    }

    private void RenderSounds(SoundboardWindowView view)
    {
        if (_playing is not null)
        {
            _playingTimer.Stop();
            _playing = null;
        }

        SoundButtons.Children.Clear();
        SoundGroups.Children.Clear();
        _visibleSoundButtons.Clear();
        foreach (var group in view.Groups)
        {
            var groupSounds = view.Sounds.Where(s => s.GroupId == group.Id).ToList();
            var open = _openGroups.Contains(group.Id);
            var (fill, border) = Shade(group.Color);
            var header = new Button
            {
                Style = _toolButton,
                Background = fill,
                BorderBrush = border,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 4),
                Content = $"{(open ? "▾" : "▸")} {group.Name} ({groupSounds.Count})",
            };
            AutomationProperties.SetName(header, $"{group.Name}, {groupSounds.Count} sounds, {(open ? "collapse" : "expand")}");
            header.Click += (_, _) =>
            {
                if (!_openGroups.Add(group.Id)) _openGroups.Remove(group.Id);
                _recordGroupId = _openGroups.Contains(group.Id) ? group.Id : null;
                RenderSounds(_model.View);
            };
            var groupPanel = new StackPanel();
            MakeSoundDropTarget(groupPanel, header, group.Id, border);
            groupPanel.Children.Add(header);
            if (open)
            {
                var panel = new WrapPanel();
                foreach (var sound in groupSounds)
                {
                    var button = SoundButton(sound);
                    panel.Children.Add(button);
                    _visibleSoundButtons.Add(button);
                }
                groupPanel.Children.Add(panel);
            }
            SoundGroups.Children.Add(groupPanel);
        }

        var unassigned = view.Sounds.Where(s => s.GroupId is null).ToList();
        if (view.Groups.Count > 0)
        {
            var (fill, border) = Shade(SoundboardWindowPresenter.DefaultColor);
            var header = new Button
            {
                Style = _toolButton,
                Background = fill,
                BorderBrush = border,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 4),
                Content = $"{(_unassignedOpen ? "▾" : "▸")} Unassigned ({unassigned.Count})",
            };
            AutomationProperties.SetName(header, $"Unassigned, {unassigned.Count} sounds, drop sounds here");
            MakeSoundDropTarget(header, header, null, border);
            header.Click += (_, _) =>
            {
                _unassignedOpen = !_unassignedOpen;
                _recordGroupId = null;
                RenderSounds(_model.View);
            };
            SoundGroups.Children.Add(header);
        }

        SoundButtons.Visibility = view.Groups.Count == 0 || _unassignedOpen ? Visibility.Visible : Visibility.Collapsed;
        foreach (var sound in unassigned)
        {
            var button = SoundButton(sound);
            SoundButtons.Children.Add(button);
            if (SoundButtons.Visibility == Visibility.Visible) _visibleSoundButtons.Add(button);
        }
    }

    /// <summary>A sound's button: its emoji, name and key as plain text, on its colour.</summary>
    private Button SoundButton(SoundButtonView sound)
    {
        var (fill, border) = Shade(sound.Color);
        var words = new StackPanel();
        words.Children.Add(new TextBlock
        {
            Text = sound.Emoji,
            FontFamily = EmojiFont,
            FontSize = 18,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        words.Children.Add(new TextBlock
        {
            Text = sound.Name,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxHeight = 34,
            Margin = new Thickness(0, 2, 0, 0),
        });
        words.Children.Add(new TextBlock
        {
            Text = sound.Keys,
            FontSize = 10.5,
            Foreground = KeyBrush,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 1, 0, 0),
        });

        var button = new Button
        {
            Style = _soundButton,
            Background = fill,
            BorderBrush = border,
            Content = words,
            ToolTip = "Click to play. Right-click to edit or trim.",
        };
        MakeSoundDraggable(button, sound);
        button.AllowDrop = true;
        button.DragEnter += (_, e) => MarkDropTarget(button, e, border);
        button.DragOver += (_, e) => AcceptSoundDrag(e);
        button.DragLeave += (_, _) => MarkDropTarget(button, null, border);
        button.Drop += (_, e) =>
        {
            MarkDropTarget(button, null, border);
            DropSound(e, sound.GroupId, sound.Id);
        };
        AutomationProperties.SetName(button, sound.Name);
        var id = sound.Id;
        button.Click += (_, _) => OnSoundClick(button, id);
        button.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            try { _editSound(id); }
            catch (Exception ex) { Logger.LogWarning(ex, "Couldn't open a sound for editing"); }
        };
        return button;
    }

    private void RenderRecording(SoundboardRecordingView recording)
    {
        RecordText.Text = recording.Label;
        RecordButton.Style = recording.Active ? _recordingButton : _toolButton;
        RecordButton.IsEnabled = !recording.Busy && (!_recordActionBusy || _model.SoundRecorderOpen);
        AutomationProperties.SetName(RecordButton, recording.Name);
        RecordingStatusText.Text = recording.Detail ?? string.Empty;
        RecordingStatusText.Visibility = recording.Detail is null ? Visibility.Collapsed : Visibility.Visible;
        RecordingStatusText.Foreground = recording.IsProblem ? ProblemBrush : StatusBrush;
    }

    private void MakeSoundDropTarget(FrameworkElement target, Button marker, string? groupId, Brush normalBorder)
    {
        target.AllowDrop = true;
        target.DragEnter += (_, e) => MarkDropTarget(marker, e, normalBorder);
        target.DragOver += (_, e) => AcceptSoundDrag(e);
        target.DragLeave += (_, _) => MarkDropTarget(marker, null, normalBorder);
        target.Drop += (_, e) =>
        {
            MarkDropTarget(marker, null, normalBorder);
            DropSound(e, groupId, null);
        };
    }

    private void MakeSoundDraggable(Button button, SoundButtonView sound)
    {
        button.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            _soundDragSource = button;
            _soundDragStart = e.GetPosition(button);
            _soundDragId = sound.Id;
        };
        button.PreviewMouseMove += (_, _) =>
        {
            if (!ReferenceEquals(_soundDragSource, button) || Mouse.LeftButton != MouseButtonState.Pressed || _soundDragId is not { } id)
            {
                return;
            }

            var moved = Mouse.GetPosition(button) - _soundDragStart;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            if (button.IsMouseCaptured) button.ReleaseMouseCapture();
            _suppressSoundClick = id;
            try
            {
                var data = new DataObject(SoundDragFormat, id);
                DragDrop.DoDragDrop(button, data, DragDropEffects.Move);
            }
            finally
            {
                _soundDragSource = null;
                _soundDragId = null;
                var dragged = id;
                _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                {
                    if (_suppressSoundClick == dragged) _suppressSoundClick = null;
                });
            }
        };
        button.PreviewMouseLeftButtonUp += (_, _) =>
        {
            _soundDragSource = null;
            _soundDragId = null;
        };
    }

    private static void AcceptSoundDrag(DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(SoundDragFormat)) return;
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
    }

    private static void MarkDropTarget(Button button, DragEventArgs? e, Brush normalBorder)
    {
        if (e is not null && !e.Data.GetDataPresent(SoundDragFormat)) return;
        var over = e is not null;
        button.BorderBrush = over ? DropBrush : normalBorder;
        button.BorderThickness = over ? new Thickness(2) : new Thickness(1);
    }

    private void DropSound(DragEventArgs e, string? groupId, string? beforeSoundId)
    {
        if (e.Data.GetData(SoundDragFormat) is not string soundId) return;
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
        try
        {
            if (_model.MoveSound(soundId, groupId, beforeSoundId))
            {
                RenderRecording(_model.View.Recording);
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Couldn't move a sound in the soundboard window");
            RecordingStatusText.Text = "That sound couldn't move. Try again.";
            RecordingStatusText.Foreground = ProblemBrush;
            RecordingStatusText.Visibility = Visibility.Visible;
        }
    }

    /// <summary>The button's colours, made once per colour.</summary>
    private (Brush Fill, Brush Border) Shade(string color)
    {
        if (_shades.TryGetValue(color, out var cached)) return cached;
        if (_shades.Count >= ShadeCacheLimit) _shades.Clear();
        var (top, bottom, edge) = SoundboardWindowPresenter.Shades(color);
        var fill = new LinearGradientBrush(Parse(top), Parse(bottom), 90);
        fill.Freeze();
        var shade = ((Brush)fill, (Brush)Frozen(Parse(edge)));
        _shades[color] = shade;
        return shade;
    }

    private static Color Parse(string hex)
    {
        var rgb = Convert.ToInt32(hex[1..], 16);
        return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    private void OnSoundClick(Button button, string id)
    {
        if (IsClosed) return;
        if (_suppressSoundClick == id) return;
        try
        {
            if (!_model.Play(id)) return;
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Couldn't play a sound from the soundboard window");
            return;
        }

        _plays++;

        // A short light-up that says it played; it isn't animated.
        if (_playing is not null && !ReferenceEquals(_playing, button)) _playing.Tag = null;
        _playing = button;
        button.Tag = PlayingTag;
        _playingTimer.Stop();
        _playingTimer.Start();
    }

    private void OnPlayingTick(object? sender, EventArgs e)
    {
        _playingTimer.Stop();
        if (_playing is not null) _playing.Tag = null;
        _playing = null;
    }

    private void OnCountdownTick(object? sender, EventArgs e)
    {
        if (IsClosed) return;
        _model.Refresh();
    }

    private void OnBoardClick(string boardId)
    {
        if (IsClosed) return;
        _model.SelectBoard(boardId);
    }

    private void OnStopAllClick(object sender, RoutedEventArgs e)
    {
        if (IsClosed) return;
        try
        {
            _model.StopAll();
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Couldn't stop the sounds from the soundboard window");
        }
    }

    private async void OnRecordClick(object sender, RoutedEventArgs e)
    {
        if (IsClosed || _recordActionBusy && !_model.SoundRecorderOpen) return;
        _recordActionBusy = true;
        if (!_model.SoundRecorderOpen) RecordButton.IsEnabled = false;
        var failed = false;
        try
        {
            var problem = await _model.RecordSoundAsync(_recordGroupId);
            if (problem is not null)
            {
                failed = true;
                RecordingStatusText.Text = problem;
                RecordingStatusText.Foreground = ProblemBrush;
                RecordingStatusText.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            failed = true;
            Logger.LogWarning(ex, "Couldn't record a sound from the soundboard window");
            RecordingStatusText.Text = "The sound couldn't be recorded. Try again.";
            RecordingStatusText.Foreground = ProblemBrush;
            RecordingStatusText.Visibility = Visibility.Visible;
        }
        finally
        {
            _recordActionBusy = false;
            if (!IsClosed)
            {
                if (failed) RecordButton.IsEnabled = true;
                else RenderRecording(_model.View.Recording);
            }
        }
    }

    private void OnTestClick(object sender, RoutedEventArgs e)
    {
        if (IsClosed) return;
        _model.ToggleTest();
    }
}
