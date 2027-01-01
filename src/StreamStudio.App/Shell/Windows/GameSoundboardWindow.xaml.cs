using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using StreamStudio.App.Recording;
using StreamStudio.Core.Presentation.Recording;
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
    private const string GroupDragFormat = "StreamStudio.Soundboard.Group";
    private const string SoundHelp = "Click to play. Right-click or press the Menu key or Shift+F10 to edit or trim.";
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
    private readonly HashSet<string> _closedTagGroups = new(StringComparer.Ordinal);
    private readonly List<Button> _visibleSoundButtons = [];
    private readonly List<Button> _visibleGroupHeaders = [];
    private readonly List<Border> _groupDropEnds = [];
    private readonly Style _toolButton;
    private readonly Style _accentButton;
    private readonly Style _videoButton;
    private readonly Style _soundButton;
    private long _renders;
    private int _plays;
    private SoundboardWindowView? _shown;
    private Button? _playing;
    private Button? _dragSource;
    private Point _dragStart;
    private (string Format, string Id)? _dragItem;
    private string? _suppressSoundClick;
    private string? _suppressGroupClick;
    private bool _unassignedOpen = true;
    private int _recordActions;
    private bool _videoActionBusy;
    private string? _recordGroupId;
    private bool _draggingGroup;

    public GameSoundboardWindow(SoundboardWindowModel model, ISettingsService settings, ILogger logger, Action<string>? editSound = null)
        : base(settings, logger, "soundboard window")
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        _editSound = editSound ?? (_ => { });

        InitializeComponent();
        _toolButton = (Style)Resources["ToolButton"];
        _accentButton = (Style)Resources["AccentButton"];
        _videoButton = (Style)Resources["VideoButton"];
        _soundButton = (Style)Resources["SoundButton"];
        TitleText.Text = SoundboardWindowPresenter.Title;
        StopAllText.Text = SoundboardWindowPresenter.StopAllLabel;
        AutomationProperties.SetName(StopAllButton, SoundboardWindowPresenter.StopAllName);
        AutomationProperties.SetName(CloseButton, SoundboardWindowPresenter.CloseName);
        _model.Changed += OnModelChanged;
        SoundButtons.AllowDrop = true;
        SoundButtons.DragOver += (_, e) => AcceptBothDrags(e, null);
        SoundButtons.Drop += (_, e) =>
        {
            if (e.Data.GetDataPresent(SoundDragFormat)) DropSound(e, null, null);
            else DropGroup(e, null, null);
        };
        SoundGroups.AllowDrop = true;
        SoundGroups.DragOver += (_, e) => AcceptGroupDrag(e, null);
        SoundGroups.Drop += (_, e) => DropGroup(e, null, null);
        MakeGroupEnd(GroupRootEnd, null);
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

    internal IReadOnlyList<Button> GroupHeadersShowing => _visibleGroupHeaders;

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

        if (shown is null
            || shown.BoardId != view.BoardId
            || !shown.Sounds.SequenceEqual(view.Sounds)
            || !shown.Groups.SequenceEqual(view.Groups)
            || !shown.SelectedTagKeys.SequenceEqual(view.SelectedTagKeys))
        {
            RenderSounds(view);
        }

        NewGroupButton.Visibility = view.BoardId is null ? Visibility.Collapsed : Visibility.Visible;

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

        if (shown is null
            || !shown.TagGroups.SequenceEqual(view.TagGroups)
            || !shown.Tags.SequenceEqual(view.Tags)
            || !shown.SelectedTagKeys.SequenceEqual(view.SelectedTagKeys))
        {
            RenderTagFilter(view);
        }

        if (shown?.KeysStatus != view.KeysStatus)
        {
            KeysStatusText.Text = view.KeysStatus;
        }

        if (shown is null || shown.Recording != view.Recording)
        {
            RenderRecording(view.Recording);
        }

        if (shown is null || shown.VideoRecording != view.VideoRecording)
        {
            RenderVideoRecording(view.VideoRecording);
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
        _visibleGroupHeaders.Clear();
        _groupDropEnds.Clear();
        _groupDropEnds.Add(GroupRootEnd);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var groups = view.Groups.ToDictionary(g => g.Id, StringComparer.Ordinal);
        foreach (var group in view.Groups.Where(g => g.ParentId is null || !groups.ContainsKey(g.ParentId)))
            RenderGroup(group, view, SoundGroups, 0, visited);
        foreach (var group in view.Groups)
            if (!visited.Contains(group.Id) && !HasRoot(group, groups)) RenderGroup(group, view, SoundGroups, 0, visited);
        GroupRootEnd.Visibility = _draggingGroup && view.Groups.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        var unassigned = view.Sounds.Where(s => s.GroupId is null).ToList();
        if (view.Groups.Count > 0 && (unassigned.Count > 0 || view.SelectedTagKeys.Count == 0))
        {
            var (fill, border) = Shade(SoundboardWindowPresenter.DefaultColor);
            var unassignedOpen = view.SelectedTagKeys.Count > 0 || _unassignedOpen;
            var header = new Button
            {
                Style = _toolButton,
                Background = fill,
                BorderBrush = border,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 4),
                Content = $"{(unassignedOpen ? "▾" : "▸")} Unassigned ({unassigned.Count})",
            };
            AutomationProperties.SetName(header, $"Unassigned, {unassigned.Count} sounds, drop sounds here");
            MakeSoundDropTarget(header, header, null, border);
            header.Click += (_, _) =>
            {
                if (_model.View.SelectedTagKeys.Count == 0) _unassignedOpen = !_unassignedOpen;
                _recordGroupId = null;
                RenderSounds(_model.View);
            };
            SoundGroups.Children.Add(header);
        }

        SoundButtons.Visibility = view.SelectedTagKeys.Count > 0 || view.Groups.Count == 0 || _unassignedOpen
            ? Visibility.Visible
            : Visibility.Collapsed;
        foreach (var sound in unassigned)
        {
            var button = SoundButton(sound);
            SoundButtons.Children.Add(button);
            if (SoundButtons.Visibility == Visibility.Visible) _visibleSoundButtons.Add(button);
        }
    }

    private static bool HasRoot(SoundGroupView group, IReadOnlyDictionary<string, SoundGroupView> groups)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (seen.Add(group.Id))
        {
            if (group.ParentId is null || !groups.TryGetValue(group.ParentId, out var parent)) return true;
            group = parent;
        }

        return false;
    }

    private void RenderGroup(SoundGroupView group, SoundboardWindowView view, Panel parent, int depth, HashSet<string> visited)
    {
        if (!visited.Add(group.Id)) return;
        var groupSounds = view.Sounds.Where(s => s.GroupId == group.Id).ToList();
        var open = view.SelectedTagKeys.Count > 0 || _openGroups.Contains(group.Id);
        var (fill, border) = Shade(group.Color);
        var header = new Button
        {
            Style = _toolButton,
            Background = fill,
            BorderBrush = border,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 4),
            Content = $"{(open ? "▾" : "▸")} {group.Name} ({groupSounds.Count})",
            ToolTip = $"{group.Name} — drag to move this group",
        };
        AutomationProperties.SetName(header, $"{group.Name}, {groupSounds.Count} sounds, {(open ? "collapse" : "expand")}");
        header.Click += (_, _) =>
        {
            if (_suppressGroupClick == group.Id) return;
            if (_model.View.SelectedTagKeys.Count > 0)
                _recordGroupId = group.Id;
            else
            {
                if (!_openGroups.Add(group.Id)) _openGroups.Remove(group.Id);
                _recordGroupId = _openGroups.Contains(group.Id) ? group.Id : null;
            }
            RenderSounds(_model.View);
        };
        MakeDraggable(header, GroupDragFormat, group.Id);
        MakeGroupDropTarget(header, header, group, border);
        _visibleGroupHeaders.Add(header);

        var add = new Button
        {
            Style = _toolButton,
            Content = "+",
            Padding = new Thickness(7, 3, 7, 3),
            Margin = new Thickness(4, 0, 0, 4),
            ToolTip = $"New subgroup in {group.Name}",
        };
        AutomationProperties.SetName(add, $"New subgroup in {group.Name}");
        add.Click += (_, _) => ShowNewGroup(group.Id, group.Name);
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(add, 1);
        row.Children.Add(header);
        row.Children.Add(add);

        var groupPanel = new StackPanel { Margin = new Thickness(depth > 0 ? 12 : 0, 0, 0, 0) };
        groupPanel.AllowDrop = true;
        groupPanel.DragOver += (_, e) => AcceptBothDrags(e, group.Id);
        groupPanel.Drop += (_, e) => DropOnGroup(e, group.Id);
        groupPanel.Children.Add(row);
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
            foreach (var child in view.Groups.Where(g => g.ParentId == group.Id))
                RenderGroup(child, view, groupPanel, depth + 1, visited);

            var end = new Border
            {
                Margin = new Thickness(0, 4, 0, 4),
                Padding = new Thickness(7),
                CornerRadius = new CornerRadius(6),
                BorderBrush = DropBrush,
                BorderThickness = new Thickness(1),
                Visibility = _draggingGroup ? Visibility.Visible : Visibility.Collapsed,
                Child = new TextBlock { Text = "Drop here to move into this group", FontSize = 12, Foreground = DropBrush },
            };
            MakeGroupEnd(end, group.Id);
            _groupDropEnds.Add(end);
            groupPanel.Children.Add(end);
        }
        parent.Children.Add(groupPanel);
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

        var help = sound.TagLabel.Length > 0 ? SoundHelp + $" Tags: {sound.TagLabel}." : SoundHelp;
        var button = new Button
        {
            Style = _soundButton,
            Background = fill,
            BorderBrush = border,
            Content = words,
            ToolTip = help,
        };
        if (sound.TagLabel.Length > 0)
        {
            words.Children.Insert(words.Children.Count - 1, new TextBlock
            {
                Text = sound.TagLabel,
                FontSize = 9.5,
                Foreground = KeyBrush,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 0),
                MaxHeight = 12,
            });
        }
        MakeDraggable(button, SoundDragFormat, sound.Id);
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
        AutomationProperties.SetHelpText(button, help);
        var id = sound.Id;
        button.Click += (_, _) => OnSoundClick(button, id);
        button.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            EditSound(id);
        };
        button.PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (IsSoundEditKey(key, Keyboard.Modifiers))
            {
                e.Handled = true;
                EditSound(id);
            }
        };
        return button;
    }

    private static bool IsSoundEditKey(Key key, ModifierKeys modifiers) =>
        key == Key.Apps && modifiers == ModifierKeys.None || key == Key.F10 && modifiers == ModifierKeys.Shift;

    private void EditSound(string id)
    {
        if (IsClosed) return;
        try { _editSound(id); }
        catch (Exception ex) { Logger.LogWarning(ex, "Couldn't open a sound for editing"); }
    }

    private void RenderRecording(SoundboardRecordingView recording)
    {
        RecordText.Text = recording.Label;
        RecordButton.Style = recording.Active ? _accentButton : _toolButton;
        RecordButton.IsEnabled = !recording.Busy && (_recordActions == 0 || _model.SoundRecorderOpen);
        AutomationProperties.SetName(RecordButton, recording.Name);
        RecordingStatusText.Text = recording.Detail ?? string.Empty;
        RecordingStatusText.Visibility = recording.Detail is null ? Visibility.Collapsed : Visibility.Visible;
        RecordingStatusText.Foreground = recording.IsProblem ? ProblemBrush : StatusBrush;
    }

    private void RenderVideoRecording(SoundboardRecordingView recording)
    {
        VideoText.Text = recording.Label;
        VideoButton.Style = recording.Active ? _videoButton : _toolButton;
        VideoButton.IsEnabled = _model.CanRecordVideo && !recording.Busy && !_videoActionBusy;
        AutomationProperties.SetName(VideoButton, recording.Name);
        VideoStatusText.Text = recording.Detail ?? string.Empty;
        VideoStatusText.Visibility = recording.Detail is null ? Visibility.Collapsed : Visibility.Visible;
        VideoStatusText.Foreground = recording.IsProblem ? ProblemBrush : StatusBrush;
    }

    private void MakeSoundDropTarget(FrameworkElement target, Button marker, string? groupId, Brush normalBorder)
    {
        target.AllowDrop = true;
        target.DragEnter += (_, e) => MarkDropTarget(marker, e, normalBorder);
        target.DragOver += (_, e) => AcceptBothDrags(e, groupId);
        target.DragLeave += (_, _) => MarkDropTarget(marker, null, normalBorder);
        target.Drop += (_, e) =>
        {
            MarkDropTarget(marker, null, normalBorder);
            if (e.Data.GetDataPresent(SoundDragFormat)) DropSound(e, groupId, null);
            else if (groupId is null) DropGroup(e, null, null);
        };
    }

    private void MakeGroupDropTarget(FrameworkElement target, Button marker, SoundGroupView group, Brush normalBorder)
    {
        target.AllowDrop = true;
        target.DragEnter += (_, e) => MarkDropTarget(marker, e, normalBorder);
        target.DragOver += (_, e) => AcceptBothDrags(e, group.ParentId, group.Id);
        target.DragLeave += (_, _) => MarkDropTarget(marker, null, normalBorder);
        target.Drop += (_, e) =>
        {
            MarkDropTarget(marker, null, normalBorder);
            if (e.Data.GetDataPresent(SoundDragFormat)) DropSound(e, group.Id, null);
            else DropGroup(e, group.ParentId, group.Id);
        };
    }

    private void MakeGroupEnd(Border end, string? parentId)
    {
        end.AllowDrop = true;
        end.DragOver += (_, e) => AcceptGroupDrag(e, parentId);
        end.Drop += (_, e) => DropGroup(e, parentId, null);
    }

    private void MakeDraggable(Button button, string format, string id)
    {
        button.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            _dragSource = button;
            _dragStart = e.GetPosition(button);
            _dragItem = (format, id);
        };
        button.PreviewMouseMove += (_, _) =>
        {
            if (!ReferenceEquals(_dragSource, button) || Mouse.LeftButton != MouseButtonState.Pressed || _dragItem is not { } item)
            {
                return;
            }

            var moved = Mouse.GetPosition(button) - _dragStart;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            if (button.IsMouseCaptured) button.ReleaseMouseCapture();
            if (format == SoundDragFormat) _suppressSoundClick = id;
            else { _suppressGroupClick = id; SetGroupDragging(true); }
            try
            {
                var data = new DataObject(item.Format, item.Id);
                DragDrop.DoDragDrop(button, data, DragDropEffects.Move);
            }
            finally
            {
                _dragSource = null;
                _dragItem = null;
                if (format == GroupDragFormat) SetGroupDragging(false);
                _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                {
                    if (format == SoundDragFormat && _suppressSoundClick == id) _suppressSoundClick = null;
                    if (format == GroupDragFormat && _suppressGroupClick == id) _suppressGroupClick = null;
                });
            }
        };
        button.PreviewMouseLeftButtonUp += (_, _) =>
        {
            _dragSource = null;
            _dragItem = null;
        };
    }

    private void SetGroupDragging(bool dragging)
    {
        _draggingGroup = dragging;
        foreach (var end in _groupDropEnds)
            end.Visibility = dragging && (end != GroupRootEnd || _model.View.Groups.Count > 0) ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void AcceptSoundDrag(DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(SoundDragFormat)) return;
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void AcceptGroupDrag(DragEventArgs e, string? parentId, string? beforeId = null)
    {
        if (e.Data.GetData(GroupDragFormat) is not string id) return;
        e.Effects = _model.CanMoveGroup(id, parentId, beforeId) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void AcceptBothDrags(DragEventArgs e, string? parentId, string? beforeId = null)
    {
        if (e.Data.GetDataPresent(SoundDragFormat)) AcceptSoundDrag(e);
        else if (e.Data.GetDataPresent(GroupDragFormat)) AcceptGroupDrag(e, parentId, beforeId);
    }

    private static void MarkDropTarget(Button button, DragEventArgs? e, Brush normalBorder)
    {
        if (e is not null && !e.Data.GetDataPresent(SoundDragFormat) && !e.Data.GetDataPresent(GroupDragFormat)) return;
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
                if (groupId is not null) _openGroups.Add(groupId);
                RenderSounds(_model.View);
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

    private void DropOnGroup(DragEventArgs e, string groupId)
    {
        if (e.Data.GetDataPresent(SoundDragFormat)) DropSound(e, groupId, null);
        else DropGroup(e, groupId, null);
    }

    private void DropGroup(DragEventArgs e, string? parentId, string? beforeId)
    {
        if (e.Data.GetData(GroupDragFormat) is not string groupId) return;
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
        try
        {
            if (_model.MoveGroup(groupId, parentId, beforeId) && parentId is not null) _openGroups.Add(parentId);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Couldn't move a group in the soundboard window");
            ShowProblem("That group couldn't move. Try again.");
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
        TagFilterPopup.IsOpen = false;
        _model.SelectBoard(boardId);
    }

    private void RenderTagFilter(SoundboardWindowView view)
    {
        FilterButton.Visibility = view.BoardId is null ? Visibility.Collapsed : Visibility.Visible;
        FilterButton.IsEnabled = view.Tags.Count > 0;
        FilterButton.Style = view.SelectedTagKeys.Count > 0 ? _accentButton : _toolButton;
        FilterCountText.Text = view.SelectedTagKeys.Count > 0 ? view.SelectedTagKeys.Count.ToString() : string.Empty;
        FilterCountText.Visibility = view.SelectedTagKeys.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(FilterButton, view.SelectedTagKeys.Count > 0
            ? $"{view.SelectedTagKeys.Count} sound tags selected. Filter sounds by tag"
            : "Filter sounds by tag");
        FilterButton.ToolTip = view.Tags.Count > 0 ? "Filter sounds by tag" : "Add tags to a sound on the Soundboard page to filter here.";
        ClearTagFilterButton.IsEnabled = view.SelectedTagKeys.Count > 0;
        TagFilterEmptyText.Visibility = view.TagGroups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        TagFilterGroups.Children.Clear();

        foreach (var group in view.TagGroups)
        {
            var tags = view.Tags.Where(t => t.GroupId == group.Id).ToArray();
            var all = tags.All(t => view.SelectedTagKeys.Contains(t.Key));
            var any = tags.Any(t => view.SelectedTagKeys.Contains(t.Key));
            var groupCheck = new CheckBox
            {
                Style = (Style)Resources["FilterCheck"],
                IsThreeState = true,
                IsChecked = all ? true : any ? null : false,
                Content = $"{group.Name} ({tags.Length})",
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(groupCheck, $"Select every tag in {group.Name}");
            groupCheck.Click += (_, _) =>
            {
                var selected = view.SelectedTagKeys.ToHashSet(StringComparer.Ordinal);
                if (all)
                    foreach (var tag in tags) selected.Remove(tag.Key);
                else
                    foreach (var tag in tags) selected.Add(tag.Key);
                _model.SetTagFilter(selected);
            };

            var items = new StackPanel { Margin = new Thickness(22, 0, 0, 4) };
            foreach (var tag in tags)
            {
                var check = new CheckBox
                {
                    Style = (Style)Resources["FilterCheck"],
                    IsChecked = view.SelectedTagKeys.Contains(tag.Key),
                    Content = tag.Name,
                };
                AutomationProperties.SetName(check, $"Filter by {tag.Name} in {group.Name}");
                check.Click += (_, _) =>
                {
                    var selected = view.SelectedTagKeys.ToHashSet(StringComparer.Ordinal);
                    if (check.IsChecked == true) selected.Add(tag.Key);
                    else selected.Remove(tag.Key);
                    _model.SetTagFilter(selected);
                };
                items.Children.Add(check);
            }

            var expander = new Expander
            {
                Header = groupCheck,
                IsExpanded = !_closedTagGroups.Contains(group.Id),
                Foreground = StatusBrush,
                Margin = new Thickness(0, 0, 0, 4),
                Focusable = true,
                IsTabStop = true,
                Content = items,
            };
            expander.Expanded += (_, _) => _closedTagGroups.Remove(group.Id);
            expander.Collapsed += (_, _) => _closedTagGroups.Add(group.Id);
            TagFilterGroups.Children.Add(expander);
        }
    }

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (IsClosed || !FilterButton.IsEnabled) return;
        TagFilterPopup.IsOpen = !TagFilterPopup.IsOpen;
    }

    private void OnClearTagFilterClick(object sender, RoutedEventArgs e)
    {
        if (!IsClosed) _model.SetTagFilter([]);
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
        if (IsClosed || _recordActions > 0 && !_model.SoundRecorderOpen) return;
        _recordActions++;
        if (!_model.SoundRecorderOpen) RecordButton.IsEnabled = false;
        var failed = false;
        try
        {
            var result = await _model.RecordSoundAsync(_recordGroupId);
            if (IsClosed) return;
            if (result.Problem is { } problem)
            {
                failed = true;
                ShowProblem(problem);
            }
            else if (result.LibraryProblem is { } notKept)
            {
                failed = true;
                ShowProblem(RecordingsPickerPresenter.NotKeptText(notKept));
            }
            else if (result.Added) RenderRecording(_model.View.Recording);
        }
        catch (Exception ex)
        {
            failed = true;
            Logger.LogWarning(ex, "Couldn't record a sound from the soundboard window");
            if (!IsClosed) ShowProblem("The sound couldn't be recorded. Try again.");
        }
        finally
        {
            _recordActions--;
            if (!IsClosed)
            {
                if (failed) RecordButton.IsEnabled = !_model.View.Recording.Busy && (_recordActions == 0 || _model.SoundRecorderOpen);
                else RenderRecording(_model.View.Recording);
            }
        }
    }

    private async void OnVideoClick(object sender, RoutedEventArgs e)
    {
        if (IsClosed || _videoActionBusy || !_model.CanRecordVideo) return;
        _videoActionBusy = true;
        VideoButton.IsEnabled = false;
        try
        {
            await _model.ToggleVideoRecordingAsync();
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Couldn't toggle video recording from the soundboard window");
            if (!IsClosed)
            {
                VideoStatusText.Text = "The video recording couldn't change. Try again.";
                VideoStatusText.Foreground = ProblemBrush;
                VideoStatusText.Visibility = Visibility.Visible;
            }
        }
        finally
        {
            _videoActionBusy = false;
            if (!IsClosed) RenderVideoRecording(_model.View.VideoRecording);
        }
    }

    private void ShowProblem(string message)
    {
        RecordingStatusText.Text = message;
        RecordingStatusText.Foreground = ProblemBrush;
        RecordingStatusText.Visibility = Visibility.Visible;
    }

    private void OnNewGroupClick(object sender, RoutedEventArgs e) => ShowNewGroup(null, null);

    private void ShowNewGroup(string? parentId, string? parentName)
    {
        if (IsClosed) return;
        var dialog = new SoundboardGroupNameWindow(null, parentName, _model.GroupNameProblem, name => _model.CreateGroup(name, parentId).Problem, Logger);
        if (dialog.ShowDialog() == true && parentId is not null)
        {
            _openGroups.Add(parentId);
            RenderSounds(_model.View);
        }
    }

    private void OnTestClick(object sender, RoutedEventArgs e)
    {
        if (IsClosed) return;
        _model.ToggleTest();
    }
}
