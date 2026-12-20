using StreamStudio.CloudLibrary;
using StreamStudio.Core.CloudLibrary;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Tests.CloudLibrary;

/// <summary>Sending and bringing back never start while a stream or a recording is running, and stop when one starts, so a live
/// broadcast never competes with the library for the disk or the connection.</summary>
public sealed class CloudSyncLiveGuardTests : IDisposable
{
    private const string StoppedByStream =
        "Stopped because a stream started. Everything done so far is kept. Start it again once the stream has ended.";

    private const string StoppedByRecording =
        "Stopped because a recording started. Everything done so far is kept. Start it again once the recording has stopped.";

    private readonly CloudSyncRig _rig = new();

    public void Dispose() => _rig.Dispose();

    private static string NotStarted(StudioBusy busy) => busy == StudioBusy.Streaming
        ? "Nothing was changed because a stream was live. Try again once it has ended."
        : "Nothing was changed because a recording was running. Try again once it has stopped.";

    private static string StoppedBy(StudioBusy busy) => busy == StudioBusy.Streaming ? StoppedByStream : StoppedByRecording;

    private Task<bool> RunAsync(string entry, params CloudAsset[] assets) => entry switch
    {
        "send" => _rig.Service.SendAsync(CancellationToken.None),
        "resync" => _rig.Service.ResyncVideosAsync(CancellationToken.None),
        "bring back" => _rig.Service.BringBackAsync(CancellationToken.None),
        "clear and resync" => _rig.Service.ClearAndResyncVideosAsync(assets, includeOnlyInLibrary: true, CancellationToken.None),
        _ => throw new ArgumentOutOfRangeException(nameof(entry), entry, "There is no such way to start a run."),
    };

    [Theory]
    [InlineData("send", StudioBusy.Streaming)]
    [InlineData("send", StudioBusy.Recording)]
    [InlineData("resync", StudioBusy.Streaming)]
    [InlineData("resync", StudioBusy.Recording)]
    [InlineData("bring back", StudioBusy.Streaming)]
    [InlineData("bring back", StudioBusy.Recording)]
    [InlineData("clear and resync", StudioBusy.Streaming)]
    [InlineData("clear and resync", StudioBusy.Recording)]
    public async Task Nothing_starts_while_a_stream_or_a_recording_is_running(string entry, StudioBusy busy)
    {
        _rig.Write(_rig.Paths.StreamRecordingsDir, "r.mp4", CloudSampleFiles.Mp4());
        _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3());
        var video = _rig.Api.Seed(CloudAssetRole.Recording, "old.mp4");
        _rig.Api.Seed(CloudAssetRole.Sound, "old.mp3");
        _rig.Activity.Set(busy);
        var changes = 0;
        _rig.Service.Changed += (_, _) => changes++;

        Assert.True(await RunAsync(entry, video));

        Assert.Equal(NotStarted(busy), _rig.Service.Status.Message);
        Assert.False(_rig.Service.Status.Busy);
        Assert.Equal(0, _rig.Api.Starts);
        Assert.Equal(0, _rig.Api.Lists);
        Assert.Empty(_rig.Api.Deleted);
        Assert.Empty(_rig.Api.DownloadRequests);
        Assert.Equal(2, _rig.Api.Assets.Count);
        Assert.Equal(0, _rig.Converter.Sweeps);
        Assert.Empty(_rig.Journal.Entries());
        Assert.True(changes > 0);

        // Once it has ended, the same call goes ahead.
        _rig.Activity.Set(StudioBusy.Nothing);
        Assert.True(await RunAsync(entry, video));
        Assert.True(_rig.Api.Starts + _rig.Api.Lists + _rig.Api.Deleted.Count > 0);
        Assert.NotEqual(NotStarted(busy), _rig.Service.Status.Message);
    }

    [Theory]
    [InlineData(StudioBusy.Streaming)]
    [InlineData(StudioBusy.Recording)]
    public async Task Clearing_the_library_still_works_while_live_because_it_touches_nothing_on_this_PC(StudioBusy busy)
    {
        var assets = new[]
        {
            _rig.Api.Seed(CloudAssetRole.Recording, "a.mp4"),
            _rig.Api.Seed(CloudAssetRole.Clip, "b.mp4"),
            _rig.Api.Seed(CloudAssetRole.Export, "c.mp4"),
        };
        _rig.Activity.Set(busy);

        Assert.True(await _rig.Service.ClearVideosAsync(assets, includeOnlyInLibrary: true, CancellationToken.None));

        Assert.Equal(assets.Select(a => a.AssetId).ToArray(), _rig.Api.Deleted);
        Assert.Equal("Removed 3 videos from your library.", _rig.Service.Status.Message);
        Assert.Equal(0, _rig.Converter.Sweeps);
    }

    [Fact]
    public async Task A_clear_carries_on_when_a_stream_starts_part_way_through()
    {
        var assets = new[]
        {
            _rig.Api.Seed(CloudAssetRole.Recording, "a.mp4"),
            _rig.Api.Seed(CloudAssetRole.Clip, "b.mp4"),
            _rig.Api.Seed(CloudAssetRole.Export, "c.mp4"),
        };
        _rig.Api.OnDelete = _ =>
        {
            _rig.Activity.Set(StudioBusy.Streaming);
            return Task.CompletedTask;
        };

        Assert.True(await _rig.Service.ClearVideosAsync(assets, includeOnlyInLibrary: true, CancellationToken.None));

        Assert.Equal(3, _rig.Api.Deleted.Count);
        Assert.Equal("Removed 3 videos from your library.", _rig.Service.Status.Message);
    }

    [Fact]
    public void The_reason_sending_is_held_follows_what_is_running()
    {
        Assert.Null(_rig.Service.WaitingFor);

        _rig.Activity.Set(StudioBusy.Streaming);
        Assert.Equal("A stream is live, so sending and bringing files back are switched off until it ends.", _rig.Service.WaitingFor);

        _rig.Activity.Set(StudioBusy.Recording);
        Assert.Equal("A recording is running, so sending and bringing files back are switched off until it stops.", _rig.Service.WaitingFor);

        _rig.Activity.Set(StudioBusy.Nothing);
        Assert.Null(_rig.Service.WaitingFor);
    }

    [Theory]
    [InlineData(StudioBusy.Streaming)]
    [InlineData(StudioBusy.Recording)]
    public async Task A_run_stops_when_a_stream_or_a_recording_starts_and_the_next_run_carries_on(StudioBusy busy)
    {
        var first = _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3(1));
        var second = _rig.Write(_rig.Paths.MediaDir, "b.mp3", CloudSampleFiles.Mp3(2));
        _rig.Transport.OnStage = () =>
        {
            _rig.Activity.Set(busy);
            return Task.CompletedTask;
        };

        Assert.True(await _rig.Service.SendAsync(CancellationToken.None));

        Assert.Equal(StoppedBy(busy), _rig.Service.Status.Message);
        Assert.False(_rig.Service.Status.Busy);
        Assert.Equal(CloudSyncState.Sending, _rig.Journal.Find(first)!.State);
        Assert.Null(_rig.Journal.Find(second));
        Assert.Equal(1, _rig.Api.Starts);
        Assert.Empty(_rig.Transport.Commits);

        // While it is still running, nothing starts.
        _rig.Transport.OnStage = null;
        Assert.True(await _rig.Service.SendAsync(CancellationToken.None));
        Assert.Equal(NotStarted(busy), _rig.Service.Status.Message);
        Assert.Equal(1, _rig.Api.Starts);

        // Once it has ended, the unfinished file carries on where it stopped and the rest follows.
        _rig.Activity.Set(StudioBusy.Nothing);
        Assert.True(await _rig.Service.SendAsync(CancellationToken.None));

        Assert.Equal(2, _rig.Service.Status.Sent);
        Assert.Null(_rig.Service.Status.Message);
        Assert.Equal(2, _rig.Api.Assets.Count);
        Assert.All(_rig.Api.Assets, asset => Assert.Equal(CloudAssetState.Committed, asset.State));
        Assert.All(new[] { first, second }, path => Assert.Equal(CloudSyncState.Sent, _rig.Journal.Find(path)!.State));
    }

    [Theory]
    [InlineData(StudioBusy.Streaming)]
    [InlineData(StudioBusy.Recording)]
    public async Task One_that_starts_just_after_the_check_stops_the_run_before_anything_is_done(StudioBusy busy)
    {
        _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3());

        // The first look (the check) finds nothing running. The next one, once it is listening, finds it has started.
        _rig.Activity.ScriptReads(StudioBusy.Nothing, busy);

        Assert.True(await _rig.Service.SendAsync(CancellationToken.None));

        Assert.Equal(StoppedBy(busy), _rig.Service.Status.Message);
        Assert.False(_rig.Service.Status.Busy);
        Assert.Equal(0, _rig.Api.Starts);
        Assert.Empty(_rig.Journal.Entries());
    }

    [Fact]
    public async Task A_stream_starting_part_way_through_a_clear_and_resync_stops_it_and_what_was_removed_stays_removed()
    {
        var first = _rig.Write(_rig.Paths.StreamRecordingsDir, "r1.mp4", CloudSampleFiles.Mp4(1));
        var second = _rig.Write(_rig.Paths.StreamRecordingsDir, "r2.mp4", CloudSampleFiles.Mp4(2));
        await _rig.Service.SendAsync(CancellationToken.None);
        var firstId = _rig.Journal.Find(first)!.AssetId!;
        var secondId = _rig.Journal.Find(second)!.AssetId!;
        _rig.Api.OnDelete = id =>
        {
            if (id == secondId) _rig.Activity.Set(StudioBusy.Streaming);
            return Task.CompletedTask;
        };

        Assert.True(await _rig.Service.ClearAndResyncVideosAsync(_rig.Api.Assets, includeOnlyInLibrary: false, CancellationToken.None));

        Assert.Equal(StoppedByStream, _rig.Service.Status.Message);
        Assert.Equal(new[] { firstId }, _rig.Api.Deleted);
        Assert.Null(_rig.Journal.Find(first));
        Assert.Equal(CloudSyncState.Sent, _rig.Journal.Find(second)!.State);
        var onThisPc = _rig.Service.AssetsOnThisPc();
        Assert.DoesNotContain(firstId, onThisPc);
        Assert.Contains(secondId, onThisPc);
        Assert.True(File.Exists(first));
        Assert.True(File.Exists(second));
    }

    [Fact]
    public async Task Cancelling_from_the_caller_ends_the_run_with_a_stop_message_and_is_passed_on()
    {
        _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3());
        using var cancel = new CancellationTokenSource();
        _rig.Transport.OnStage = () =>
        {
            cancel.Cancel();
            return Task.CompletedTask;
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _rig.Service.SendAsync(cancel.Token));

        Assert.Equal("Stopped.", _rig.Service.Status.Message);
        Assert.False(_rig.Service.Status.Busy);

        // The run was let go of, so another can start.
        _rig.Transport.OnStage = null;
        Assert.True(await _rig.Service.SendAsync(CancellationToken.None));
        Assert.Equal(1, _rig.Service.Status.Sent);
    }

    [Fact]
    public async Task Stop_ends_a_run_quietly_from_any_screen()
    {
        _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3(1));
        var second = _rig.Write(_rig.Paths.MediaDir, "b.mp3", CloudSampleFiles.Mp3(2));
        _rig.Transport.OnStage = () =>
        {
            _rig.Service.Stop();
            return Task.CompletedTask;
        };

        Assert.True(await _rig.Service.SendAsync(CancellationToken.None));

        Assert.Equal("Stopped.", _rig.Service.Status.Message);
        Assert.False(_rig.Service.Status.Busy);
        Assert.Null(_rig.Journal.Find(second));
        Assert.Equal(1, _rig.Api.Starts);
    }

    [Fact]
    public void Stopping_when_nothing_is_running_does_nothing()
    {
        var before = _rig.Service.Status;

        _rig.Service.Stop();

        Assert.Same(before, _rig.Service.Status);
    }

    [Fact]
    public async Task An_unexpected_failure_never_leaves_the_status_busy_and_the_next_run_works()
    {
        _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3());
        _rig.Api.Refuse = new InvalidOperationException("Something unexpected.");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _rig.Service.SendAsync(CancellationToken.None));

        Assert.False(_rig.Service.Status.Busy);
        Assert.Equal("That didn't finish. Try again in a moment.", _rig.Service.Status.Message);

        _rig.Api.Refuse = null;
        Assert.True(await _rig.Service.SendAsync(CancellationToken.None));
        Assert.Equal(1, _rig.Service.Status.Sent);
    }

    [Fact]
    public async Task While_one_run_is_going_another_is_turned_away_whichever_way_it_starts()
    {
        _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3());
        var turnedAway = new List<bool>();
        _rig.Transport.OnStage = async () =>
        {
            turnedAway.Add(await _rig.Service.SendAsync(CancellationToken.None));
            turnedAway.Add(await _rig.Service.ResyncVideosAsync(CancellationToken.None));
            turnedAway.Add(await _rig.Service.BringBackAsync(CancellationToken.None));
            turnedAway.Add(await _rig.Service.ClearVideosAsync([], includeOnlyInLibrary: false, CancellationToken.None));
            turnedAway.Add(await _rig.Service.ClearAndResyncVideosAsync([], includeOnlyInLibrary: false, CancellationToken.None));
        };

        Assert.True(await _rig.Service.SendAsync(CancellationToken.None));

        Assert.Equal(5, turnedAway.Count);
        Assert.All(turnedAway, ran => Assert.False(ran));
        Assert.Equal(1, _rig.Service.Status.Sent);
        Assert.Equal(1, _rig.Api.Starts);
    }

    [Fact]
    public async Task A_rename_is_deferred_while_live_or_while_sync_is_active_and_reconciles_the_current_name()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Mp3());
        _rig.Studio.Update(StudioAreas.Soundboards, state =>
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "First" }));
        await _rig.Service.SendAsync(CancellationToken.None);

        _rig.Studio.Update(StudioAreas.Soundboards, state =>
            state.Soundboards[0].Sounds[0].Rename("Current"));
        _rig.Activity.Set(StudioBusy.Streaming);

        var whileLive = await _rig.Service.RenameSoundAsync(id, "Stale live call");

        Assert.Contains("stream", whileLive);
        Assert.Equal("First.mp3", Assert.Single(_rig.Api.Assets).Name);

        _rig.Activity.Set(StudioBusy.Nothing);
        var whileIdle = await _rig.Service.RenameSoundAsync(id, "Stale live call");
        Assert.Null(whileIdle);
        Assert.Equal("Current.mp3", Assert.Single(_rig.Api.Assets).Name);

        _rig.Write(_rig.Paths.MediaDir, "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.mp3", CloudSampleFiles.Mp3(2));
        string? whileSync = null;
        _rig.Transport.OnStage = () =>
        {
            _rig.Studio.Update(StudioAreas.Soundboards, state =>
                state.Soundboards[0].Sounds[0].Rename("Newest"));
            whileSync = _rig.Service.RenameSoundAsync(id, "Stale sync call").GetAwaiter().GetResult();
            return Task.CompletedTask;
        };

        Assert.True(await _rig.Service.SendAsync(CancellationToken.None));
        Assert.NotNull(whileSync);
        Assert.Equal("Current.mp3", _rig.Api.Assets.Single(asset => asset.AssetId == _rig.Journal.Find(path)!.AssetId).Name);
        Assert.Null(await _rig.Service.RenameSoundAsync(id, "Stale sync call"));
        Assert.Equal("Newest.mp3", _rig.Api.Assets.Single(asset => asset.AssetId == _rig.Journal.Find(path)!.AssetId).Name);
    }

    [Fact]
    public async Task Bringing_back_asks_only_for_finished_files_that_are_not_already_on_this_PC()
    {
        // A came from this PC, B was finished elsewhere, and C is still being sent from somewhere else.
        _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3());
        await _rig.Service.SendAsync(CancellationToken.None);
        var b = _rig.Api.Seed(CloudAssetRole.Sound, "b.mp3");
        _rig.Api.Seed(CloudAssetRole.Sound, "c.mp3", CloudAssetState.Pending);

        Assert.True(await _rig.Service.BringBackAsync(CancellationToken.None));

        Assert.Equal(new[] { b.AssetId }, _rig.Api.DownloadRequests);
        Assert.Equal(0, _rig.Service.Status.BroughtBack);
        Assert.Null(_rig.Service.Status.Message);
    }
}
