using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StreamStudio.Core.History;
using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Tests.History;

/// <summary>Changes recorded at the stores, undone property by property, with the files they refer to kept until nothing needs them.</summary>
public sealed class StoreHistoryTests : IDisposable
{
    private const string FileA = "0123456789abcdef0123456789abcdef.mp3";
    private const string FileB = "fedcba9876543210fedcba9876543210.mp3";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-history-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly UndoHistory _history;
    private readonly StudioService _studio;
    private readonly SettingsService _settings;

    public StoreHistoryTests()
    {
        var paths = AppPaths.ForRoot(_root);
        paths.EnsureCreated();
        _history = new UndoHistory(_time, NullLogger<UndoHistory>.Instance, null);
        _studio = new StudioService(paths, _time, NullLogger<StudioService>.Instance, _history);
        _settings = new SettingsService(paths, NullLogger<SettingsService>.Instance, _history);
    }

    public void Dispose()
    {
        _studio.Dispose();
        _history.Dispose();
        // The final save can still be closing studio.json.tmp for a moment.
        for (var attempt = 0; Directory.Exists(_root); attempt++)
        {
            try { Directory.Delete(_root, true); }
            catch (IOException) when (attempt < 20) { Thread.Sleep(50); }
        }
    }

    private Goal TheGoal => _studio.Current.Goals.Single();

    private void AddGoal() => _studio.Update(StudioAreas.Goals, s => s.Goals.Add(new Goal { Id = "goal", Title = "Subs", Current = 0, Target = 100 }));

    [Fact]
    public async Task A_goal_renamed_while_twitch_progress_arrives_undoes_the_name_and_keeps_the_progress()
    {
        AddGoal();
        _studio.Update(StudioAreas.Goals, s => s.Goals[0].Title = "Sub goal", "Renamed the goal");
        _studio.Update(StudioAreas.Goals, s => s.Goals[0].Current = 12);

        var result = await _history.UndoAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Done);
        Assert.Equal("Subs", TheGoal.Title);
        Assert.Equal(12, TheGoal.Current);
        Assert.Null(result.NoteText);

        _studio.Update(StudioAreas.Goals, s => s.Goals[0].Current = 15);
        await _history.RedoAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Sub goal", TheGoal.Title);
        Assert.Equal(15, TheGoal.Current);
    }

    [Fact]
    public async Task Twitch_progress_that_arrives_before_the_rename_is_not_taken_back_either()
    {
        AddGoal();
        _studio.Update(StudioAreas.Goals, s => s.Goals[0].Current = 7);
        _studio.Update(StudioAreas.Goals, s => s.Goals[0].Title = "Sub goal", "Renamed the goal");

        await _history.UndoAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Subs", TheGoal.Title);
        Assert.Equal(7, TheGoal.Current);
    }

    [Fact]
    public async Task A_property_that_changed_again_since_is_left_alone_and_said_so()
    {
        AddGoal();
        _studio.Update(StudioAreas.Goals, s => s.Goals[0].Title = "Sub goal", "Renamed the goal");
        _studio.Update(StudioAreas.Goals, s => s.Goals[0].Title = "Something else");

        var result = await _history.UndoAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Something else", TheGoal.Title);
        Assert.False(string.IsNullOrWhiteSpace(result.NoteText));
        var jargon = new[] { "error", "http", "oauth", "token", "scope", "401" };
        Assert.DoesNotContain(jargon, j => result.NoteText!.Contains(j, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task An_undo_puts_back_a_deleted_item_and_its_place_in_the_list()
    {
        _studio.Update(StudioAreas.Goals, s => s.Goals.AddRange([new Goal { Id = "a", Title = "A" }, new Goal { Id = "b", Title = "B" }, new Goal { Id = "c", Title = "C" }]));
        _studio.Update(StudioAreas.Goals, s => s.Goals.RemoveAll(g => g.Id == "b"), "Deleted “B”");
        Assert.Equal(["a", "c"], _studio.Current.Goals.Select(g => g.Id));

        await _history.UndoAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["a", "b", "c"], _studio.Current.Goals.Select(g => g.Id));

        await _history.RedoAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["a", "c"], _studio.Current.Goals.Select(g => g.Id));
    }

    [Fact]
    public async Task Changes_made_without_a_description_outside_an_action_are_not_recorded()
    {
        AddGoal();
        _studio.Update(StudioAreas.Goals, s => s.Goals[0].Current = 3);
        Assert.Empty(_history.UndoItems);
        Assert.False((await _history.UndoAsync(TestContext.Current.CancellationToken)).Done);
    }

    [Fact]
    public async Task An_action_that_touches_the_studio_and_the_settings_makes_one_entry_and_undoes_both()
    {
        AddGoal();

        await _history.RunActionAsync("test", "Changed the goal and the theme", _ =>
        {
            _studio.Update(StudioAreas.Goals, s => s.Goals[0].Title = "New title");
            _settings.Update(s => s.Theme = ThemePreference.Dark);
            return Task.FromResult(true);
        }, TestContext.Current.CancellationToken);

        var item = Assert.Single(_history.UndoItems);
        Assert.Equal("Changed the goal and the theme", item.Description);

        await _history.UndoAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Subs", TheGoal.Title);
        Assert.Equal(ThemePreference.System, _settings.Current.Theme);

        await _history.RedoAsync(TestContext.Current.CancellationToken);
        Assert.Equal("New title", TheGoal.Title);
        Assert.Equal(ThemePreference.Dark, _settings.Current.Theme);
    }

    [Fact]
    public async Task Settings_use_an_allow_list_and_never_record_dismissed_notes_or_window_placement()
    {
        _settings.Update(s => s.DismissedDeviceShares.Add("Capture card"), "Dismissed a note");
        _settings.Update(s => s.Window = new WindowPlacement { Left = 10, Top = 20, Width = 800, Height = 600 }, "Moved the window");
        Assert.Empty(_history.UndoItems);

        _settings.Update(s => s.Theme = ThemePreference.Light, "Chose the light theme");
        Assert.Single(_history.UndoItems);

        await _history.UndoAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ThemePreference.System, _settings.Current.Theme);
        Assert.Contains("Capture card", _settings.Current.DismissedDeviceShares);
        Assert.NotNull(_settings.Current.Window);
    }

    [Fact]
    public async Task Soundboard_group_renames_merge_and_undo_and_redo_without_recording_a_duplicate()
    {
        var boardId = _studio.Current.Soundboards[0].Id;
        _studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Groups.AddRange(
            [new SoundGroup { Id = "first", Name = "Original" }, new SoundGroup { Id = "second", Name = "Other" }]));

        Assert.Equal(SoundboardGroups.GroupNameTaken, SoundboardGroups.Rename(_studio, boardId, "first", " OTHER "));
        Assert.Empty(_history.UndoItems);
        Assert.Null(SoundboardGroups.Rename(_studio, boardId, "first", " New "));
        Assert.Null(SoundboardGroups.Rename(_studio, boardId, "first", " Latest "));
        Assert.Equal(HistoryWords.RenamedGroup, Assert.Single(_history.UndoItems).Description);

        var result = await _history.UndoAsync(TestContext.Current.CancellationToken);
        Assert.True(result.Done);
        Assert.Equal("Original", _studio.Current.Soundboards[0].Groups[0].Name);
        Assert.Equal("Other", _studio.Current.Soundboards[0].Groups[1].Name);

        result = await _history.RedoAsync(TestContext.Current.CancellationToken);
        Assert.True(result.Done);
        Assert.Equal("Latest", _studio.Current.Soundboards[0].Groups[0].Name);
        Assert.Equal("Other", _studio.Current.Soundboards[0].Groups[1].Name);
    }

    [Fact]
    public async Task A_file_stays_while_an_undo_entry_could_bring_it_back_and_goes_after_the_state_is_saved()
    {
        var media = new FakeMedia();
        using var janitor = new JanitorHandle(_history, _studio, media);
        _studio.Update(StudioAreas.Soundboards, s => s.Soundboards[0].Sounds.Add(new SoundItem { Id = "s", Name = "Pop", MediaId = FileA }));
        _studio.Update(StudioAreas.Soundboards, s => s.Soundboards[0].Sounds.Clear(), "Deleted “Pop”");

        // The entry that can bring it back keeps the file.
        await janitor.Value.SweepAsync(TestContext.Current.CancellationToken);
        Assert.Empty(media.Deleted);
        Assert.True(_history.IsFileReferenced(FileA));

        await _history.UndoAsync(TestContext.Current.CancellationToken);
        Assert.Equal(FileA, _studio.Current.Soundboards[0].Sounds.Single().MediaId);

        await _history.RedoAsync(TestContext.Current.CancellationToken);
        _history.RemoveWhere(_ => true);
        await janitor.Value.SweepAsync(TestContext.Current.CancellationToken);
        Assert.Equal([FileA], media.Deleted);
        Assert.Empty(_studio.Current.Soundboards[0].Sounds);
    }

    [Fact]
    public async Task Replacing_a_file_keeps_the_old_one_until_that_entry_is_gone()
    {
        var media = new FakeMedia();
        using var janitor = new JanitorHandle(_history, _studio, media);
        _studio.Update(StudioAreas.Soundboards, s => s.Soundboards[0].Sounds.Add(new SoundItem { Id = "s", Name = "Pop", MediaId = FileA }));
        _studio.Update(StudioAreas.Soundboards, s => s.Soundboards[0].Sounds[0].MediaId = FileB, "Changed the sound");

        Assert.True(_history.IsFileReferenced(FileA));
        Assert.True(_history.IsFileReferenced(FileB));
        await janitor.Value.SweepAsync(TestContext.Current.CancellationToken);
        Assert.Empty(media.Deleted);

        await _history.UndoAsync(TestContext.Current.CancellationToken);
        Assert.Equal(FileA, _studio.Current.Soundboards[0].Sounds[0].MediaId);

        // Undone and then replaced by a new change: the redo is gone, so the file nothing refers to can go.
        _studio.Update(StudioAreas.Soundboards, s => s.Soundboards[0].Sounds[0].Name = "Pop 2", "Renamed the sound");
        await janitor.Value.SweepAsync(TestContext.Current.CancellationToken);
        Assert.Equal([FileB], media.Deleted);
        Assert.DoesNotContain(FileA, media.Deleted);
    }

    [Fact]
    public async Task A_deleted_file_is_kept_while_an_entry_holds_it_and_the_undo_runs_once()
    {
        var undone = false;
        _history.Record(new DelegateEntry("Deleted “Pop”", "soundboards", _ => { undone = true; return Task.CompletedTask; }, files: [FileA]));

        Assert.Single(_history.UndoItems);
        Assert.True(_history.IsFileReferenced(FileA));

        var result = await _history.UndoAsync(TestContext.Current.CancellationToken);
        Assert.True(result.Done);
        Assert.True(undone);
        Assert.Empty(_history.RedoItems);
    }

    private sealed class FakeMedia : IMediaLibrary
    {
        public List<string> Deleted { get; } = [];

        public Task<MediaImportResult> ImportAsync(Stream content, string originalFileName, MediaKind? expected = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<MediaImportResult> ImportFileAsync(string path, MediaKind? expected = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public string? GetPath(string? mediaId) => null;

        public void Delete(string? mediaId)
        {
            if (mediaId is not null) Deleted.Add(mediaId);
        }
    }

    private sealed class JanitorHandle : IDisposable
    {
        public JanitorHandle(IUndoHistory history, IStudioService studio, IMediaLibrary media)
        {
            Value = new HistoryFileJanitor(history, studio, media, NullLogger<HistoryFileJanitor>.Instance);
            Value.StartAsync(default).GetAwaiter().GetResult();
        }

        public HistoryFileJanitor Value { get; }

        public void Dispose() => Value.StopAsync(default).GetAwaiter().GetResult();
    }
}
