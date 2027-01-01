using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.App.Recording;
using StreamStudio.App.Shell.Windows;
using StreamStudio.Core.Hotkeys;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Sounds;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Storage;

namespace StreamStudio.IntegrationTests.Shell;

/// <summary>The native soundboard naming and recorder controls; no window is shown and no audio device is opened.</summary>
public sealed class SoundboardUiTests
{
    [Fact]
    public void Dropping_on_a_sound_tile_routes_groups_and_sounds_to_their_destinations()
    {
        var board = new Soundboard
        {
            Id = "b",
            Groups = [new SoundGroup { Id = "target" }, new SoundGroup { Id = "source" }],
            Sounds =
            [
                new SoundItem { Id = "first", GroupId = "target" },
                new SoundItem { Id = "second", GroupId = "target" },
                new SoundItem { Id = "unassigned" },
            ],
        };
        var studio = new InMemoryStudio(new StudioState { Soundboards = [board] });
        var page = new StreamStudio.App.Components.Pages.Soundboard();
        var type = page.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        type.GetProperty("Studio", flags)!.SetValue(page, studio);

        void Call(string method, params object?[] args) => type.GetMethod(method, flags)!.Invoke(page, args);

        Call("StartSoundDrag", "second");
        Call("DropDraggedSound", "b", "target", "first");
        Assert.Equal(["second", "first"], studio.Current.Soundboards[0].Sounds.Where(s => s.GroupId == "target").Select(s => s.Id));

        Call("StartGroupDrag", "source");
        Call("DropDraggedSound", "b", "target", "first");
        Assert.Equal("target", studio.Current.Soundboards[0].Groups.Single(g => g.Id == "source").ParentId);

        Call("StartGroupDrag", "source");
        Call("DropDraggedSound", "b", null, "unassigned");
        Assert.Null(studio.Current.Soundboards[0].Groups.Single(g => g.Id == "source").ParentId);
    }

    [Fact]
    public void A_group_rename_keeps_the_draft_and_shows_a_duplicate_found_during_the_update()
    {
        var board = new Soundboard
        {
            Id = "b",
            Groups =
            [
                new SoundGroup { Id = "first", Name = "First" },
                new SoundGroup { Id = "second", Name = "Second", ParentId = "first" },
            ],
        };
        var studio = new RacingStudio(new StudioState { Soundboards = [board] });
        var page = new StreamStudio.App.Components.Pages.Soundboard();
        var type = page.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        type.GetProperty("Studio", flags)!.SetValue(page, studio);

        void Call(string method, params object?[] args) => type.GetMethod(method, flags)!.Invoke(page, args);
        string? Field(string name) => (string?)type.GetField(name, flags)!.GetValue(page);

        Call("EditGroup", "first");
        Call("RenameGroup", "b", "first", " SECOND ");
        Assert.Equal(SoundboardGroups.GroupNameTaken, Field("_groupNameProblem"));
        Assert.Equal(" SECOND ", Field("_groupNameDraft"));
        Assert.Empty(studio.Descriptions);

        studio.BeforeUpdate = () => studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Groups[1].Name = "RACE");
        Call("RenameGroup", "b", "first", " rAcE ");
        Assert.Equal(SoundboardGroups.GroupNameTaken, Field("_groupNameProblem"));
        Assert.Equal(" rAcE ", Field("_groupNameDraft"));
        Assert.Equal("First", studio.Current.Soundboards[0].Groups[0].Name);
        Assert.Equal("RACE", studio.Current.Soundboards[0].Groups[1].Name);

        Call("RenameGroup", "b", "first", " Updated ");
        Assert.Null(Field("_groupNameProblem"));
        Assert.Null(Field("_groupNameDraft"));
        Assert.Equal("Updated", studio.Current.Soundboards[0].Groups[0].Name);
        Assert.Equal("RACE", studio.Current.Soundboards[0].Groups[1].Name);
    }

    [Fact]
    public void The_native_naming_dialog_refuses_a_duplicate_before_create_is_available()
    {
        using var thread = new UiThread();
        thread.Run(() =>
        {
            var board = new Soundboard { Id = "b", Groups = [new SoundGroup { Id = "g", Name = "Greetings" }] };
            var window = new SoundboardGroupNameWindow(null, null, name => SoundboardGroups.NameProblem(board, name), _ => null, NullLogger.Instance);
            var name = Assert.IsType<TextBox>(window.FindName("NameBox"));
            var create = Assert.IsType<Button>(window.FindName("CreateButton"));
            var problem = Assert.IsType<TextBlock>(window.FindName("ProblemText"));

            Assert.False(create.IsEnabled);
            name.Text = " GREETINGS ";
            Assert.False(create.IsEnabled);
            Assert.Equal(SoundboardGroups.GroupNameTaken, problem.Text);
            name.Text = "Tony Soprano";
            Assert.True(create.IsEnabled);
            window.Close();
        });
    }

    [Fact]
    public void The_recorder_shows_the_group_list_with_new_group_last_and_updates_the_selection()
    {
        using var thread = new UiThread();
        thread.Run(() =>
        {
            var board = new Soundboard
            {
                Id = "b",
                Groups = [new SoundGroup { Id = "g", Name = "Greetings" }, new SoundGroup { Id = "t", Name = "Tony Soprano", ParentId = "g" }],
            };
            var studio = new InMemoryStudio(new StudioState { Soundboards = [board] });
            using var groups = new SoundboardGroupPicker(studio, "b");
            using var session = new RecorderSession(new NoAudio(), new NoAudio(), new RecorderSettings(), Path.GetTempPath(), TimeProvider.System, soundboardGroups: groups);
            var window = new RecorderWindow(session, NullLogger.Instance);
            var combo = Assert.IsType<ComboBox>(window.FindName("GroupCombo"));
            var choices = Assert.IsAssignableFrom<IEnumerable<SoundboardGroupChoice>>(combo.ItemsSource).ToArray();

            Assert.Equal(["Unassigned", "Greetings", "Greetings / Tony Soprano", "New group"], choices.Select(c => c.Name));
            Assert.True(choices.Last().IsNew);
            Assert.Same(choices[0], combo.SelectedItem);
            combo.SelectedItem = choices[2];
            Assert.Equal("t", groups.GroupId);
            window.CloseForHost();
        });
    }

    [Fact]
    public void Escape_dismisses_the_recorders_group_list_before_closing_the_recorder()
    {
        using var thread = new UiThread();
        thread.Run(() =>
        {
            var studio = new InMemoryStudio(new StudioState { Soundboards = [new Soundboard { Id = "b", Groups = [new SoundGroup { Id = "g", Name = "Group" }] }] });
            using var groups = new SoundboardGroupPicker(studio, "b");
            using var session = new RecorderSession(new NoAudio(), new NoAudio(), new RecorderSettings(), Path.GetTempPath(), TimeProvider.System, soundboardGroups: groups);
            var window = new RecorderWindow(session, NullLogger.Instance) { ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000 };
            window.Show();
            try
            {
                window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                var combo = Assert.IsType<ComboBox>(window.FindName("GroupCombo"));
                Assert.IsType<StackPanel>(window.FindName("ReviewPanel")).Visibility = Visibility.Visible;
                combo.IsEnabled = true;
                combo.IsDropDownOpen = true;
                Assert.True(combo.IsDropDownOpen);

                KeyEventArgs Escape(RoutedEvent routedEvent) => new(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Escape) { RoutedEvent = routedEvent };
                var preview = Escape(Keyboard.PreviewKeyDownEvent);
                combo.RaiseEvent(preview);
                Assert.False(preview.Handled);
                Assert.Equal(RecorderPhase.Ready, session.Phase);
                var key = Escape(Keyboard.KeyDownEvent);
                combo.RaiseEvent(key);
                Assert.True(key.Handled);
                Assert.False(combo.IsDropDownOpen);
                Assert.Equal(RecorderPhase.Ready, session.Phase);
                Assert.Null(groups.GroupId);

                preview = Escape(Keyboard.PreviewKeyDownEvent);
                combo.RaiseEvent(preview);
                Assert.True(preview.Handled);
                Assert.Equal(RecorderPhase.Done, session.Phase);
            }
            finally
            {
                window.CloseForHost();
            }
        });
    }

    [Fact]
    public void The_pop_out_renders_nested_groups_and_its_record_button_calls_the_sound_recorder()
    {
        using var thread = new UiThread();
        thread.Run(() =>
        {
            var board = new Soundboard
            {
                Id = "b",
                Groups =
                [
                    new SoundGroup { Id = "g", Name = "Greetings" },
                    new SoundGroup { Id = "t", Name = "Tony Soprano", ParentId = "g" },
                    new SoundGroup { Id = "s", Name = "Sarcastic", ParentId = "t" },
                ],
            };
            var studio = new InMemoryStudio(new StudioState { Soundboards = [board] });
            var recorder = new NoRecorder();
            using var model = new SoundboardWindowModel(studio, new NoEvents(), new InMemorySettings(), new NoKeys(), recorder, new NoMedia(), TimeProvider.System, NullLogger.Instance);
            var window = new GameSoundboardWindow(model, new InMemorySettings(), NullLogger.Instance);
            typeof(GameSoundboardWindow).GetMethod("Render", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!.Invoke(window, null);

            Assert.Equal("Record a sound", AutomationProperties.GetName(Assert.IsType<Button>(window.FindName("RecordButton"))));
            Assert.Equal("Record sound", Assert.IsType<TextBlock>(window.FindName("RecordText")).Text);
            Assert.Equal(Visibility.Visible, Assert.IsType<Button>(window.FindName("NewGroupButton")).Visibility);
            Assert.Single(window.GroupHeadersShowing);
            window.GroupHeadersShowing[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(2, window.GroupHeadersShowing.Count);
            window.GroupHeadersShowing[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(3, window.GroupHeadersShowing.Count);
            Assert.Contains("Sarcastic", AutomationProperties.GetName(window.GroupHeadersShowing[2]));
            Assert.IsType<Button>(window.FindName("RecordButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(1, recorder.Calls);
            window.Close();
        });
    }

    [Fact]
    public void The_pop_out_filters_by_tag_and_restores_every_sound_when_cleared()
    {
        using var thread = new UiThread();
        thread.Run(() =>
        {
            var state = new StudioState
            {
                SoundTagGroups = [new SoundTagGroup { Id = "mood", Name = "Mood" }],
                Soundboards =
                [
                    new Soundboard
                    {
                        Id = "b",
                        Groups = [new SoundGroup { Id = "funny", Name = "Funny" }, new SoundGroup { Id = "loud", Name = "Loud" }],
                        Sounds =
                        [
                            new SoundItem { Id = "air", Name = "Air horn", GroupId = "funny", Tags = [new SoundTag { GroupId = "mood", Name = "Funny" }] },
                            new SoundItem { Id = "clap", Name = "Clap", GroupId = "loud", Tags = [new SoundTag { GroupId = "mood", Name = "Loud" }] },
                            new SoundItem { Id = "loose", Name = "Loose", Tags = [new SoundTag { GroupId = "mood", Name = "Funny" }] },
                        ],
                    },
                ],
            };
            var studio = new InMemoryStudio(state);
            using var model = new SoundboardWindowModel(studio, new NoEvents(), new InMemorySettings(), new NoKeys(), new NoRecorder(), new NoMedia(), TimeProvider.System, NullLogger.Instance);
            var window = new GameSoundboardWindow(model, new InMemorySettings(), NullLogger.Instance);
            typeof(GameSoundboardWindow).GetField("_unassignedOpen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(window, false);
            var render = typeof(GameSoundboardWindow).GetMethod("Render", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!;
            render.Invoke(window, null);

            var filter = Assert.IsType<Button>(window.FindName("FilterButton"));
            Assert.True(filter.IsEnabled);
            AssertKeyboardFocusable(filter);
            var expander = Assert.IsType<Expander>(Assert.Single(Assert.IsType<StackPanel>(window.FindName("TagFilterGroups")).Children));
            AssertKeyboardFocusable(expander);
            var groupCheck = Assert.IsType<CheckBox>(expander.Header);
            AssertKeyboardFocusable(groupCheck);
            var tags = Assert.IsType<StackPanel>(expander.Content);
            Assert.Equal(2, tags.Children.Count);
            Assert.All(tags.Children.Cast<UIElement>(), tag => AssertKeyboardFocusable(Assert.IsType<CheckBox>(tag)));

            Assert.True(model.SetTagFilter([SoundTags.Key("mood", "Funny")]));
            render.Invoke(window, null);
            Assert.Equal(["Air horn", "Loose"], window.SoundButtonsShowing.Select(b => AutomationProperties.GetName(b)));
            Assert.Single(window.GroupHeadersShowing);
            AssertKeyboardFocusable(filter);

            var unassigned = Assert.IsType<Button>(Assert.IsType<StackPanel>(window.FindName("SoundGroups")).Children
                .OfType<Button>().Single(b => AutomationProperties.GetName(b).StartsWith("Unassigned,", StringComparison.Ordinal)));
            Assert.StartsWith("▾ ", Assert.IsType<string>(unassigned.Content));
            window.GroupHeadersShowing[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var recordGroup = typeof(GameSoundboardWindow).GetField("_recordGroupId", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Assert.Equal("funny", recordGroup.GetValue(window));
            unassigned = Assert.IsType<StackPanel>(window.FindName("SoundGroups")).Children
                .OfType<Button>().Single(b => AutomationProperties.GetName(b).StartsWith("Unassigned,", StringComparison.Ordinal));
            unassigned.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Null(recordGroup.GetValue(window));
            render.Invoke(window, null);
            Assert.Equal(["Air horn", "Loose"], window.SoundButtonsShowing.Select(b => AutomationProperties.GetName(b)));

            expander = Assert.IsType<Expander>(Assert.IsType<StackPanel>(window.FindName("TagFilterGroups")).Children[0]);
            groupCheck = Assert.IsType<CheckBox>(expander.Header);
            Assert.True(groupCheck.IsChecked is null);
            groupCheck.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            render.Invoke(window, null);
            Assert.Equal([SoundTags.Key("mood", "Funny"), SoundTags.Key("mood", "Loud")], model.View.SelectedTagKeys);
            Assert.Equal(["Air horn", "Clap", "Loose"], window.SoundButtonsShowing.Select(b => AutomationProperties.GetName(b)));
            Assert.Equal(2, window.GroupHeadersShowing.Count);

            Assert.False(model.SetTagFilter([SoundTags.Key("mood", "Funny"), SoundTags.Key("mood", "Loud")]));
            Assert.Equal(["Air horn", "Clap", "Loose"], window.SoundButtonsShowing.Select(b => AutomationProperties.GetName(b)));
            Assert.Equal(2, window.GroupHeadersShowing.Count);

            var clear = Assert.IsType<Button>(window.FindName("ClearTagFilterButton"));
            Assert.True(clear.IsEnabled);
            AssertKeyboardFocusable(clear);
            clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            render.Invoke(window, null);
            Assert.Equal(["air", "clap", "loose"], model.View.Sounds.Select(s => s.Id));
            Assert.Empty(window.SoundButtonsShowing);
            Assert.Equal(2, window.GroupHeadersShowing.Count);
            window.Close();
        });
    }

    private static void AssertKeyboardFocusable(Control control)
    {
        Assert.True(control.Focusable);
        Assert.True(control.IsTabStop);
    }

    [Fact]
    public void Filter_matching_every_sound_opens_groups_and_clear_restores_them()
    {
        using var thread = new UiThread();
        thread.Run(() =>
        {
            var studio = new InMemoryStudio(new StudioState
            {
                SoundTagGroups = [new SoundTagGroup { Id = "mood", Name = "Mood" }],
                Soundboards =
                [
                    new Soundboard
                    {
                        Id = "b",
                        Groups = [new SoundGroup { Id = "g", Name = "Group" }],
                        Sounds = [new SoundItem { Id = "s", Name = "Sound", GroupId = "g", Tags = [new SoundTag { GroupId = "mood", Name = "Funny" }] }],
                    },
                ],
            });
            using var model = new SoundboardWindowModel(studio, new NoEvents(), new InMemorySettings(), new NoKeys(), new NoRecorder(), new NoMedia(), TimeProvider.System, NullLogger.Instance);
            var window = new GameSoundboardWindow(model, new InMemorySettings(), NullLogger.Instance);
            var render = typeof(GameSoundboardWindow).GetMethod("Render", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!;
            render.Invoke(window, null);
            Assert.Empty(window.SoundButtonsShowing);

            Assert.True(model.SetTagFilter([SoundTags.Key("mood", "Funny")]));
            render.Invoke(window, null);
            Assert.Single(window.SoundButtonsShowing);

            Assert.True(model.SetTagFilter([]));
            render.Invoke(window, null);
            Assert.Empty(window.SoundButtonsShowing);
            window.Close();
        });
    }

    [Fact]
    public void Focused_sound_buttons_edit_from_the_menu_key_or_shift_f10_without_playing_and_video_is_separate()
    {
        using var thread = new UiThread();
        thread.Run(() =>
        {
            var board = new Soundboard { Id = "b", Sounds = [new SoundItem { Id = "s", Name = "Sound" }] };
            var studio = new InMemoryStudio(new StudioState { Soundboards = [board] });
            var events = new NoEvents();
            var recorder = new NoRecorder();
            var video = new NoVideo();
            using var model = new SoundboardWindowModel(studio, events, new InMemorySettings(), new NoKeys(), recorder, new NoMedia(), TimeProvider.System, NullLogger.Instance, video);
            var edits = new List<string>();
            var window = new GameSoundboardWindow(model, new InMemorySettings(), NullLogger.Instance, edits.Add)
            {
                Left = -32000, Top = -32000,
            };
            typeof(GameSoundboardWindow).GetMethod("Render", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!.Invoke(window, null);
            window.Show();
            try
            {
                window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                Assert.False(window.IsActive);
                var sound = Assert.Single(window.SoundButtonsShowing);
                Assert.True(sound.Focusable);
                Assert.True(sound.IsTabStop);
                FocusManager.SetFocusedElement(window, sound);
                Assert.Same(sound, FocusManager.GetFocusedElement(window));
                Assert.Contains("Shift+F10", Assert.IsType<string>(sound.ToolTip));
                Assert.Contains("Menu key", AutomationProperties.GetHelpText(sound));

                KeyEventArgs KeyInput(Key key) => new(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                var menu = KeyInput(Key.Apps);
                sound.RaiseEvent(menu);
                Assert.True(menu.Handled);
                Assert.Equal(["s"], edits);

                var editKey = typeof(GameSoundboardWindow).GetMethod("IsSoundEditKey", BindingFlags.Static | BindingFlags.NonPublic)!;
                bool EditKey(Key key, ModifierKeys modifiers) => (bool)editKey.Invoke(null, [key, modifiers])!;
                Assert.True(EditKey(Key.F10, ModifierKeys.Shift));
                Assert.False(EditKey(Key.F10, ModifierKeys.None));
                Assert.False(EditKey(Key.F10, ModifierKeys.Control));
                Assert.False(EditKey(Key.F10, ModifierKeys.Alt | ModifierKeys.Shift));
                Assert.False(EditKey(Key.Apps, ModifierKeys.Shift));
                var enter = KeyInput(Key.Enter);
                sound.RaiseEvent(enter);
                Assert.False(enter.Handled);
                Assert.Equal(["s"], edits);
                Assert.Equal(0, events.Plays);

                var button = Assert.IsType<Button>(window.FindName("VideoButton"));
                Assert.True(button.IsEnabled);
                Assert.Equal("Start video recording", AutomationProperties.GetName(button));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(1, video.Calls);
                Assert.Equal(0, recorder.Calls);
                Assert.Equal("Stop video recording", AutomationProperties.GetName(button));
                Assert.Equal("Recording · 0:05", Assert.IsType<TextBlock>(window.FindName("VideoStatusText")).Text);
                Assert.Equal("Record sound", Assert.IsType<TextBlock>(window.FindName("RecordText")).Text);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(2, video.Calls);
                Assert.Equal("Start video recording", AutomationProperties.GetName(button));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void The_pop_out_accepts_group_drops_on_unassigned_sound_buttons()
    {
        using var thread = new UiThread();
        thread.Run(() =>
        {
            var board = new Soundboard
            {
                Id = "b",
                Groups = [new SoundGroup { Id = "parent" }, new SoundGroup { Id = "child", ParentId = "parent" }],
                Sounds = [new SoundItem { Id = "first" }, new SoundItem { Id = "second" }],
            };
            var studio = new InMemoryStudio(new StudioState { Soundboards = [board] });
            using var model = new SoundboardWindowModel(studio, new NoEvents(), new InMemorySettings(), new NoKeys(), new NoRecorder(), new NoMedia(), TimeProvider.System, NullLogger.Instance);
            var window = new GameSoundboardWindow(model, new InMemorySettings(), NullLogger.Instance);
            var render = typeof(GameSoundboardWindow).GetMethod("Render", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!;
            render.Invoke(window, null);

            var tile = window.SoundButtonsShowing[0];
            var groupData = new DataObject("StreamStudio.Soundboard.Group", "child");
            var over = Drag(tile, DragDrop.DragOverEvent, groupData);
            Assert.True(over.Handled);
            Assert.Equal(DragDropEffects.Move, over.Effects);
            var drop = Drag(tile, DragDrop.DropEvent, groupData);
            Assert.True(drop.Handled);
            Assert.Null(studio.Current.Soundboards[0].Groups.Single(g => g.Id == "child").ParentId);

            render.Invoke(window, null);
            tile = window.SoundButtonsShowing[0];
            var soundData = new DataObject("StreamStudio.Soundboard.Sound", "second");
            over = Drag(tile, DragDrop.DragOverEvent, soundData);
            Assert.True(over.Handled);
            Assert.Equal(DragDropEffects.Move, over.Effects);
            drop = Drag(tile, DragDrop.DropEvent, soundData);
            Assert.True(drop.Handled);
            Assert.Equal(["second", "first"], studio.Current.Soundboards[0].Sounds.Select(s => s.Id));
            window.Close();
        });
    }

    private static DragEventArgs Drag(UIElement target, RoutedEvent routedEvent, IDataObject data)
    {
        var args = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs), BindingFlags.Instance | BindingFlags.NonPublic, null,
            [data, DragDropKeyStates.LeftMouseButton, DragDropEffects.Move, target, new Point()], null)!;
        args.RoutedEvent = routedEvent;
        target.RaiseEvent(args);
        return args;
    }

    private sealed class RacingStudio(StudioState initial) : InMemoryStudio(initial), IStudioService
    {
        public Action? BeforeUpdate { get; set; }

        StudioState IStudioService.Update(string area, Action<StudioState> mutate, string? description, string? mergeKey)
        {
            var before = BeforeUpdate;
            BeforeUpdate = null;
            before?.Invoke();
            return base.Update(area, mutate, description, mergeKey);
        }
    }

    private sealed class NoAudio : IAudioInputFactory, IAudioDeviceCatalog
    {
        public IAudioInput Open(RecorderSource source, string? deviceId) => throw new InvalidOperationException("These tests never open a device.");
        public IReadOnlyList<AudioDeviceInfo> Microphones() => [];
        public IReadOnlyList<AudioDeviceInfo> Speakers() => [];
    }

    private sealed class NoRecorder : ISoundRecorder
    {
        public int Calls { get; private set; }
        public bool IsOpen => false;
        public event EventHandler? Changed { add { } remove { } }
        public Task<RecordedSound?> RecordAsync(CancellationToken cancellationToken = default) { Calls++; return Task.FromResult<RecordedSound?>(null); }
        public void CloseForQuit() { }
    }

    private sealed class NoKeys : ISoundKeys
    {
        public SoundKeysState State => SoundKeysState.Off;
        public event EventHandler? Changed { add { } remove { } }
        public void StartTest() { }
        public void StopTest() { }
    }

    private sealed class NoEvents : IStudioEvents
    {
        public int Plays { get; private set; }
        public void PlaySound(string soundId) { Plays++; }
        public void PreviewSound(string soundId) { }
        public void StopAllSounds() { }
        public void Celebrate(string goalId) { }
    }

    private sealed class NoVideo : IOfflineRecording
    {
        public OfflineRecordingStatus Status { get; private set; } = new();
        public int Calls { get; private set; }
        public event EventHandler? Changed;

        public Task ToggleAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            Status = Status.Phase == StreamRecordingPhase.Recording ? new() : new(Phase: StreamRecordingPhase.Recording, Elapsed: TimeSpan.FromSeconds(5));
            Changed?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetPausedAsync(bool paused, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<TimeSpan?> MarkAsync(CancellationToken cancellationToken = default) => Task.FromResult<TimeSpan?>(null);
    }

    private sealed class NoMedia : IMediaLibrary
    {
        public Task<MediaImportResult> ImportAsync(Stream content, string originalFileName, MediaKind? expected = null, CancellationToken cancellationToken = default) => Task.FromResult(MediaImportResult.Fail("No media in this test."));
        public Task<MediaImportResult> ImportFileAsync(string path, MediaKind? expected = null, CancellationToken cancellationToken = default) => Task.FromResult(MediaImportResult.Fail("No media in this test."));
        public string? GetPath(string? mediaId) => null;
        public void Delete(string? mediaId) { }
    }

    private sealed class UiThread : IDisposable
    {
        private readonly Thread _thread;
        private readonly Dispatcher _dispatcher;

        public UiThread()
        {
            using var ready = new ManualResetEventSlim();
            Dispatcher? dispatcher = null;
            _thread = new Thread(() =>
            {
                dispatcher = Dispatcher.CurrentDispatcher;
                ready.Set();
                Dispatcher.Run();
            }) { IsBackground = true };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            ready.Wait();
            _dispatcher = dispatcher!;
        }

        public void Run(Action action) => _dispatcher.Invoke(action);

        public void Dispose()
        {
            _dispatcher.InvokeShutdown();
            _thread.Join();
        }
    }
}
