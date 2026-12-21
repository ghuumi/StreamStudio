using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StreamStudio.Core.History;
using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Tests.Studio;

public sealed class StudioServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-studio-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

    [Fact]
    public async Task DebouncesAndFlushesStudioFile()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        var time = new FakeTimeProvider();
        var service = new StudioService(paths, time, NullLogger<StudioService>.Instance);
        service.Update(StudioAreas.Chat, s => s.Chat.MaxMessages = 75);
        Assert.False(File.Exists(paths.StudioFile));
        time.Advance(TimeSpan.FromMilliseconds(501));
        await Task.Delay(50);
        Assert.True(File.Exists(paths.StudioFile));
        Assert.Equal(50, service.Current.Chat.MaxMessages);
        service.Update(StudioAreas.Chat, s => s.Chat.MaxMessages = 2);
        await service.FlushAsync();
        Assert.Contains("\"maxMessages\": 2", File.ReadAllText(paths.StudioFile));
    }

    [Fact]
    public async Task Confirmed_save_reports_failure_and_can_retry()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        using var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);
        service.Update(StudioAreas.Chat, s => s.Chat.MaxMessages = 17);
        Directory.CreateDirectory(paths.StudioFile);

        Assert.False(await service.FlushAndConfirmAsync());
        Directory.Delete(paths.StudioFile);
        Assert.True(await service.FlushAndConfirmAsync());
        Assert.Contains("\"maxMessages\": 17", File.ReadAllText(paths.StudioFile));
    }

    [Fact]
    public async Task Confirmed_save_after_dispose_says_no_and_writes_nothing()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);
        service.Dispose();
        if (File.Exists(paths.StudioFile)) File.Delete(paths.StudioFile);

        Assert.False(await service.FlushAndConfirmAsync());
        Assert.False(File.Exists(paths.StudioFile));
    }

    [Fact]
    public async Task Flush_waits_for_a_save_the_timer_already_started_so_quitting_cannot_beat_it()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        using var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);
        var gate = (SemaphoreSlim)PrivateField("_saveGate").GetValue(service)!;
        await gate.WaitAsync(TestContext.Current.CancellationToken);

        // The change is already taken by a save that is still writing, so nothing is dirty.
        var flush = service.FlushAsync();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(flush.IsCompleted);

        gate.Release();
        await flush.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Flush_also_waits_for_a_save_that_took_the_change_but_has_not_reached_the_write_yet()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        using var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);
        var inFlight = PrivateField("_savesInFlight");
        inFlight.SetValue(service, 1);

        var flush = service.FlushAsync();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(flush.IsCompleted);

        inFlight.SetValue(service, 0);
        await flush.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Stale_confirmed_save_cannot_overwrite_a_newer_snapshot()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        using var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);
        var gate = (SemaphoreSlim)PrivateField("_saveGate").GetValue(service)!;
        await gate.WaitAsync();
        service.Update(StudioAreas.Chat, s => s.Chat.MaxMessages = 2);
        var older = service.FlushAndConfirmAsync();
        service.Update(StudioAreas.Chat, s => s.Chat.MaxMessages = 17);
        var newer = service.FlushAndConfirmAsync();
        gate.Release();

        Assert.False(await older);
        Assert.True(await newer);
        Assert.Contains("\"maxMessages\": 17", File.ReadAllText(paths.StudioFile));
    }

    [Fact]
    public void NormalizationPreservesContentButFixesReferencesAndValues()
    {
        var state = StudioState.CreateDefault();
        state.Soundboards.Clear();
        state.Stickers.Add(new Sticker { Id = "same", Opacity = 9, Box = new LayoutBox { Width = 0, Height = -1 }, AutoHideSeconds = 0 });
        state.Stickers.Add(new Sticker { Id = "same" });
        state.StickerGroups.Add(new StickerGroup { StickerIds = ["same", "missing", "same"] });
        state.ActiveScreenId = "missing";
        state.Chat.MaxMessages = 99;
        var normalized = StudioService.Normalize(state);
        Assert.Single(normalized.Soundboards);
        Assert.NotEqual(normalized.Stickers[0].Id, normalized.Stickers[1].Id);
        Assert.Equal(1, normalized.Stickers[0].Opacity);
        Assert.Equal(1, normalized.Stickers[0].Box.Width);
        Assert.Null(normalized.ActiveScreenId);
        Assert.Equal(50, normalized.Chat.MaxMessages);
        Assert.DoesNotContain("missing", normalized.StickerGroups[0].StickerIds);
    }

    [Fact]
    public async Task Sound_groups_and_membership_survive_saving_and_invalid_memberships_become_unassigned()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        using (var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance))
        {
            service.Update(StudioAreas.Soundboards, state =>
            {
                var board = state.Soundboards[0];
                board.Groups.Add(new SoundGroup { Id = "group", Name = "Funny", Color = "#123456" });
                board.Groups.Add(new SoundGroup { Id = "nested", Name = "Nested", ParentId = "group" });
                board.Sounds.Add(new SoundItem { Id = "assigned", GroupId = "group", Color = "#ABCDEF" });
                board.Sounds.Add(new SoundItem { Id = "missing", GroupId = "other" });
            });
            await service.FlushAsync();
        }

        using var reloaded = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);
        var saved = reloaded.Current.Soundboards[0];
        Assert.Equal(("Funny", "#123456"), (saved.Groups[0].Name, saved.Groups[0].Color));
        Assert.Equal("group", saved.Groups[1].ParentId);
        Assert.Equal("group", saved.Sounds[0].GroupId);
        Assert.Equal("#ABCDEF", saved.Sounds[0].Color);
        Assert.Null(saved.Sounds[1].GroupId);
    }

    [Fact]
    public async Task Sound_trim_and_boost_survive_reload_and_undo_without_changing_the_original()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        var time = new FakeTimeProvider();
        var history = new UndoHistory(time, NullLogger<UndoHistory>.Instance);
        using (var service = new StudioService(paths, time, NullLogger<StudioService>.Instance, history))
        {
            service.Update(StudioAreas.Soundboards, state =>
            {
                state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = "original.wav", Volume = .8 });
                state.Soundboards[0].Sounds.Add(new SoundItem { Id = "other", MediaId = "other.wav" });
            });
            service.Update(StudioAreas.Soundboards, state =>
            {
                var sound = state.Soundboards[0].Sounds[0];
                sound.Trim = new SoundTrim { StartSeconds = 1.25, EndSeconds = 3.75 };
                sound.Volume = 1.75;
            }, HistoryWords.TrimmedSound);
            await service.FlushAsync();
            var saved = service.Current.Soundboards[0].Sounds[0];
            Assert.Equal("original.wav", saved.MediaId);
            Assert.Equal(1.75, saved.Volume);
            Assert.Equal(1.25, saved.Trim!.StartSeconds);
            Assert.Equal(3.75, saved.Trim.EndSeconds);
            Assert.Equal(.8, service.Current.Soundboards[0].Sounds[1].Volume);
            Assert.Null(service.Current.Soundboards[0].Sounds[1].Trim);
            Assert.True((await history.UndoAsync()).Done);
            Assert.Null(service.Current.Soundboards[0].Sounds[0].Trim);
            Assert.Equal(.8, service.Current.Soundboards[0].Sounds[0].Volume);
            Assert.True((await history.RedoAsync()).Done);
            await service.FlushAsync();
        }

        using var reloaded = new StudioService(paths, time, NullLogger<StudioService>.Instance);
        Assert.Equal("original.wav", reloaded.Current.Soundboards[0].Sounds[0].MediaId);
        Assert.Equal(1.75, reloaded.Current.Soundboards[0].Sounds[0].Volume);
        Assert.Equal(3.75, reloaded.Current.Soundboards[0].Sounds[0].Trim!.EndSeconds);
    }

    [Fact]
    public void Sound_volume_has_a_safe_boost_ceiling_and_invalid_trim_is_ignored()
    {
        var state = StudioState.CreateDefault();
        state.Soundboards[0].Sounds.Add(new SoundItem { Volume = 9, Trim = new SoundTrim { StartSeconds = 4, EndSeconds = 2 } });
        state.Soundboards[0].Sounds.Add(new SoundItem { Volume = -1, Trim = new SoundTrim { StartSeconds = -1 } });
        StudioService.Normalize(state);
        Assert.Equal(2, state.Soundboards[0].Sounds[0].Volume);
        Assert.Null(state.Soundboards[0].Sounds[0].Trim);
        Assert.Equal(0, state.Soundboards[0].Sounds[1].Volume);
        Assert.Null(state.Soundboards[0].Sounds[1].Trim);
    }

    [Fact]
    public void Dragging_sounds_moves_between_groups_and_orders_each_group()
    {
        var state = new StudioState
        {
            Soundboards =
            {
                new Soundboard
                {
                    Id = "board",
                    Groups =
                    {
                        new SoundGroup { Id = "one" },
                        new SoundGroup { Id = "two" },
                    },
                    Sounds =
                    {
                        new SoundItem { Id = "a", GroupId = "one" },
                        new SoundItem { Id = "b", GroupId = "two" },
                        new SoundItem { Id = "c", GroupId = "one" },
                    },
                },
            },
        };

        Assert.True(StudioActions.MoveSound(state, "board", "a", "two", "b"));
        Assert.Equal(["a", "b"], state.Soundboards[0].Sounds.Where(s => s.GroupId == "two").Select(s => s.Id).ToArray());
        Assert.True(StudioActions.MoveSound(state, "board", "c", "two"));
        Assert.True(StudioActions.MoveSound(state, "board", "b", "two", "a"));
        Assert.Equal(["b", "a", "c"], state.Soundboards[0].Sounds.Where(s => s.GroupId == "two").Select(s => s.Id).ToArray());
        Assert.False(StudioActions.MoveSound(state, "board", "c", "two"));
        Assert.False(StudioActions.MoveSound(state, "board", "a", "missing"));
        Assert.False(StudioActions.MoveSound(state, "missing", "a", null));
        Assert.True(StudioActions.MoveSound(state, "board", "b", null));
        Assert.Null(state.Soundboards[0].Sounds.Single(s => s.Id == "b").GroupId);
    }

    [Fact]
    public async Task A_burst_of_changes_is_saved_once_half_a_second_after_the_last_one()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        var time = new FakeTimeProvider();
        using var service = new StudioService(paths, time, NullLogger<StudioService>.Instance);

        service.Update(StudioAreas.Chat, s => s.Chat.MaxMessages = 10);
        time.Advance(TimeSpan.FromMilliseconds(400));
        service.Update(StudioAreas.Chat, s => s.Chat.MaxMessages = 20);
        time.Advance(TimeSpan.FromMilliseconds(400));
        Assert.False(File.Exists(paths.StudioFile));

        time.Advance(TimeSpan.FromMilliseconds(101));
        await WaitUntilAsync(() => File.Exists(paths.StudioFile));
        Assert.Contains("\"maxMessages\": 20", File.ReadAllText(paths.StudioFile));
    }

    [Fact]
    public void Changed_says_which_area_changed_once_the_new_state_is_published()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        using var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);
        var seen = new List<(object? Sender, string Area, int MaxMessages)>();
        service.Changed += (sender, e) => seen.Add((sender, e.Area, service.Current.Chat.MaxMessages));

        var next = service.Update(StudioAreas.Chat, s => s.Chat.MaxMessages = 12);

        var only = Assert.Single(seen);
        Assert.Same(service, only.Sender);
        Assert.Equal((StudioAreas.Chat, 12), (only.Area, only.MaxMessages));
        Assert.Same(next, service.Current);
    }

    [Fact]
    public void Changes_after_the_studio_is_closed_are_refused()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);
        service.Dispose();

        Assert.Throws<ObjectDisposedException>(() => service.Update(StudioAreas.Chat, s => s.Chat.MaxMessages = 3));
    }

    [Fact]
    public void A_damaged_studio_file_is_restored_from_its_backup_and_says_so()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        JsonFile.Save(paths.StudioFile, new StudioState { MasterVolume = 0.25 });
        File.Copy(paths.StudioFile, paths.StudioFile + ".bak");
        File.WriteAllText(paths.StudioFile, "{ not json");

        using var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);

        Assert.Equal(0.25, service.Current.MasterVolume);
        Assert.Equal("Your studio file was damaged, so Stream Studio restored the last good copy.", service.LoadWarning);
        Assert.Contains(Directory.EnumerateFiles(paths.RoamingRoot), p => Path.GetFileName(p).StartsWith("studio.json.corrupt-", StringComparison.Ordinal));
    }

    [Fact]
    public void A_damaged_studio_file_without_a_backup_starts_fresh_and_keeps_the_damaged_copy()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        File.WriteAllText(paths.StudioFile, "{ not json");

        using var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);

        Assert.Single(service.Current.Soundboards);
        Assert.Matches(@"^Your studio file was damaged, so Stream Studio started with default settings\. The damaged file was kept as studio\.json\.corrupt-\d{8}-\d{6}\.$", service.LoadWarning);
    }

    [Fact]
    public async Task Undo_tells_listeners_the_area_the_change_was_made_in_and_saves_it()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        using var history = new UndoHistory(new FakeTimeProvider(), NullLogger<UndoHistory>.Instance, null);
        using var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance, history);
        service.Update(StudioAreas.Goals, s => s.Goals.Add(new Goal { Id = "goal", Title = "Sample goal" }), "Added a goal");
        await service.FlushAsync();
        Assert.Contains("Sample goal", File.ReadAllText(paths.StudioFile));
        var areas = new List<string>();
        service.Changed += (_, e) => areas.Add(e.Area);

        Assert.True((await history.UndoAsync(TestContext.Current.CancellationToken)).Done);

        Assert.Equal([StudioAreas.Goals], areas);
        Assert.Empty(service.Current.Goals);
        await service.FlushAsync();
        Assert.DoesNotContain("Sample goal", File.ReadAllText(paths.StudioFile));
    }

    [Fact]
    public async Task Group_reordering_and_nesting_can_be_undone_and_redone()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        using var history = new UndoHistory(new FakeTimeProvider(), NullLogger<UndoHistory>.Instance);
        using var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance, history);
        service.Update(StudioAreas.Soundboards, state =>
        {
            var board = state.Soundboards[0];
            board.Groups.Add(new SoundGroup { Id = "g", Name = "Greetings" });
            board.Groups.Add(new SoundGroup { Id = "o", Name = "Other" });
        }, "Added groups");
        service.Update(StudioAreas.Soundboards, state => SoundboardGroups.Move(state.Soundboards[0], "o", null, "g"), "Moved a group");

        Assert.Equal(["o", "g"], service.Current.Soundboards[0].Groups.Select(g => g.Id));
        Assert.True((await history.UndoAsync(TestContext.Current.CancellationToken)).Done);
        Assert.Equal(["g", "o"], service.Current.Soundboards[0].Groups.Select(g => g.Id));
        Assert.True((await history.RedoAsync(TestContext.Current.CancellationToken)).Done);
        Assert.Equal(["o", "g"], service.Current.Soundboards[0].Groups.Select(g => g.Id));

        service.Update(StudioAreas.Soundboards, state => SoundboardGroups.Move(state.Soundboards[0], "o", "g"), "Nested a group");
        Assert.Equal("g", service.Current.Soundboards[0].Groups.Single(g => g.Id == "o").ParentId);
        Assert.True((await history.UndoAsync(TestContext.Current.CancellationToken)).Done);
        Assert.Null(service.Current.Soundboards[0].Groups.Single(g => g.Id == "o").ParentId);
    }

    [Fact]
    public void Through_the_shared_store_view_a_change_without_an_area_tells_everyone_anything_may_have_changed()
    {
        var paths = AppPaths.ForRoot(_root); paths.EnsureCreated();
        using var service = new StudioService(paths, new FakeTimeProvider(), NullLogger<StudioService>.Instance);
        IStateStore<StudioState> store = service;
        var areas = new List<string>();
        var plain = new List<EventArgs>();
        service.Changed += (_, e) => areas.Add(e.Area);
        store.Changed += (_, e) => plain.Add(e);

        var next = store.Update(s => s.MasterVolume = 0.5);

        Assert.Equal([StudioAreas.All], areas);
        Assert.Equal(StudioAreas.All, Assert.IsType<StudioChangedEventArgs>(Assert.Single(plain)).Area);
        Assert.Same(next, service.Current);
        Assert.Equal(0.5, store.Current.MasterVolume);
    }

    /// <summary>A private field of the service or of the class it is built on.</summary>
    private static FieldInfo PrivateField(string name)
    {
        for (var type = typeof(StudioService); type is not null; type = type.BaseType)
        {
            if (type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) is { } field) return field;
        }

        throw new InvalidOperationException($"StudioService has no field called {name}.");
    }

    private static async Task WaitUntilAsync(Func<bool> done)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (!done() && DateTime.UtcNow < until) await Task.Delay(20);
    }
}

public sealed class StudioActionsTests
{
    [Fact]
    public void StickerGroupsAndScreensWork()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var state = new StudioState
        {
            Stickers = [new Sticker { Id = "a" }, new Sticker { Id = "b", Visible = true }],
            StickerGroups = [new StickerGroup { Id = "g", StickerIds = ["a"], Exclusive = true }],
            Screens = [new Screen { Id = "s" }]
        };
        StudioActions.ShowStickerGroup(state, "g", now);
        Assert.True(state.Stickers[0].Visible);
        Assert.False(state.Stickers[1].Visible);
        Assert.Equal(now, state.Stickers[0].ShownAt);
        StudioActions.ToggleStickerGroup(state, "g", now);
        Assert.False(state.Stickers[0].Visible);
        StudioActions.ToggleScreen(state, "s");
        Assert.Equal("s", state.ActiveScreenId);
        StudioActions.ToggleScreen(state, "s");
        Assert.Null(state.ActiveScreenId);
    }

    [Theory]
    [InlineData(0, true, "00:00")]
    [InlineData(999, true, "00:01")]
    [InlineData(1000, false, "00:01")]
    [InlineData(1001, false, "00:01")]
    [InlineData(3599999, true, "1:00:00")]
    [InlineData(3600000, false, "1:00:00")]
    [InlineData(90061000, false, "25:01:01")]
    public void FormatsTimerEdges(long ms, bool roundUp, string expected) => Assert.Equal(expected, TimerMath.Format(ms, roundUp));

    [Fact]
    public void TimerMathAndActionsFollowContracts()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var timer = new StreamTimer { Id = "t", Kind = TimerKind.Countdown, DurationMs = 10_000 };
        var state = new StudioState { Timers = [timer] };
        StudioActions.StartTimer(state, "t", now);
        Assert.Equal(TimerRunState.Running, timer.State);
        Assert.Equal(5_000, TimerMath.RemainingMs(timer, now.AddSeconds(5)));
        StudioActions.PauseTimer(state, "t", now.AddSeconds(6));
        Assert.Equal(6_000, timer.ElapsedMsBeforeRun);
        StudioActions.AddTimerTime(state, "t", -10_000, now.AddSeconds(6));
        Assert.Equal(0, TimerMath.RemainingMs(timer, now.AddSeconds(6)));
        StudioActions.AddTimerTime(state, "t", 60_000, now.AddSeconds(6));
        Assert.Equal(60_000, TimerMath.RemainingMs(timer, now.AddSeconds(6)));
    }

    [Fact]
    public void GoalActionsClampAndResetCelebration()
    {
        var state = new StudioState { Goals = [new Goal { Id = "g", Target = 10, Current = 11, Celebrated = true }] };
        StudioActions.SetGoal(state, "g", 5);
        Assert.False(state.Goals[0].Celebrated);
        StudioActions.AddToGoal(state, "g", -99);
        Assert.Equal(0, state.Goals[0].Current);
    }
}
