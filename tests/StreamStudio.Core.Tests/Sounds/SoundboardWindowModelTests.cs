using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StreamStudio.Core.Hotkeys;
using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Presentation.Sounds;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Sounds;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Storage;

namespace StreamStudio.Core.Tests.Sounds;

/// <summary>
/// What the open pop-out soundboard shows and does: clicking a sound plays it exactly as the Soundboard page does, she
/// can switch boards (a deleted one falls back to her first), and it only redraws when something she can see changed.
/// </summary>
public sealed class SoundboardWindowModelTests
{
    private readonly InMemoryStudio _studio = new(ThreeBoards());
    private readonly FakeEvents _events = new();
    private readonly InMemorySettings _settings = new();
    private readonly FakeKeys _keys = new();
    private readonly FakeRecorder _recorder = new();
    private readonly FakeVideo _video = new();
    private readonly FakeMedia _media = new();
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-10-23T19:30:00-07:00", CultureInfo.InvariantCulture));

    [Fact]
    public void It_shows_her_first_board_when_she_hasnt_picked_one()
    {
        using var model = NewModel();

        Assert.Equal("b1", model.View.BoardId);
        Assert.Equal(["s1", "s2"], model.View.Sounds.Select(s => s.Id).ToArray());
        Assert.Equal(SoundboardWindowPresenter.View(_studio.Current, null, _keys.State, _time.GetUtcNow()), model.View);
    }

    [Fact]
    public void It_shows_the_board_she_picked_last_time()
    {
        _settings.Update(s => s.SoundboardWindow.BoardId = "b2");

        using var model = NewModel();

        Assert.Equal("b2", model.View.BoardId);
        Assert.Equal(["s3"], model.View.Sounds.Select(s => s.Id).ToArray());
    }

    [Fact]
    public void Tag_filters_are_temporary_and_kept_separately_for_each_board()
    {
        _studio.Current.SoundTagGroups = [new SoundTagGroup { Id = "mood", Name = "Mood" }];
        _studio.Current.Soundboards[0].Sounds[0].Tags = [new SoundTag { GroupId = "mood", Name = "Funny" }];
        _studio.Current.Soundboards[0].Sounds[1].Tags = [new SoundTag { GroupId = "mood", Name = "Loud" }];
        _studio.Current.Soundboards[1].Sounds[0].Tags = [new SoundTag { GroupId = "mood", Name = "Raid" }];
        using var model = NewModel();
        var funny = SoundTags.Key("mood", "Funny");
        var raid = SoundTags.Key("mood", "Raid");

        Assert.True(model.SetTagFilter([funny]));
        Assert.Equal(["s1"], model.View.Sounds.Select(s => s.Id));
        Assert.Equal([funny], model.View.SelectedTagKeys);
        Assert.False(model.SetTagFilter([funny]));

        model.SelectBoard("b2");
        Assert.Equal(["s3"], model.View.Sounds.Select(s => s.Id));
        Assert.Empty(model.View.SelectedTagKeys);
        Assert.True(model.SetTagFilter([raid]));

        model.SelectBoard("b1");
        Assert.Equal(["s1"], model.View.Sounds.Select(s => s.Id));
        Assert.Equal([funny], model.View.SelectedTagKeys);
        Assert.True(model.SetTagFilter([]));
        Assert.Equal(["s1", "s2"], model.View.Sounds.Select(s => s.Id));
        Assert.Empty(model.View.SelectedTagKeys);

        model.SelectBoard("b2");
        Assert.Equal(["s3"], model.View.Sounds.Select(s => s.Id));
        Assert.Equal([raid], model.View.SelectedTagKeys);
    }

    [Fact]
    public void A_board_she_has_deleted_since_falls_back_to_her_first_board()
    {
        _settings.Update(s => s.SoundboardWindow.BoardId = "deleted");

        using var model = NewModel();

        Assert.Equal("b1", model.View.BoardId);
        Assert.Equal(1, _settings.Updates);
    }

    [Fact]
    public void When_the_board_showing_is_deleted_her_first_board_shows_and_with_none_left_it_says_so()
    {
        using var model = NewModel();
        model.SelectBoard("b2");
        var changes = 0;
        model.Changed += (_, _) => changes++;

        _studio.Current.Soundboards.RemoveAll(b => b.Id == "b2");
        _studio.RaiseChanged(StudioAreas.Soundboards);

        Assert.Equal("b1", model.View.BoardId);
        Assert.Equal(["b1", "b3"], model.View.Boards.Select(b => b.Id).ToArray());
        Assert.Equal(1, changes);

        _studio.Current.Soundboards.Clear();
        _studio.RaiseChanged(StudioAreas.Soundboards);

        Assert.Null(model.View.BoardId);
        Assert.Empty(model.View.Boards);
        Assert.Empty(model.View.Sounds);
        Assert.Equal(SoundboardWindowPresenter.NoBoards, model.View.Empty);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Clicking_a_sound_plays_it_the_way_the_Soundboard_page_does()
    {
        using var model = NewModel();

        Assert.True(model.Play("s2"));

        // PlaySound is what the Soundboard page's buttons use, so "On stream" and "Only me" still decide where it plays.
        Assert.Equal(["s2"], _events.Played);
        Assert.Equal(0, _events.Previews);
        Assert.Equal(0, _events.StopAlls);
    }

    [Fact]
    public void A_sound_deleted_meanwhile_doesnt_play()
    {
        using var model = NewModel();

        Assert.False(model.Play("deleted"));
        Assert.False(model.Play(""));
        Assert.False(model.Play(null!));

        Assert.Empty(_events.Played);
    }

    [Fact]
    public void Stop_all_stops_every_sound()
    {
        using var model = NewModel();

        model.StopAll();

        Assert.Equal(1, _events.StopAlls);
        Assert.Empty(_events.Played);
    }

    [Fact]
    public async Task The_popout_records_a_sound_with_its_full_capture_and_selected_group()
    {
        _studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Groups.Add(new SoundGroup { Id = "group" }));
        _recorder.OnRecord = _ => new RecordedSound("selected.wav", "Cheer") { OriginalFilePath = "original.wav", Trim = new SoundTrim { StartSeconds = 1.5 } };
        using var model = NewModel();

        Assert.True((await model.RecordSoundAsync("group")).Added);

        Assert.Equal("original.wav", Assert.Single(_media.Paths));
        var added = _studio.Current.Soundboards[0].Sounds.Last();
        Assert.Equal("Cheer", added.Name);
        Assert.Equal("group", added.GroupId);
        Assert.Equal(1.5, added.Trim!.StartSeconds);
        Assert.Equal("test-media", added.MediaId);
        Assert.Equal("Record a sound", model.View.Recording.Name);
    }

    [Fact]
    public void A_sound_can_be_dragged_to_another_group_and_put_before_a_sound()
    {
        _studio.Update(StudioAreas.Soundboards, state =>
        {
            var board = state.Soundboards[0];
            board.Groups.Add(new SoundGroup { Id = "g1", Name = "One" });
            board.Groups.Add(new SoundGroup { Id = "g2", Name = "Two" });
            board.Sounds[0].GroupId = "g1";
            board.Sounds[1].GroupId = "g2";
        });
        using var model = NewModel();
        var updates = _studio.Updates;

        Assert.True(model.MoveSound("s1", "g2", "s2"));

        var board = model.View;
        Assert.Equal("g2", board.Sounds[0].GroupId);
        Assert.Equal(["s1", "s2"], model.View.Sounds.Where(s => s.GroupId == "g2").Select(s => s.Id).ToArray());
        Assert.Equal(HistoryWords.MovedSoundToAnotherGroup, Assert.Single(_studio.Descriptions.Skip(updates)));
        Assert.Equal(updates + 1, _studio.Updates);
    }

    [Fact]
    public void A_sound_can_be_reordered_without_becoming_part_of_another_group()
    {
        _studio.Update(StudioAreas.Soundboards, state =>
        {
            var board = state.Soundboards[0];
            board.Groups.Add(new SoundGroup { Id = "g", Name = "Funny" });
            board.Sounds[0].GroupId = "g";
            board.Sounds[1].GroupId = "g";
        });
        using var model = NewModel();
        var updates = _studio.Updates;

        Assert.True(model.MoveSound("s2", "g", "s1"));

        Assert.Equal(["s2", "s1"], model.View.Sounds.Select(s => s.Id).ToArray());
        Assert.Equal(HistoryWords.ReorderedSound, Assert.Single(_studio.Descriptions.Skip(updates)));
        Assert.False(model.MoveSound("s2", "g", "s2"));
        Assert.False(model.MoveSound("s2", "missing", null));
        Assert.Equal(updates + 1, _studio.Updates);
    }

    [Fact]
    public async Task Its_record_button_opens_the_sound_recorder_and_stays_clickable_while_it_is_open()
    {
        using var model = NewModel();
        var changes = 0;
        model.Changed += (_, _) => changes++;

        await model.RecordSoundAsync();
        Assert.Equal(1, _recorder.Opens);
        Assert.NotNull(_recorder.Groups);
        Assert.Equal("b1", _recorder.GroupsBoard);

        _recorder.SetOpen(true);

        Assert.Equal(("Record sound", "The sound recorder is open. Bring it to the front."), (model.View.Recording.Label, model.View.Recording.Name));
        Assert.True(model.View.Recording.Active);
        Assert.False(model.View.Recording.Busy);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Video_recording_can_start_stop_and_update_independently_of_the_sound_recorder()
    {
        using var model = NewModel();
        var changes = 0;
        model.Changed += (_, _) => changes++;

        Assert.True(model.CanRecordVideo);
        Assert.Equal("Record video", model.View.VideoRecording.Label);
        _recorder.SetOpen(true);
        Assert.True(model.View.Recording.Active);
        Assert.Equal("Record video", model.View.VideoRecording.Label);
        await model.ToggleVideoRecordingAsync();
        Assert.Equal(1, _video.Toggles);
        Assert.Equal("Stop 0:05", model.View.VideoRecording.Label);
        Assert.True(model.View.Recording.Active);
        Assert.Equal(2, changes);

        _video.Set(new(Phase: StreamRecordingPhase.Recording, Elapsed: TimeSpan.FromSeconds(6)));
        Assert.Equal("Recording · 0:06", model.View.VideoRecording.Detail);
        await model.ToggleVideoRecordingAsync();
        Assert.Equal(2, _video.Toggles);
        Assert.Equal("Record video", model.View.VideoRecording.Label);
        Assert.True(model.View.Recording.Active);
        Assert.Equal(0, _recorder.Opens);
    }

    [Fact]
    public async Task A_saved_sound_is_added_to_the_board_and_group_chosen_in_the_recorder()
    {
        _studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Groups.Add(new SoundGroup { Id = "g", Name = "Greetings" }));
        using var model = NewModel();
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".wav");
        File.WriteAllText(path, "sound");
        _recorder.OnRecord = groups =>
        {
            groups.GroupId = "g";
            return new RecordedSound(path, "Hello");
        };

        var result = await model.RecordSoundAsync();

        Assert.True(result.Added);
        Assert.Null(result.Problem);
        Assert.Equal(path, Assert.Single(_media.Paths));
        Assert.False(File.Exists(path));
        var sound = _studio.Current.Soundboards[0].Sounds.Last();
        Assert.Equal(("Hello", "g", "test-media"), (sound.Name, sound.GroupId, sound.MediaId));
        Assert.Equal(HistoryWords.AddedSounds(1), _studio.Descriptions.Last());
    }

    [Fact]
    public async Task A_failed_import_never_adds_the_sound_and_discards_its_temporary_file()
    {
        using var model = NewModel();
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".wav");
        File.WriteAllText(path, "sound");
        _recorder.OnRecord = _ => new RecordedSound(path, "Hello");
        _media.Failure = "That sound could not be added.";

        var result = await model.RecordSoundAsync();

        Assert.False(result.Added);
        Assert.Equal(_media.Failure, result.Problem);
        Assert.Equal(2, _studio.Current.Soundboards[0].Sounds.Count);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Groups_can_be_made_nested_and_reordered_without_losing_their_sounds()
    {
        _studio.Update(StudioAreas.Soundboards, state =>
        {
            state.Soundboards[0].Groups.Add(new SoundGroup { Id = "g", Name = "Greetings" });
            state.Soundboards[0].Groups.Add(new SoundGroup { Id = "h", Name = "Other" });
            state.Soundboards[0].Sounds[0].GroupId = "g";
        });
        using var model = NewModel();

        var (group, problem) = model.CreateGroup("Tony Soprano", "g");
        Assert.Null(problem);
        Assert.NotNull(group);
        Assert.True(model.MoveGroup(group.Id, "h"));
        Assert.Equal("h", model.View.Groups.Single(g => g.Id == group.Id).ParentId);
        Assert.False(model.MoveGroup("h", group.Id));
        Assert.True(model.MoveGroup("h", null, "g"));
        Assert.Equal(["h", "g"], model.View.Groups.Where(g => g.ParentId is null).Select(g => g.Id));
        Assert.Equal("g", model.View.Sounds[0].GroupId);
    }

    [Fact]
    public void Picking_a_board_shows_it_and_remembers_it_once()
    {
        using var model = NewModel();
        var changes = 0;
        model.Changed += (_, _) => changes++;

        model.SelectBoard("b2");
        model.SelectBoard("b2");

        Assert.Equal("b2", model.View.BoardId);
        Assert.Equal([false, true, false], model.View.Boards.Select(b => b.Selected).ToArray());
        Assert.Equal(["s3"], model.View.Sounds.Select(s => s.Id).ToArray());
        Assert.Equal("b2", _settings.Current.SoundboardWindow.BoardId);
        Assert.Equal(1, _settings.Updates);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Picking_the_board_that_is_showing_remembers_it_without_redrawing()
    {
        using var model = NewModel();
        var changes = 0;
        model.Changed += (_, _) => changes++;

        model.SelectBoard("b1");

        Assert.Equal(0, changes);
        Assert.Equal("b1", _settings.Current.SoundboardWindow.BoardId);
        Assert.Equal(1, _settings.Updates);
    }

    [Fact]
    public void Picking_a_board_that_isnt_there_does_nothing()
    {
        using var model = NewModel();
        var changes = 0;
        model.Changed += (_, _) => changes++;

        model.SelectBoard("deleted");
        model.SelectBoard("");
        model.SelectBoard(null!);

        Assert.Equal("b1", model.View.BoardId);
        Assert.Null(_settings.Current.SoundboardWindow.BoardId);
        Assert.Equal(0, _settings.Updates);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void It_still_switches_boards_when_it_cant_remember_which()
    {
        using var model = NewModel();
        _settings.Fail = true;

        model.SelectBoard("b2");

        Assert.Equal("b2", model.View.BoardId);
        Assert.Null(_settings.Current.SoundboardWindow.BoardId);
    }

    [Fact]
    public void It_only_redraws_when_something_she_can_see_changed()
    {
        using var model = NewModel();
        var changes = 0;
        model.Changed += (_, _) => changes++;

        // Her sounds were saved, but nothing on the window looks different.
        _studio.RaiseChanged(StudioAreas.Soundboards);
        _studio.Current.Soundboards[0].Sounds[0].Volume = 0.3;
        _studio.Current.SoundsOnStream = false;
        _studio.RaiseChanged(StudioAreas.Soundboards);
        Assert.False(model.Refresh());
        Assert.Equal(0, changes);

        // She renamed a sound.
        _studio.Current.Soundboards[0].Sounds[0].Name = "Big air horn";
        _studio.RaiseChanged(StudioAreas.Soundboards);

        Assert.Equal(1, changes);
        Assert.Equal("Big air horn", model.View.Sounds[0].Name);
    }

    [Fact]
    public void Other_parts_of_the_studio_changing_dont_make_it_look_again()
    {
        using var model = NewModel();
        var changes = 0;
        model.Changed += (_, _) => changes++;
        _studio.Current.Soundboards[0].Sounds[0].Name = "Big air horn";

        _studio.RaiseChanged(StudioAreas.Stickers);
        _studio.RaiseChanged(StudioAreas.Chat);

        Assert.Equal(0, changes);
        Assert.Equal("Air horn", model.View.Sounds[0].Name);

        // Everything changed at once (a backup was loaded, say).
        _studio.RaiseChanged(StudioAreas.All);

        Assert.Equal(1, changes);
        Assert.Equal("Big air horn", model.View.Sounds[0].Name);
    }

    [Fact]
    public void Its_keys_line_follows_her_sound_keys()
    {
        using var model = NewModel();
        var changes = 0;
        model.Changed += (_, _) => changes++;
        Assert.Equal(SoundKeysPresenter.ShortOff, model.View.KeysStatus);
        Assert.True(model.View.ShowsTest);
        Assert.Equal(SoundKeysPresenter.TestLabel, model.View.TestLabel);

        _keys.Set(new SoundKeysState(true, null, null));
        Assert.Equal(1, changes);
        Assert.Equal(SoundKeysPresenter.ShortLive, model.View.KeysStatus);
        Assert.False(model.View.ShowsTest);

        _keys.Set(new SoundKeysState(false, _time.GetUtcNow().AddMinutes(1), null));
        Assert.Equal(2, changes);
        Assert.Equal(SoundKeysPresenter.ShortGrace, model.View.KeysStatus);

        _keys.Set(SoundKeysState.Off);
        Assert.Equal(3, changes);
        Assert.Equal(SoundKeysPresenter.ShortOff, model.View.KeysStatus);

        // The same again doesn't redraw.
        _keys.Set(SoundKeysState.Off);
        Assert.Equal(3, changes);
    }

    [Fact]
    public void While_she_tests_her_keys_the_countdown_redraws_only_when_the_seconds_change()
    {
        using var model = NewModel();
        _keys.Set(new SoundKeysState(false, null, _time.GetUtcNow().AddMinutes(10)));
        var changes = 0;
        model.Changed += (_, _) => changes++;
        Assert.Equal("Testing sound keys: 10:00 left", model.View.KeysStatus);
        Assert.True(model.View.Testing);
        Assert.Equal(SoundKeysPresenter.StopTestLabel, model.View.TestLabel);

        _time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.False(model.Refresh());
        Assert.Equal(0, changes);

        _time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.True(model.Refresh());
        Assert.Equal(1, changes);
        Assert.Equal("Testing sound keys: 9:59 left", model.View.KeysStatus);
    }

    [Fact]
    public void The_test_button_starts_her_key_test_and_stops_it()
    {
        using var model = NewModel();

        model.ToggleTest();
        Assert.Equal((1, 0), (_keys.Starts, _keys.Stops));

        _keys.Set(new SoundKeysState(false, null, _time.GetUtcNow().AddMinutes(10)));
        model.ToggleTest();
        Assert.Equal((1, 1), (_keys.Starts, _keys.Stops));
    }

    [Fact]
    public async Task Once_it_is_closed_it_stops_listening_and_never_redraws()
    {
        var model = NewModel();
        var changes = 0;
        model.Changed += (_, _) => changes++;

        model.Dispose();

        Assert.False(_studio.HasListeners);
        Assert.False(_keys.HasListeners);
        Assert.False(_recorder.HasListeners);
        Assert.False(_video.HasListeners);
        _studio.Current.Soundboards[0].Sounds[0].Name = "Big air horn";
        Assert.False(model.Refresh());
        model.SelectBoard("b2");
        await model.RecordSoundAsync();
        await model.ToggleVideoRecordingAsync();
        Assert.Equal(0, _recorder.Opens);
        Assert.Equal(0, _video.Toggles);
        Assert.Equal(0, changes);
        Assert.Equal(0, _settings.Updates);
        Assert.Equal("b1", model.View.BoardId);
    }

    [Fact]
    public void It_needs_its_parts()
    {
        var log = NullLogger.Instance;

        Assert.Throws<ArgumentNullException>(() => new SoundboardWindowModel(null!, _events, _settings, _keys, _recorder, _media, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundboardWindowModel(_studio, null!, _settings, _keys, _recorder, _media, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundboardWindowModel(_studio, _events, null!, _keys, _recorder, _media, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundboardWindowModel(_studio, _events, _settings, null!, _recorder, _media, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundboardWindowModel(_studio, _events, _settings, _keys, null!, _media, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundboardWindowModel(_studio, _events, _settings, _keys, _recorder, null!, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundboardWindowModel(_studio, _events, _settings, _keys, _recorder, _media, null!, log));
        Assert.Throws<ArgumentNullException>(() => new SoundboardWindowModel(_studio, _events, _settings, _keys, _recorder, _media, _time, null!));
    }

    private SoundboardWindowModel NewModel() => new(_studio, _events, _settings, _keys, _recorder, _media, _time, NullLogger.Instance, _video);

    private static StudioState ThreeBoards() => new()
    {
        Soundboards =
        {
            new Soundboard
            {
                Id = "b1",
                Name = "Soundboard",
                Sounds =
                {
                    new SoundItem { Id = "s1", Name = "Air horn", Hotkey = "Ctrl+Alt+Digit1" },
                    new SoundItem { Id = "s2", Name = "Applause" },
                },
            },
            new Soundboard { Id = "b2", Name = "Raid", Sounds = { new SoundItem { Id = "s3", Name = "Drum roll" } } },
            new Soundboard { Id = "b3", Name = "Empty" },
        },
    };

    private sealed class FakeEvents : IStudioEvents
    {
        public List<string> Played { get; } = [];

        public int Previews { get; private set; }

        public int StopAlls { get; private set; }

        public void PlaySound(string soundId) => Played.Add(soundId);

        public void PreviewSound(string soundId) => Previews++;

        public void StopAllSounds() => StopAlls++;

        public void Celebrate(string goalId)
        {
        }
    }

    private sealed class FakeKeys : ISoundKeys
    {
        public SoundKeysState State { get; private set; } = SoundKeysState.Off;

        public int Starts { get; private set; }

        public int Stops { get; private set; }

        public bool HasListeners => Changed is not null;

        public event EventHandler? Changed;

        public void Set(SoundKeysState state)
        {
            State = state;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void StartTest() => Starts++;

        public void StopTest() => Stops++;
    }

    private sealed class FakeRecorder : ISoundRecorder
    {
        public bool IsOpen { get; private set; }

        public int Opens { get; private set; }

        public SoundboardGroupPicker? Groups { get; private set; }

        public string? GroupsBoard => Groups?.BoardId;

        public Func<SoundboardGroupPicker, RecordedSound?>? OnRecord { get; set; }

        public bool HasListeners => Changed is not null;

        public event EventHandler? Changed;

        public void SetOpen(bool open)
        {
            IsOpen = open;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public Task<RecordedSound?> RecordAsync(CancellationToken cancellationToken = default)
        {
            Opens++;
            return Task.FromResult<RecordedSound?>(null);
        }

        public Task<RecordedSound?> RecordAsync(SoundboardGroupPicker groups, CancellationToken cancellationToken = default)
        {
            Opens++;
            Groups = groups;
            return Task.FromResult(OnRecord?.Invoke(groups));
        }

        public void CloseForQuit() { }
    }

    private sealed class FakeVideo : IOfflineRecording
    {
        public OfflineRecordingStatus Status { get; private set; } = new();
        public int Toggles { get; private set; }
        public bool HasListeners => Changed is not null;
        public event EventHandler? Changed;

        public void Set(OfflineRecordingStatus status)
        {
            Status = status;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public Task ToggleAsync(CancellationToken cancellationToken = default)
        {
            Toggles++;
            Set(Status.Phase == StreamRecordingPhase.Recording ? new() : new(Phase: StreamRecordingPhase.Recording, Elapsed: TimeSpan.FromSeconds(5)));
            return Task.CompletedTask;
        }

        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetPausedAsync(bool paused, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<TimeSpan?> MarkAsync(CancellationToken cancellationToken = default) => Task.FromResult<TimeSpan?>(null);
    }

    private sealed class FakeMedia : IMediaLibrary
    {
        public List<string> Paths { get; } = [];
        public string? Failure { get; set; }

        public Task<MediaImportResult> ImportAsync(Stream content, string originalFileName, MediaKind? expected = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Failure is null ? new MediaImportResult("test-media", MediaKind.Audio, null, null, null) : MediaImportResult.Fail(Failure));

        public Task<MediaImportResult> ImportFileAsync(string path, MediaKind? expected = null, CancellationToken cancellationToken = default)
        {
            Paths.Add(path);
            return ImportAsync(Stream.Null, Path.GetFileName(path), expected, cancellationToken);
        }

        public string? GetPath(string? mediaId) => null;

        public void Delete(string? mediaId) { }
    }
}
