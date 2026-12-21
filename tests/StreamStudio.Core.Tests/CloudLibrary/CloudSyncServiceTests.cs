using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.CloudLibrary;
using StreamStudio.Core.CloudLibrary;
using StreamStudio.Core.History;
using StreamStudio.Core.Presentation.Tools;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Tests.CloudLibrary;

public sealed class CloudSyncServiceTests : IDisposable
{
    private readonly CloudSyncRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task Bringing_files_back_does_not_attempt_to_download_ReelForge_uploads()
    {
        _rig.Api.Seed(CloudAssetRole.Export, "ReelForge.mp4", readOnly: true);
        _rig.Api.Seed(CloudAssetRole.Sound, "ReelForge.wav", readOnly: true);
        _rig.Api.Seed(CloudAssetRole.Reel, "Managed reel.mp4");

        await _rig.Service.BringBackAsync(CancellationToken.None);

        Assert.Empty(_rig.Api.DownloadRequests);
        Assert.Equal(0, _rig.Service.Status.BroughtBack);
    }

    private string Folder(string place) => place switch
    {
        "recordings" => _rig.Paths.StreamRecordingsDir,
        "clips" => _rig.Paths.StreamClipsDir,
        _ => _rig.Paths.MediaDir,
    };

    [Fact]
    public async Task A_good_file_is_sent_once_and_not_looked_at_again()
    {
        var path = _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3());

        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal(1, _rig.Service.Status.Sent);
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal(1, _rig.Api.Starts);
        Assert.Equal(CloudSyncState.Sent, _rig.Journal.Find(path)!.State);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task Renaming_a_sound_uses_its_name_for_the_cloud_file_without_sending_again()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Mp3());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Airhorn" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Airhorn.mp3", Assert.Single(_rig.Api.Assets).Name);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Bigger airhorn"));
        await _rig.Service.SendAsync(CancellationToken.None);

        var asset = Assert.Single(_rig.Api.Assets);
        Assert.Equal("Bigger airhorn.mp3", asset.Name);
        Assert.Equal("Bigger airhorn.mp3", _rig.Journal.Find(path)!.Name);
        Assert.Single(_rig.Transport.Commits);
        Assert.Equal("Bigger airhorn.mp3", _rig.Studio.Current.Soundboards[0].Sounds[0].OriginalFileName);
    }

    [Fact]
    public async Task An_already_sent_sound_can_be_renamed_immediately_in_the_cloud()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Airhorn" }));
        await _rig.Service.SendAsync(CancellationToken.None);

        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("New name"));
        Assert.Null(await _rig.Service.RenameSoundAsync(id, "New name"));

        Assert.Equal("New name.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Single(_rig.Transport.Commits);
    }

    [Fact]
    public async Task A_display_name_ending_in_a_media_extension_is_kept_in_the_cloud_name()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Mp3());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Scene.png" }));

        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal("Scene.png.mp3", Assert.Single(_rig.Api.Assets).Name);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Scene.jpg"));
        Assert.Null(await _rig.Service.RenameSoundAsync(id, "Scene.jpg"));
        Assert.Equal("Scene.jpg.mp3", Assert.Single(_rig.Api.Assets).Name);
    }

    [Theory]
    [InlineData(StudioBusy.Nothing)]
    [InlineData(StudioBusy.Streaming)]
    [InlineData(StudioBusy.Recording)]
    public async Task Renaming_an_unsent_sound_does_not_start_a_sync_or_change_its_last_result(StudioBusy busy)
    {
        var sent = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        var unsent = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.mp3";
        _rig.Write(_rig.Paths.MediaDir, sent, CloudSampleFiles.Mp3(1));
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sent", MediaId = sent, Name = "Sent" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Write(_rig.Paths.MediaDir, unsent, CloudSampleFiles.Mp3(2));
        var status = _rig.Service.Status;
        var requests = _rig.Api.Requests.Count;
        _rig.Activity.Set(busy);

        Assert.Null(await _rig.Service.RenameSoundAsync(unsent, "Not sent"));

        Assert.Equal(status, _rig.Service.Status);
        Assert.Equal(requests, _rig.Api.Requests.Count);
    }

    [Theory]
    [InlineData(StudioBusy.Streaming)]
    [InlineData(StudioBusy.Recording)]
    public async Task A_live_rename_records_the_known_name_without_reading_other_sounds_on_a_cold_cache(StudioBusy busy)
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        var other = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.wav";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav(1));
        _rig.Write(_rig.Paths.MediaDir, other, CloudSampleFiles.Wav(2));
        _rig.Studio.Update(StudioAreas.Soundboards, state =>
        {
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" });
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "other", MediaId = other, Name = "Other" });
        });
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Restart();
        _rig.Media.Lookups.Clear();
        _rig.Activity.Set(busy);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Latest"));

        Assert.NotNull(await _rig.Service.RenameSoundAsync(id, "Latest"));

        Assert.Equal("Latest", _rig.Journal.Find(path)!.RequestedName);
        Assert.All(_rig.Media.Lookups, lookup => Assert.Equal(id, lookup));
        Assert.Equal(2, _rig.Converter.Converted.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_io_failure_during_a_cloud_rename_defers_without_losing_the_local_name(bool access)
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Latest"));
        _rig.Converter.Fail = access ? new UnauthorizedAccessException() : new IOException();

        Assert.Equal(CloudSyncService.RenameDeferred, await _rig.Service.RenameSoundAsync(id, "Latest"));

        Assert.Equal("Latest", _rig.Studio.Current.Soundboards[0].Sounds[0].Name);
        Assert.Equal("Latest", _rig.Journal.Find(path)!.RequestedName);
        Assert.Equal("Original.mp3", Assert.Single(_rig.Api.Assets).Name);
        _rig.Converter.Fail = null;
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Latest.mp3", Assert.Single(_rig.Api.Assets).Name);
    }

    [Fact]
    public async Task An_old_broker_rejecting_a_deduplicated_rename_is_bounded_and_can_be_retried_after_deployment()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Latest"));
        _rig.Api.KeepDeduplicatedName = true;

        Assert.Equal(CloudSyncService.RenameDeferred, await _rig.Service.RenameSoundAsync(id, "Latest"));
        var attempted = _rig.Journal.Find(path)!;
        Assert.Equal(("Original.mp3", "Latest.mp3", "Latest"), (attempted.Name, attempted.AttemptedName, attempted.RequestedName));
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Restart();
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal(0, _rig.Service.Status.Sent);
        Assert.Equal(2, _rig.Converter.Converted.Count);
        Assert.Equal(2, _rig.Api.Requests.Count);
        Assert.Single(_rig.Transport.Commits);

        _rig.Api.KeepDeduplicatedName = false;
        _rig.Service.Retry(path);
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Latest.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal(1, _rig.Service.Status.Sent);
        Assert.Null(_rig.Journal.Find(path)!.AttemptedName);
        Assert.Single(_rig.Transport.Commits);
    }

    [Fact]
    public async Task An_unconfirmed_name_retries_after_the_bounded_delay_even_without_a_manual_retry()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Latest"));
        _rig.Api.KeepDeduplicatedName = true;

        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal(0, _rig.Service.Status.Sent);
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal(2, _rig.Converter.Converted.Count);
        _rig.Api.KeepDeduplicatedName = false;
        _rig.Clock.Advance(TimeSpan.FromHours(1));
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal("Latest.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal(1, _rig.Service.Status.Sent);
        Assert.Null(_rig.Journal.Find(path)!.NameRetryAfter);
    }

    [Fact]
    public async Task Studio_history_reconciles_undo_and_redo_without_duplicate_cloud_requests()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Mp3());
        using var history = new UndoHistory(_rig.Clock, NullLogger<UndoHistory>.Instance);
        using var studio = new StudioService(_rig.Paths, _rig.Clock, NullLogger<StudioService>.Instance, history);
        using var http = new HttpClient();
        var service = new CloudSyncService(_rig.Paths, new CloudUploadEligibility(_rig.Paths),
            new CloudUploader(_rig.Api, _rig.Transport, _rig.Clock), new CloudDownloader(_rig.Api, http), _rig.Api,
            _rig.Media, _rig.Journal, _rig.Converter, _rig.Activity, NullLogger<CloudSyncService>.Instance, studio, _rig.Clock, history);
        studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await service.SendAsync(CancellationToken.None);
        studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Changed"), "Renamed sound");
        Assert.Null(await service.RenameSoundAsync(id, "Changed"));

        var undone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var redone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.Changed += (_, _) =>
        {
            if (service.Status.Busy) return;
            if (_rig.Api.Assets.Single().Name == "Original.mp3") undone.TrySetResult();
            if (_rig.Api.Assets.Single().Name == "Changed.mp3") redone.TrySetResult();
        };

        Assert.True((await history.UndoAsync()).Done);
        await undone.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("Original", studio.Current.Soundboards[0].Sounds[0].Name);
        Assert.True((await history.RedoAsync()).Done);
        await redone.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("Changed", studio.Current.Soundboards[0].Sounds[0].Name);
        Assert.Equal(new[] { "Original.mp3", "Changed.mp3", "Original.mp3", "Changed.mp3" }, _rig.Api.Requests.Select(r => r.Name));
        Assert.Single(_rig.Transport.Commits);
    }

    [Fact]
    public async Task Shared_media_uses_one_canonical_name_and_alias_renames_do_not_overwrite_it()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Mp3());
        _rig.Studio.Update(StudioAreas.Soundboards, state =>
        {
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "a-first", MediaId = id, Name = "Primary" });
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "z-second", MediaId = id, Name = "Alias" });
        });
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Contains("shares a file", await _rig.Service.RenameSoundAsync(id, "Alias"));
        Assert.Equal("Primary.mp3", Assert.Single(_rig.Api.Assets).Name);

        _rig.Studio.Update(StudioAreas.Soundboards, state =>
        {
            var sounds = state.Soundboards[0].Sounds;
            (sounds[0], sounds[1]) = (sounds[1], sounds[0]);
            sounds.First(s => s.Id == "a-first").Rename("Renamed primary");
        });
        Assert.Contains("shares a file", await _rig.Service.RenameSoundAsync(id, "Stale alias name"));

        Assert.Equal("Renamed primary.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal("Renamed primary.mp3", _rig.Journal.Find(path)!.Name);
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Renamed primary.mp3", Assert.Single(_rig.Api.Assets).Name);
    }

    [Theory]
    [InlineData("mp3")]
    [InlineData("wav")]
    public async Task Identical_audio_with_distinct_media_ids_uses_one_name_and_reconciles_every_entry(string format)
    {
        var aliasId = $"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.{format}";
        var firstId = $"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.{format}";
        var bytes = CloudSampleFiles.Named(format);
        var alias = _rig.Write(_rig.Paths.MediaDir, aliasId, bytes);
        var first = _rig.Write(_rig.Paths.MediaDir, firstId, bytes);
        _rig.Studio.Update(StudioAreas.Soundboards, state =>
        {
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "first", MediaId = firstId, Name = "Primary" });
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "alias", MediaId = aliasId, Name = "Alias" });
        });

        await _rig.Service.SendAsync(CancellationToken.None);

        var asset = Assert.Single(_rig.Api.Assets);
        Assert.Equal("Primary.mp3", asset.Name);
        Assert.Equal(2, _rig.Api.Requests.Count);
        Assert.All(_rig.Api.Requests, request => Assert.Equal("Primary.mp3", request.Name));
        Assert.Equal(asset.AssetId, _rig.Journal.Find(first)!.AssetId);
        Assert.Equal(asset.AssetId, _rig.Journal.Find(alias)!.AssetId);
        Assert.All(_rig.Journal.Entries(), entry => Assert.Equal(("Primary.mp3", "first"), (entry.Name, entry.SoundId)));
        Assert.Single(_rig.Transport.Commits);

        _rig.Studio.Update(StudioAreas.Soundboards, state =>
        {
            var sounds = state.Soundboards[0].Sounds;
            (sounds[0], sounds[1]) = (sounds[1], sounds[0]);
            sounds[0].Rename("Changed alias");
        });
        _rig.Restart();
        Assert.Contains("shares a file", await _rig.Service.RenameSoundAsync(aliasId, "Changed alias"));
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal(2, _rig.Api.Requests.Count);
        Assert.Equal("Primary.mp3", Assert.Single(_rig.Api.Assets).Name);

        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[1].Rename("New primary"));
        Assert.Null(await _rig.Service.RenameSoundAsync(firstId, "New primary"));
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal("New primary.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.All(_rig.Journal.Entries(), entry => Assert.Equal(("New primary.mp3", "first"), (entry.Name, entry.SoundId)));
        Assert.Equal(3, _rig.Api.Requests.Count);
        Assert.Single(_rig.Transport.Commits);
    }

    [Fact]
    public async Task An_unnamed_identical_file_does_not_overwrite_the_referenced_sounds_cloud_name()
    {
        var id = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.mp3";
        var bytes = CloudSampleFiles.Mp3();
        var unnamed = _rig.Write(_rig.Paths.MediaDir, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", bytes);
        var named = _rig.Write(_rig.Paths.MediaDir, id, bytes);
        _rig.Studio.Update(StudioAreas.Soundboards, state =>
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Primary" }));

        await _rig.Service.SendAsync(CancellationToken.None);
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal("Primary.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal(2, _rig.Api.Requests.Count);
        Assert.All(_rig.Api.Requests, request => Assert.Equal("Primary.mp3", request.Name));
        Assert.Equal(_rig.Journal.Find(named)!.AssetId, _rig.Journal.Find(unnamed)!.AssetId);
        Assert.All(_rig.Journal.Entries(), entry => Assert.Equal("Primary.mp3", entry.Name));
    }

    [Fact]
    public async Task Different_sources_with_the_same_converted_cloud_asset_reconcile_to_the_first_sound()
    {
        var firstId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        var secondId = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.wav";
        var first = _rig.Write(_rig.Paths.MediaDir, firstId, CloudSampleFiles.Wav(1));
        var second = _rig.Write(_rig.Paths.MediaDir, secondId, CloudSampleFiles.Wav(2));
        _rig.Converter.OutputBytes = CloudSampleFiles.Mp3();
        _rig.Studio.Update(StudioAreas.Soundboards, state =>
        {
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "first", MediaId = firstId, Name = "Primary" });
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "second", MediaId = secondId, Name = "Second" });
        });

        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal("Primary.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal(new[] { "Primary.mp3", "Second.mp3", "Primary.mp3" }, _rig.Api.Requests.Select(r => r.Name));
        Assert.Equal(_rig.Journal.Find(first)!.AssetId, _rig.Journal.Find(second)!.AssetId);
        Assert.All(_rig.Journal.Entries(), entry => Assert.Equal(("Primary.mp3", "first"), (entry.Name, entry.SoundId)));
        Assert.Single(_rig.Transport.Commits);

        _rig.Restart();
        Assert.Contains("shares a file", await _rig.Service.RenameSoundAsync(secondId, "Second"));
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal(3, _rig.Api.Requests.Count);
        Assert.Equal("Primary.mp3", Assert.Single(_rig.Api.Assets).Name);
    }

    [Fact]
    public async Task A_stale_or_overlapping_rename_reconciles_to_the_current_canonical_name()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state =>
        {
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "a-first", MediaId = id, Name = "First" });
            state.Soundboards[0].Sounds.Add(new SoundItem { Id = "z-second", MediaId = id, Name = "Second" });
        });
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Studio.Update(StudioAreas.Soundboards, state =>
            state.Soundboards[0].Sounds.First(s => s.Id == "a-first").Rename("Middle"));

        Task<string?>? staleCall = null;
        _rig.Converter.OnConvert = () =>
        {
            _rig.Studio.Update(StudioAreas.Soundboards, state =>
                state.Soundboards[0].Sounds.First(s => s.Id == "a-first").Rename("Newest"));
            staleCall = _rig.Service.RenameSoundAsync(id, "Stale alias");
            return Task.CompletedTask;
        };

        var firstResult = await _rig.Service.RenameSoundAsync(id, "Middle");
        _rig.Converter.OnConvert = null;
        Assert.NotNull(staleCall);
        Assert.NotNull(await staleCall);
        Assert.NotNull(firstResult); // canonical name changed while this rename's conversion was in flight

        var canonical = "Newest.mp3";
        Assert.Equal("Middle.mp3", Assert.Single(_rig.Api.Assets).Name);

        Assert.Contains("shares a file", await _rig.Service.RenameSoundAsync(id, "Stale call"));
        Assert.Equal(canonical, Assert.Single(_rig.Api.Assets).Name);
    }

    [Theory]
    [InlineData(CloudProblemKind.Invalid)]
    [InlineData(CloudProblemKind.OverLimit)]
    public async Task A_rejected_named_sound_is_not_converted_or_retried_until_it_changes_or_is_retried_by_hand(CloudProblemKind problem)
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Airhorn" }));
        _rig.Api.Refuse = new CloudLibraryException(problem, "Not accepted.");

        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Changed name"));
        _rig.Api.Refuse = null;
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Null(_rig.Journal.Find(path)!.Name);
        Assert.Equal(CloudSyncState.KeptHere, _rig.Journal.Find(path)!.State);
        Assert.Equal("sound", _rig.Journal.Find(path)!.SoundId);
        Assert.Single(_rig.Converter.Converted);
        Assert.Single(_rig.Api.Requests);
        _rig.Service.Retry(path);
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Changed name.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal(2, _rig.Converter.Converted.Count);

        _rig.Api.Refuse = new CloudLibraryException(problem, "Not accepted.");
        File.AppendAllText(path, "changed");
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal(CloudSyncState.KeptHere, _rig.Journal.Find(path)!.State);
        Assert.Equal(3, _rig.Converter.Converted.Count);
    }

    [Fact]
    public async Task The_first_sound_is_canonical_even_when_its_alias_is_moved_ahead_and_renamed()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Mp3());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "first", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        var list = new StudioItemList<SoundItem>(_rig.Studio, StudioItemKinds.Sounds);
        list.Duplicate("first");
        var alias = _rig.Studio.Current.Soundboards[0].Sounds[1];
        Assert.Equal(id, alias.MediaId);
        _rig.Studio.Update(StudioAreas.Soundboards, state =>
        {
            var sounds = state.Soundboards[0].Sounds;
            (sounds[0], sounds[1]) = (sounds[1], sounds[0]);
            sounds[0].Rename("Alias name");
        });

        Assert.Contains("shares a file", await _rig.Service.RenameSoundAsync(id, "Alias name"));
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Original.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Single(_rig.Api.Requests);
        Assert.Equal("first", _rig.Journal.Find(path)!.SoundId);

        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[1].Rename("Canonical name"));
        Assert.Null(await _rig.Service.RenameSoundAsync(id, "Canonical name"));
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Canonical name.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal(2, _rig.Api.Requests.Count);
        Assert.Single(_rig.Transport.Commits);
    }

    [Fact]
    public async Task An_alias_rename_remembers_the_canonical_sound_for_an_existing_cloud_entry()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Mp3());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "first", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        var entry = _rig.Journal.Find(path)!;
        _rig.Journal.Set(entry with { SoundId = null });
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "alias", MediaId = id, Name = "Alias" }));

        Assert.Contains("shares a file", await _rig.Service.RenameSoundAsync(id, "Alias"));
        Assert.Equal("first", _rig.Journal.Find(path)!.SoundId);
        _rig.Studio.Update(StudioAreas.Soundboards, state =>
        {
            var sounds = state.Soundboards[0].Sounds;
            (sounds[0], sounds[1]) = (sounds[1], sounds[0]);
        });
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Original.mp3", Assert.Single(_rig.Api.Assets).Name);
    }

    [Fact]
    public async Task A_deferred_rename_uses_the_latest_canonical_name_on_the_next_send_even_after_restart()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Mp3());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Pending"));
        _rig.Api.Refuse = new CloudLibraryException(CloudProblemKind.Busy, "Try again.");

        Assert.NotNull(await _rig.Service.RenameSoundAsync(id, "Pending"));
        Assert.Equal("Original.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal("Pending", _rig.Journal.Find(path)!.RequestedName);
        _rig.Restart();
        _rig.Api.Refuse = null;
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal("Pending.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal("Pending.mp3", _rig.Journal.Find(path)!.Name);
        Assert.Single(_rig.Transport.Commits);
        Assert.Equal(3, _rig.Api.Requests.Count);
    }

    [Fact]
    public async Task An_explicit_rename_is_not_undone_by_a_send_until_the_studio_name_changes()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Mp3());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);

        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Explicit"));
        Assert.Null(await _rig.Service.RenameSoundAsync(id, "Explicit"));
        _rig.Restart();
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Explicit.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal(2, _rig.Api.Requests.Count);

        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Studio edit"));
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Studio edit.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal(3, _rig.Api.Requests.Count);
    }

    [Fact]
    public async Task Renames_share_the_send_gate_and_never_let_a_send_sweep_their_converted_file()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _rig.Api.OnStart = async request =>
        {
            if (request.Name == "New.mp3")
            {
                reached.SetResult();
                await release.Task;
            }
        };

        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("New"));
        var rename = _rig.Service.RenameSoundAsync(id, "New");
        try
        {
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(File.Exists(_rig.Converter.LastOutput));
            Assert.False(await _rig.Service.SendAsync(CancellationToken.None));
            Assert.True(File.Exists(_rig.Converter.LastOutput));
            Assert.Equal(1, _rig.Converter.Sweeps);
        }
        finally
        {
            release.TrySetResult();
        }
        Assert.Null(await rename);
        Assert.Equal("New.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Single(_rig.Transport.Commits);
        Assert.False(File.Exists(_rig.Converter.LastOutput));
    }

    [Fact]
    public async Task Overlapping_renames_defer_to_the_next_send_and_the_latest_name_wins()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _rig.Converter.OnConvert = async () =>
        {
            if (_rig.Converter.Converted.Count == 2)
            {
                reached.SetResult();
                await release.Task;
            }
        };

        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Older"));
        var older = _rig.Service.RenameSoundAsync(id, "Older");
        Task<string?> newer;
        try
        {
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Latest"));
            newer = _rig.Service.RenameSoundAsync(id, "Latest");
            Assert.NotNull(await newer);
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.NotNull(await older);
        Assert.NotNull(await newer);
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Latest.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal("Latest.mp3", _rig.Journal.Find(path)!.Name);
        Assert.Equal(new[] { "Original.mp3", "Older.mp3", "Latest.mp3" }, _rig.Api.Requests.Select(r => r.Name));
        Assert.Single(_rig.Transport.Commits);
    }

    [Fact]
    public async Task A_rename_defers_while_a_send_is_in_progress_and_the_next_send_uses_the_current_name()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Mp3());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _rig.Transport.OnStage = async () =>
        {
            reached.SetResult();
            await release.Task;
        };
        var send = _rig.Service.SendAsync(CancellationToken.None);
        Task<string?> rename;
        try
        {
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Latest"));
            rename = _rig.Service.RenameSoundAsync(id, "Latest");
            Assert.NotNull(await rename);
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.True(await send);
        Assert.NotNull(await rename);
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal("Latest.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal("Latest.mp3", _rig.Journal.Find(path)!.Name);
        Assert.Single(_rig.Transport.Commits);
    }

    [Theory]
    [InlineData(StudioBusy.Streaming)]
    [InlineData(StudioBusy.Recording)]
    public async Task Renames_pause_while_live_and_a_later_send_recovers_the_name(StudioBusy busy)
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Latest"));
        _rig.Activity.Set(busy);

        Assert.NotNull(await _rig.Service.RenameSoundAsync(id, "Latest"));
        Assert.Equal("Original.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal("Latest", _rig.Journal.Find(path)!.RequestedName);
        Assert.Single(_rig.Converter.Converted);
        _rig.Activity.Set(StudioBusy.Nothing);
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal("Latest.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal(2, _rig.Converter.Converted.Count);
    }

    [Theory]
    [InlineData(StudioBusy.Streaming)]
    [InlineData(StudioBusy.Recording)]
    public async Task A_rename_stops_if_activity_starts_during_conversion_and_the_next_send_recovers_it(StudioBusy busy)
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Latest"));
        _rig.Converter.OnConvert = () =>
        {
            _rig.Activity.Set(busy);
            return Task.CompletedTask;
        };

        Assert.NotNull(await _rig.Service.RenameSoundAsync(id, "Latest"));
        Assert.Equal("Original.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Single(_rig.Api.Requests);
        Assert.Empty(Directory.GetFiles(_rig.Paths.CloudConvertDir));
        _rig.Converter.OnConvert = null;
        _rig.Activity.Set(StudioBusy.Nothing);
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal("Latest.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Single(_rig.Transport.Commits);
    }

    [Fact]
    public async Task Missing_conversion_tools_defer_the_name_without_losing_the_sent_file()
    {
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.wav";
        var path = _rig.Write(_rig.Paths.MediaDir, id, CloudSampleFiles.Wav());
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = id, Name = "Original" }));
        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Sounds[0].Rename("Latest"));
        _rig.Converter.IsAvailable = false;

        Assert.NotNull(await _rig.Service.RenameSoundAsync(id, "Latest"));
        Assert.Equal(CloudSyncState.Sent, _rig.Journal.Find(path)!.State);
        Assert.Single(_rig.Converter.Converted);
        _rig.Converter.IsAvailable = true;
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal("Latest.mp3", Assert.Single(_rig.Api.Assets).Name);
        Assert.Equal(2, _rig.Converter.Converted.Count);
    }

    [Theory]
    [InlineData("recordings", "stream.mp4", "mp4", CloudAssetKind.Video, CloudAssetRole.Recording, "video/mp4")]
    [InlineData("clips", "moment.mp4", "mp4", CloudAssetKind.Video, CloudAssetRole.Clip, "video/mp4")]
    [InlineData("media", "song.mp3", "mp3", CloudAssetKind.Audio, CloudAssetRole.Sound, "audio/mpeg")]
    [InlineData("media", "pic.png", "png", CloudAssetKind.Image, CloudAssetRole.Artwork, "image/png")]
    [InlineData("media", "photo.jpg", "jpeg", CloudAssetKind.Image, CloudAssetRole.Artwork, "image/jpeg")]
    [InlineData("media", "photo.jpeg", "jpeg", CloudAssetKind.Image, CloudAssetRole.Artwork, "image/jpeg")]
    [InlineData("media", "fun.gif", "gif", CloudAssetKind.Image, CloudAssetRole.Artwork, "image/gif")]
    public async Task A_file_in_a_format_the_library_keeps_is_sent_as_it_is(
        string place, string name, string sample, CloudAssetKind kind, CloudAssetRole role, string mime)
    {
        var bytes = CloudSampleFiles.Named(sample);
        var path = _rig.Write(Folder(place), name, bytes);

        await _rig.Service.SendAsync(CancellationToken.None);

        var request = Assert.Single(_rig.Api.Requests);
        Assert.Equal((name, kind, role, mime), (request.Name, request.Kind, request.Role, request.MimeType));
        Assert.Equal((long)bytes.Length, request.Bytes);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), request.Sha256);
        Assert.Null(CloudLibraryRules.Check(request));
        var stored = Assert.Single(_rig.Transport.Commits);
        Assert.Equal(bytes, stored.Content);
        Assert.Equal(mime, stored.MimeType);
        Assert.Empty(_rig.Converter.Converted);
        Assert.Equal(CloudSyncState.Sent, _rig.Journal.Find(path)!.State);
    }

    [Fact]
    public async Task A_file_the_library_refuses_stays_on_this_PC_and_is_not_retried_until_it_changes()
    {
        var path = _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3());
        _rig.Api.Refuse = new CloudLibraryException(CloudProblemKind.OverLimit, "The library is full.");

        await _rig.Service.SendAsync(CancellationToken.None);
        _rig.Api.Refuse = null;
        await _rig.Service.SendAsync(CancellationToken.None);

        var entry = _rig.Journal.Find(path)!;
        Assert.Equal(CloudSyncState.KeptHere, entry.State);
        Assert.Equal("The library is full.", entry.Reason);
        Assert.Equal(1, _rig.Api.Starts);
        Assert.True(File.Exists(path));

        File.AppendAllText(path, "more");
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal(CloudSyncState.Sent, _rig.Journal.Find(path)!.State);
    }

    [Fact]
    public async Task A_retry_looks_at_a_kept_file_again()
    {
        var path = _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3());
        _rig.Api.Refuse = new CloudLibraryException(CloudProblemKind.Invalid, "Not accepted.");
        await _rig.Service.SendAsync(CancellationToken.None);

        _rig.Api.Refuse = null;
        _rig.Service.Retry(path);
        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal(CloudSyncState.Sent, _rig.Journal.Find(path)!.State);
    }

    [Fact]
    public async Task A_file_of_an_unsupported_kind_is_kept_here_without_asking_the_library()
    {
        var path = _rig.Write(_rig.Paths.MediaDir, "a.png", "not really a picture"u8.ToArray());

        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal(CloudSyncState.KeptHere, _rig.Journal.Find(path)!.State);
        Assert.Equal(0, _rig.Api.Starts);
    }

    [Fact]
    public async Task A_recording_still_being_written_is_left_alone_and_not_remembered()
    {
        var path = _rig.Write(_rig.Paths.StreamRecordingsDir, "live.mp4", CloudSampleFiles.Mp4());
        using var open = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Null(_rig.Journal.Find(path));
        Assert.Equal(0, _rig.Api.Starts);
    }

    [Fact]
    public async Task Signing_in_problems_stop_the_run_with_a_plain_message_and_keep_nothing()
    {
        var first = _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3(1));
        _rig.Write(_rig.Paths.MediaDir, "b.mp3", CloudSampleFiles.Mp3(2));
        _rig.Api.Refuse = new CloudLibraryException(CloudProblemKind.SignInRequired, "Sign in to continue.");

        await _rig.Service.SendAsync(CancellationToken.None);

        Assert.Equal("Sign in to continue.", _rig.Service.Status.Message);
        Assert.Equal(1, _rig.Api.Starts);
        Assert.Null(_rig.Journal.Find(first));
    }

    [Fact]
    public async Task The_journal_survives_a_restart()
    {
        var path = _rig.Write(_rig.Paths.MediaDir, "a.mp3", CloudSampleFiles.Mp3());
        await _rig.Service.SendAsync(CancellationToken.None);

        _rig.Restart();

        Assert.Equal(CloudSyncState.Sent, _rig.Journal.Find(path)!.State);
        await _rig.Service.SendAsync(CancellationToken.None);
        Assert.Equal(1, _rig.Api.Starts);
    }

    [Theory]
    [InlineData("Stream 2026.mp4", "Stream 2026")]
    [InlineData("..\\..\\evil.mp4", "evil")]
    [InlineData("a:b*c?.mp4", "bc")]
    [InlineData("...", "Recording")]
    public void Restored_names_are_made_safe(string name, string expected) => Assert.Equal(expected, CloudSyncService.SafeStem(name));

    [Fact]
    public void Only_recordings_and_clips_are_listed_when_the_scope_is_videos()
    {
        var recording = _rig.Write(_rig.Paths.StreamRecordingsDir, "r.mp4", CloudSampleFiles.Mp4(1));
        var clip = _rig.Write(_rig.Paths.StreamClipsDir, "c.mp4", CloudSampleFiles.Mp4(2));
        var sound = _rig.Write(_rig.Paths.MediaDir, "s.mp3", CloudSampleFiles.Mp3());
        var picture = _rig.Write(_rig.Paths.MediaDir, "p.png", CloudSampleFiles.Png());

        Assert.Equal(
            new[] { (recording, CloudAssetRole.Recording), (clip, CloudAssetRole.Clip) },
            _rig.Service.Sources(CloudSendScope.Videos).ToArray());
        Assert.Equal(
            new[] { (recording, CloudAssetRole.Recording), (clip, CloudAssetRole.Clip), (sound, CloudAssetRole.Sound), (picture, CloudAssetRole.Artwork) },
            _rig.Service.Sources().ToArray());
    }
}
