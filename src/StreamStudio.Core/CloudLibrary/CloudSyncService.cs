using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using StreamStudio.CloudLibrary;
using StreamStudio.Core.History;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.CloudLibrary;

/// <summary>What the sync is doing, in a form the screen can show. Messages are plain words.</summary>
/// <param name="Preparing">True while a file is being converted into a format the library keeps, before it is sent.</param>
public sealed record CloudSyncStatus(bool Busy, string? Current, long SentBytes, long TotalBytes, int Sent, int KeptHere, int BroughtBack, string? Message, bool Preparing = false)
{
    public static CloudSyncStatus Idle { get; } = new(false, null, 0, 0, 0, 0, 0, null);
}

/// <summary>Which of this PC's files a send looks at.</summary>
public enum CloudSendScope
{
    /// <summary>Recordings, clips, sounds and artwork.</summary>
    Everything,

    /// <summary>Only the recordings and clips.</summary>
    Videos
}

/// <summary>Sends the creator's own files to the library, and brings library files back. It only runs when asked, and it
/// holds off while a stream or a recording is running (it won't start, and a run that is under way stops), so it never reads a
/// file that is still being written or competes with a broadcast for the disk and the connection. A file the library turns down
/// just stays on this PC, so recording, editing and exporting are never held up. Nothing here changes or removes a file on this PC.</summary>
public sealed class CloudSyncService : ICloudLibrarySync
{
    public const string RenameDeferred = "The sound was renamed here. Its cloud name will be tried again the next time you send files.";
    private const string SharedName = "This sound shares a file with another sound, so the cloud library uses the original sound's name.";
    private static readonly TimeSpan NameRetryDelay = TimeSpan.FromHours(1);
    private readonly AppPaths paths;
    private readonly CloudUploadEligibility eligibility;
    private readonly CloudUploader uploader;
    private readonly CloudDownloader downloader;
    private readonly ICloudLibraryApi api;
    private readonly IMediaLibrary media;
    private readonly CloudSyncJournal journal;
    private readonly ICloudFileConverter converter;
    private readonly IStudioActivity activity;
    private readonly ILogger<CloudSyncService> logger;
    private readonly IStudioStateProvider? studio;
    private readonly IUndoHistory? history;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _busy = new(1, 1);
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (string Name, string? SoundName)> _renames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (long Bytes, long Modified, string Hash)> _soundHashes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string MediaId, string Name)> _studioNames = new(StringComparer.Ordinal);
    private CloudSyncStatus _status = CloudSyncStatus.Idle;
    private CancellationTokenSource? _running;
    private Task _historyRenames = Task.CompletedTask;

    public CloudSyncService(AppPaths paths, CloudUploadEligibility eligibility, CloudUploader uploader, CloudDownloader downloader,
        ICloudLibraryApi api, IMediaLibrary media, CloudSyncJournal journal, ICloudFileConverter converter, IStudioActivity activity,
        ILogger<CloudSyncService> logger, IStudioStateProvider? studio = null, TimeProvider? clock = null, IUndoHistory? history = null)
    {
        this.paths = paths;
        this.eligibility = eligibility;
        this.uploader = uploader;
        this.downloader = downloader;
        this.api = api;
        this.media = media;
        this.journal = journal;
        this.converter = converter;
        this.activity = activity;
        this.logger = logger;
        this.studio = studio;
        this.history = history;
        _clock = clock ?? TimeProvider.System;
        RememberStudioNames();
        if (studio is not null && history is not null) studio.Changed += StudioChanged;
    }

    public event EventHandler? Changed;

    public CloudSyncStatus Status
    {
        get { lock (_gate) return _status; }
    }

    /// <summary>What is running that holds sending and bringing back, in plain words, or null when they can go ahead. It is worked out
    /// each time it is asked, so a screen showing it never has an out-of-date reason on it.</summary>
    public string? WaitingFor => WaitReason();

    /// <summary>The library files that are also on this PC: sent from here or brought back here, and still there, unchanged.</summary>
    public IReadOnlySet<string> AssetsOnThisPc() => journal.AssetsOnThisPc();

    /// <summary>The files this PC would send, in the order they would go.</summary>
    public IEnumerable<(string Path, CloudAssetRole Role)> Sources(CloudSendScope scope = CloudSendScope.Everything)
    {
        foreach (var file in Files(paths.StreamRecordingsDir, ".mp4")) yield return (file, CloudAssetRole.Recording);
        foreach (var file in Files(paths.StreamClipsDir, ".mp4")) yield return (file, CloudAssetRole.Clip);
        if (scope == CloudSendScope.Videos) yield break;

        foreach (var file in Files(paths.RecordingLibraryDir, ".wav", ".mp3", ".ogg")) yield return (file, CloudAssetRole.Sound);
        foreach (var file in Files(paths.MediaDir, ".wav", ".mp3", ".ogg")) yield return (file, CloudAssetRole.Sound);
        foreach (var file in Files(paths.MediaDir, ".png", ".jpg", ".jpeg", ".gif", ".webp", ".webm")) yield return (file, CloudAssetRole.Artwork);
    }

    /// <summary>Sends every file that hasn't been sent yet. Returns false when another sync is already running. While a stream or a
    /// recording is running it does nothing (see <see cref="WaitingFor"/>).</summary>
    public Task<bool> SendAsync(CancellationToken cancellationToken) =>
        RunAsync(pausesWhenLive: true, token => SendCoreAsync(CloudSendScope.Everything, token), cancellationToken);

    /// <summary>Makes the library's videos match the recordings and clips on this PC: a video the library no longer has is sent
    /// again, and one it turned down gets another look. Returns false when another sync is already running. While a stream or a
    /// recording is running it does nothing (see <see cref="WaitingFor"/>).</summary>
    public Task<bool> ResyncVideosAsync(CancellationToken cancellationToken) =>
        RunAsync(pausesWhenLive: true, async token => await ResyncCoreAsync(token) ?? SentText(Status.Sent, again: false), cancellationToken);

    /// <summary>Removes these videos (recordings, clips and exports) from the library. Files on this PC are never touched, so a
    /// later send puts them back. Anything that isn't a video is left alone, whatever is passed in. A finished video whose copy on
    /// this PC has gone is checked for right before it would be removed, and is kept unless <paramref name="includeOnlyInLibrary"/>
    /// says the person agreed to lose it for good.</summary>
    public Task<bool> ClearVideosAsync(IReadOnlyCollection<CloudAsset> assets, bool includeOnlyInLibrary, CancellationToken cancellationToken) =>
        RunAsync(pausesWhenLive: false, async token => RemovedText(await ClearCoreAsync(assets, includeOnlyInLibrary, token)), cancellationToken);

    /// <summary>Removes these videos from the library, by the same rules, and then sends the recordings and clips again. It doesn't
    /// start at all while a stream or a recording is running, so the library is never emptied when it can't be filled again straight away.</summary>
    public Task<bool> ClearAndResyncVideosAsync(IReadOnlyCollection<CloudAsset> assets, bool includeOnlyInLibrary, CancellationToken cancellationToken) =>
        RunAsync(pausesWhenLive: true, async token =>
        {
            var cleared = await ClearCoreAsync(assets, includeOnlyInLibrary, token);
            var stop = await ResyncCoreAsync(token);
            return stop ?? $"{RemovedText(cleared)} {SentText(Status.Sent, again: true)}";
        }, cancellationToken);

    /// <summary>Stops whatever is running, from any screen. What was already sent or removed stays that way, and the next run
    /// carries on from there.</summary>
    public void Stop()
    {
        CancellationTokenSource? running;
        lock (_gate) running = _running;
        try
        {
            running?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The work has already ended.
        }
    }

    /// <summary>Lets a file the library turned down be looked at again, or retries an unconfirmed sound name immediately.</summary>
    public void Retry(string path)
    {
        if (!journal.ResetNameAttempt(path)) journal.Forget(path);
    }

    /// <summary>Renames an already sent canonical sound in the library without sending its bytes again. The first reference is
    /// canonical while it remains; aliases never rename the shared file. An unsent sound gets its name on the next send.</summary>
    public Task<string?> RenameSoundAsync(string mediaId, string name, CancellationToken cancellationToken = default) =>
        RenameSoundCoreAsync(mediaId, name, waitForBusy: false, cancellationToken);

    private async Task<string?> RenameSoundCoreAsync(string mediaId, string name, bool waitForBusy, CancellationToken cancellationToken)
    {
        var path = media.GetPath(mediaId);
        if (path is null) return null;
        var known = journal.Find(path) is { State: CloudSyncState.Sent or CloudSyncState.Sending, AssetId: not null };
        if (!known && !journal.Entries().Any(e => IsSoundPath(e.Path) && e.AssetId is not null
            && e.State is CloudSyncState.Sent or CloudSyncState.Sending)) return null;

        var sound = known ? KnownSound(path) : null;
        var key = sound is null ? path : media.GetPath(sound.MediaId) ?? path;
        if (known)
        {
            NoteRename(key, sound?.Name ?? name, sound?.Name);
            if (sound is not null) journal.RememberSound(key, sound.Id);
        }

        if (activity.Busy != StudioBusy.Nothing)
        {
            if (!known) return null;
            var ranWhileLive = await RunAsync(true, _ => Task.FromResult<string?>(null), cancellationToken);
            return ranWhileLive ? Status.Message ?? RenameDeferred : RenameDeferred;
        }

        SoundGroupInfo? group = null;
        var alias = false;
        string? result = null;
        var ran = await RunAsync(pausesWhenLive: true, async token =>
        {
            if (SentSoundEntry(group!) is null)
            {
                return result = RenameDeferred;
            }
            result = await RenameCoreAsync(group!.CanonicalPath ?? path, token);
            return result;
        }, cancellationToken, async token =>
        {
            if (activity.Busy != StudioBusy.Nothing) return false;
            group = await SoundGroupAsync(path, token: token);
            if (group.Paths.Any(p => journal.Find(p) is { State: CloudSyncState.Sent or CloudSyncState.Sending, AssetId: not null }))
            {
                sound = group.Sound;
                key = group.CanonicalPath ?? path;
                if (sound is not null) journal.RememberSound(key, sound.Id);
                alias = group.Shared && sound?.Name != name;
                NoteRename(key, sound?.Name ?? name, sound?.Name);
                return true;
            }
            return false;
        }, waitForBusy);
        if (!ran) return known ? RenameDeferred : null;
        if (result is not null) return result;
        if (group is null) return known ? RenameDeferred : null;
        if (group.Paths.Any(p => journal.Find(p) is { State: CloudSyncState.Sent or CloudSyncState.Sending, AssetId: not null })
            && (activity.Busy != StudioBusy.Nothing || Status.Message is not null)) return Status.Message ?? RenameDeferred;
        return alias ? SharedName : null;
    }

    private SoundItem? KnownSound(string path)
    {
        var entry = journal.Find(path);
        var sounds = studio?.Current.Soundboards.SelectMany(b => b.Sounds).Where(s => !string.IsNullOrWhiteSpace(s.MediaId)).ToList() ?? [];
        if (entry?.AssetId is { } assetId)
        {
            var remembered = journal.Entries().Where(e => e.AssetId == assetId && e.SoundId is not null).Select(e => e.SoundId).Distinct().ToList();
            if (remembered.Count == 1 && sounds.FirstOrDefault(s => s.Id == remembered[0]) is { } canonical) return canonical;
        }
        return sounds.FirstOrDefault(s => media.GetPath(s.MediaId) == path);
    }

    private void NoteRename(string path, string name, string? soundName)
    {
        lock (_gate) _renames[path] = (name, soundName);
        journal.SetRequestedName(path, name, soundName);
    }

    private void RememberStudioNames()
    {
        lock (_gate)
        {
            _studioNames.Clear();
            if (studio is null) return;
            foreach (var sound in studio.Current.Soundboards.SelectMany(b => b.Sounds))
                _studioNames[sound.Id] = (sound.MediaId, sound.Name);
        }
    }

    private void StudioChanged(object? sender, StudioChangedEventArgs args)
    {
        if (args.Area is not (StudioAreas.Soundboards or StudioAreas.All)) return;
        var changed = new List<SoundItem>();
        lock (_gate)
        {
            if (history?.IsReplaying == true && studio is not null)
                foreach (var sound in studio.Current.Soundboards.SelectMany(b => b.Sounds))
                    if (_studioNames.TryGetValue(sound.Id, out var earlier) && earlier.MediaId == sound.MediaId && earlier.Name != sound.Name)
                        changed.Add(sound);
        }
        RememberStudioNames();
        foreach (var sound in changed)
        {
            lock (_gate) _historyRenames = ReconcileHistoryRenameAsync(_historyRenames, sound);
        }
    }

    private async Task ReconcileHistoryRenameAsync(Task previous, SoundItem sound)
    {
        try
        {
            await previous;
            if (studio?.Current.Soundboards.SelectMany(b => b.Sounds).FirstOrDefault(s => s.Id == sound.Id) is not { } current
                || current.MediaId != sound.MediaId || current.Name != sound.Name) return;
            await RenameSoundCoreAsync(sound.MediaId, sound.Name, waitForBusy: true, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogInformation(ex, "A sound's cloud name couldn't be updated after a history change.");
        }
    }

    /// <summary>Brings back library files that aren't on this PC yet. Anything that doesn't pass the usual checks stays in the library only.
    /// Only files the library has finished storing are brought back, never one that is still being sent to it. While a stream or a
    /// recording is running it does nothing (see <see cref="WaitingFor"/>).</summary>
    public Task<bool> BringBackAsync(CancellationToken cancellationToken) =>
        RunAsync(pausesWhenLive: true, BringBackCoreAsync, cancellationToken);

    // The one place that runs a piece of work: one at a time, from a clean status, and (for work that reads or writes this PC's
    // media) not started while a stream or a recording is running, and stopped if one starts.
    private async Task<bool> RunAsync(bool pausesWhenLive, Func<CancellationToken, Task<string?>> work, CancellationToken cancellationToken,
        Func<CancellationToken, Task<bool>>? ready = null, bool waitForBusy = false)
    {
        if (waitForBusy) await _busy.WaitAsync(cancellationToken);
        else if (!await _busy.WaitAsync(0, cancellationToken)) return false;
        try
        {
            var live = activity.Busy;
            if (pausesWhenLive && live != StudioBusy.Nothing)
            {
                Set(CloudSyncStatus.Idle with { Message = NotStartedText(live) });
                return true;
            }

            using var pause = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            // Stop() can reach the work from the moment a screen shows it as busy.
            lock (_gate) _running = pause;
            string? stoppedFor = null;
            var started = false;
            void OnActivity(object? sender, EventArgs e)
            {
                var now = activity.Busy;
                if (now == StudioBusy.Nothing) return;
                stoppedFor = StoppedText(now);
                try
                {
                    pause.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // The work has already ended.
                }
            }

            if (pausesWhenLive)
            {
                activity.Changed += OnActivity;

                // Something may have started after the check above and before this was listening.
                OnActivity(this, EventArgs.Empty);
            }

            try
            {
                if (ready is not null && !await ready(pause.Token)) return true;
                started = true;
                Set(CloudSyncStatus.Idle with { Busy = true });
                string? message;
                try
                {
                    message = await work(pause.Token);
                }
                catch (CloudLibraryException ex)
                {
                    message = ex.Message;
                }

                Update(s => s with { Busy = false, Current = null, Preparing = false, Message = message });
            }
            catch (OperationCanceledException) when (stoppedFor is not null && !cancellationToken.IsCancellationRequested)
            {
                // A stream or a recording started. What was done is safe, and the next run carries on from there.
                if (started) Update(s => s with { Busy = false, Current = null, Preparing = false, Message = stoppedFor });
            }
            catch (OperationCanceledException) when (pause.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                // Stopped from a screen with Stop(), not by the caller's own token, so it ends quietly.
                if (started) Update(s => s with { Busy = false, Current = null, Preparing = false, Message = "Stopped." });
            }
            catch (OperationCanceledException)
            {
                if (started) Update(s => s with { Busy = false, Current = null, Preparing = false, Message = "Stopped." });
                throw;
            }
            catch (Exception)
            {
                // Whatever went wrong, the screen must not be left showing work that has stopped.
                if (started) Update(s => s with { Busy = false, Current = null, Preparing = false, Message = "That didn't finish. Try again in a moment." });
                throw;
            }
            finally
            {
                lock (_gate) _running = null;
                if (pausesWhenLive) activity.Changed -= OnActivity;
            }

            return true;
        }
        finally
        {
            _busy.Release();
        }
    }

    // What is going on right now, worked out each time it is asked so a screen never shows a reason that has ended.
    private string? WaitReason() => activity.Busy switch
    {
        StudioBusy.Streaming => "A stream is live, so sending and bringing files back are switched off until it ends.",
        StudioBusy.Recording => "A recording is running, so sending and bringing files back are switched off until it stops.",
        _ => null,
    };

    // What is kept once a run was held back or stopped. These are in the past tense, so they are still true whenever they are read.
    private static string NotStartedText(StudioBusy busy) => busy == StudioBusy.Streaming
        ? "Nothing was changed because a stream was live. Try again once it has ended."
        : "Nothing was changed because a recording was running. Try again once it has stopped.";

    private static string StoppedText(StudioBusy busy) => busy == StudioBusy.Streaming
        ? "Stopped because a stream started. Everything done so far is kept. Start it again once the stream has ended."
        : "Stopped because a recording started. Everything done so far is kept. Start it again once the recording has stopped.";

    private async Task<string?> BringBackCoreAsync(CancellationToken cancellationToken)
    {
        var listing = await api.ListAsync(cancellationToken);
        foreach (var asset in listing.Assets.Where(a => !a.ReadOnly && a.Role is not (CloudAssetRole.Reel or CloudAssetRole.Settings)
            && a.State == CloudAssetState.Committed && !journal.Has(a.AssetId)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Update(s => s with { Current = asset.Name, SentBytes = 0, TotalBytes = asset.Bytes });
            if (await TryBringBackAsync(asset, cancellationToken)) Update(s => s with { BroughtBack = s.BroughtBack + 1 });
        }

        return null;
    }

    private async Task<string?> ResyncCoreAsync(CancellationToken cancellationToken)
    {
        // A recording or clip this PC has notes about is looked at again when the library no longer has it, or had turned it down.
        // One that is still there is left alone, so nothing already stored is read or sent twice.
        var listing = await api.ListAsync(cancellationToken);
        var held = listing.Assets.Where(a => a.State == CloudAssetState.Committed).Select(a => a.AssetId).ToHashSet(StringComparer.Ordinal);
        journal.ForgetWhere(e => IsVideoFile(e.Path)
            && (e.State == CloudSyncState.KeptHere || (e.State == CloudSyncState.Sent && (e.AssetId is null || !held.Contains(e.AssetId)))));
        return await SendCoreAsync(CloudSendScope.Videos, cancellationToken);
    }

    private async Task<(int Removed, int CouldNot, int Kept)> ClearCoreAsync(IReadOnlyCollection<CloudAsset> assets, bool includeOnlyInLibrary, CancellationToken cancellationToken)
    {
        var videos = assets
            .Where(a => !a.ReadOnly)
            .Where(a => a.Role is CloudAssetRole.Recording or CloudAssetRole.Clip or CloudAssetRole.Export)
            .DistinctBy(a => a.AssetId)
            .ToList();
        var removed = new List<string>(videos.Count);
        var couldNot = 0;
        var kept = 0;
        try
        {
            foreach (var asset in videos)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // The list the person confirmed can be a few seconds old, and a recording may have been deleted, moved or replaced
                // since. A finished video that has no copy on this PC any more would be lost for good, so unless they agreed to that
                // it is looked at again right before it goes, and stays when it has become library-only.
                if (!includeOnlyInLibrary && asset.State == CloudAssetState.Committed && !journal.IsOnThisPc(asset.AssetId))
                {
                    kept++;
                    continue;
                }

                Update(s => s with { Current = asset.Name, SentBytes = 0, TotalBytes = 0 });
                try
                {
                    await api.DeleteAsync(asset.AssetId, cancellationToken);
                    removed.Add(asset.AssetId);
                }
                catch (CloudLibraryException ex) when (ex.Kind == CloudProblemKind.NotFound)
                {
                    removed.Add(asset.AssetId);
                }
                catch (CloudLibraryException ex) when (ex.Kind is CloudProblemKind.Busy or CloudProblemKind.NotReady or CloudProblemKind.Invalid)
                {
                    couldNot++;
                    logger.LogInformation("A library video couldn't be removed right now: {Kind}", ex.Kind);
                }
            }
        }
        finally
        {
            // What was removed is forgotten even when the rest is stopped, so a later send puts those videos back.
            journal.ForgetAssets(removed);
        }

        return (removed.Count, couldNot, kept);
    }

    private static string RemovedText((int Removed, int CouldNot, int Kept) result)
    {
        var (removed, couldNot, kept) = result;
        var parts = new List<string>(3);
        if (removed > 0) parts.Add(removed == 1 ? "Removed 1 video from your library." : $"Removed {removed} videos from your library.");
        if (couldNot > 0) parts.Add(couldNot == 1 ? "1 video couldn't be removed right now." : $"{couldNot} videos couldn't be removed right now.");
        if (kept > 0) parts.Add(kept == 1 ? "1 video was left in your library because it is no longer on this PC." : $"{kept} videos were left in your library because they are no longer on this PC.");
        return parts.Count == 0 ? "There are no videos to remove." : string.Join(' ', parts);
    }

    private static string SentText(int sent, bool again) => (sent, again) switch
    {
        (0, false) => "Nothing new needed sending.",
        (0, true) => "There was nothing on this PC to send again.",
        (1, false) => "1 recording or clip was sent.",
        (1, true) => "1 recording or clip was sent again.",
        (_, false) => $"{sent} recordings and clips were sent.",
        _ => $"{sent} recordings and clips were sent again.",
    };

    private bool IsVideoFile(string path) => PathGuard.IsUnder(path, paths.StreamRecordingsDir) || PathGuard.IsUnder(path, paths.StreamClipsDir);

    private sealed record SoundGroupInfo(SoundItem? Sound, string? CanonicalPath, bool Shared, IReadOnlyList<string> Paths);

    private Task<SoundGroupInfo> SoundGroupAsync(string path, string? assetId = null, CancellationToken token = default) =>
        Task.Run(() => SoundGroup(path, assetId, token), token);

    private SoundGroupInfo SoundGroup(string path, string? assetId, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { path };
        var sounds = studio?.Current.Soundboards.SelectMany(b => b.Sounds)
            .Where(s => !string.IsNullOrWhiteSpace(s.MediaId))
            .Select(s => (Sound: s, Path: media.GetPath(s.MediaId)))
            .Where(s => s.Path is not null)
            .Select(s => (s.Sound, Path: s.Path!)).ToList() ?? [];
        var entries = journal.Entries().Where(e => IsSoundPath(e.Path) && e.AssetId is not null
            && e.State is CloudSyncState.Sent or CloudSyncState.Sending).ToList();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (assetId is not null) ids.Add(assetId);
        if (journal.Find(path) is { AssetId: { } id, State: CloudSyncState.Sent or CloudSyncState.Sending }) ids.Add(id);
        // Identical local audio is grouped before sending; converted copies can instead reveal their shared ID on upload.
        var hash = sounds.Count > 0 ? SoundHash(path, token) : null;
        foreach (var sound in sounds)
        {
            token.ThrowIfCancellationRequested();
            if (paths.Contains(sound.Path) || hash is not null && hash == SoundHash(sound.Path, token))
            {
                paths.Add(sound.Path);
                if (journal.Find(sound.Path) is { AssetId: { } linked, State: CloudSyncState.Sent or CloudSyncState.Sending }) ids.Add(linked);
            }
        }
        foreach (var entry in entries.Where(e => e.SoundId is not null && !paths.Contains(e.Path)))
        {
            token.ThrowIfCancellationRequested();
            if (hash is null || hash != SoundHash(entry.Path, token)) continue;
            paths.Add(entry.Path);
            ids.Add(entry.AssetId!);
        }
        foreach (var entry in entries)
        {
            if (ids.Contains(entry.AssetId!)) paths.Add(entry.Path);
        }
        var group = sounds.Where(s => paths.Contains(s.Path) || ids.Contains(journal.Find(s.Path)?.AssetId ?? "")).ToList();
        var remembered = entries.Where(e => paths.Contains(e.Path) && e.SoundId is not null)
            .Select(e => e.SoundId).Distinct(StringComparer.Ordinal).ToList();
        var canonical = group.FirstOrDefault(s => remembered.Contains(s.Sound.Id));
        // A single remembered reference stays canonical across moves; if old notes disagree, studio order breaks the tie.
        if (remembered.Count == 1) canonical = group.FirstOrDefault(s => s.Sound.Id == remembered[0]);
        if (canonical.Sound is null) canonical = group.FirstOrDefault();
        return new(canonical.Sound, canonical.Path, group.Select(s => s.Sound.Id).Distinct(StringComparer.Ordinal).Skip(1).Any(), [.. paths]);
    }

    private bool IsSoundPath(string path) => PathGuard.IsUnder(path, paths.MediaDir) && Path.GetExtension(path).ToLowerInvariant() is ".wav" or ".mp3" or ".ogg"
        || PathGuard.IsUnder(path, paths.RecordingLibraryDir) && Path.GetExtension(path).ToLowerInvariant() is ".wav" or ".mp3" or ".ogg";

    private (long Bytes, string Hash)? SoundHash(string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!IsSoundPath(path)) return null;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            var bytes = info.Length;
            var modified = info.LastWriteTimeUtc.Ticks;
            lock (_gate)
                if (_soundHashes.TryGetValue(path, out var cached) && cached.Bytes == bytes && cached.Modified == modified)
                    return (bytes, cached.Hash);
            using var stream = File.OpenRead(path);
            using var hashAlgorithm = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[64 * 1024];
            int read;
            while ((read = stream.Read(buffer)) != 0)
            {
                token.ThrowIfCancellationRequested();
                hashAlgorithm.AppendData(buffer, 0, read);
            }
            token.ThrowIfCancellationRequested();
            var hash = Convert.ToHexStringLower(hashAlgorithm.GetHashAndReset());
            info.Refresh();
            if (info.Length != bytes || info.LastWriteTimeUtc.Ticks != modified) return null;
            lock (_gate) _soundHashes[path] = (bytes, modified, hash);
            return (bytes, hash);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private CloudSyncEntry? SentSoundEntry(SoundGroupInfo group) =>
        (group.CanonicalPath is { } path ? journal.Find(path) : null) is { State: CloudSyncState.Sent, AssetId: not null } canonical
            ? canonical
            : group.Paths.Select(journal.Find).FirstOrDefault(e => e is { State: CloudSyncState.Sent, AssetId: not null });

    private string? DesiredName(string path, SoundItem? sound)
    {
        if (sound is not null) path = media.GetPath(sound.MediaId) ?? path;
        var entry = journal.Find(path);
        (string Name, string? SoundName)? rename;
        lock (_gate) rename = _renames.TryGetValue(path, out var latest) ? latest : null;
        if (rename is null && entry?.RequestedName is { } requested) rename = (requested, entry.RequestedSoundName);
        if (rename is { } desired && desired.SoundName == sound?.Name) return desired.Name;
        if (rename is not null)
        {
            lock (_gate)
            {
                if (_renames.TryGetValue(path, out var current) && current == rename.Value) _renames.Remove(path);
                if (entry is not null && entry.RequestedName == rename.Value.Name && entry.RequestedSoundName == rename.Value.SoundName)
                    journal.ClearRequestedName(path, rename.Value.Name, rename.Value.SoundName);
            }
        }
        return sound?.Name;
    }

    private static CloudUploadCandidate Named(CloudUploadCandidate candidate, string? name)
    {
        return !string.IsNullOrWhiteSpace(name)
            ? candidate with { Name = CloudFileFormats.NameFor(name + CloudFileFormats.ExtensionFor(candidate.MimeType), candidate.MimeType) }
            : candidate;
    }

    private async Task<string?> RenameCoreAsync(string path, CancellationToken cancellationToken)
    {
        var group = await SoundGroupAsync(path, token: cancellationToken);
        var sound = group.Sound;
        if (sound is not null) journal.RememberSound(path, sound.Id);
        var candidate = eligibility.Check(path, CloudAssetRole.Sound, out _);
        if (candidate is null) return RenameDeferred;
        candidate = Named(candidate, DesiredName(path, sound));
        if (SentSoundEntry(group) is not { } entry) return null;
        if (entry.Name == candidate.Name)
        {
            journal.ReconcileAsset(entry.AssetId!, entry.Name!, sound?.Id);
            return null;
        }

        string? converted = null;
        try
        {
            var upload = candidate;
            if (candidate.Conversion != CloudConversion.None)
            {
                if (!converter.IsAvailable) return RenameDeferred;
                Update(s => s with { Current = candidate.Name, Preparing = true, SentBytes = 0, TotalBytes = 0 });
                converted = await converter.ConvertAsync(candidate.Path, candidate.Conversion, cancellationToken);
                upload = candidate with { Path = converted, Bytes = new FileInfo(converted).Length };
            }
            Update(s => s with { Current = upload.Name, Preparing = false, SentBytes = 0, TotalBytes = upload.Bytes });
            var asset = await uploader.UploadAsync(upload, null, null, null, cancellationToken);
            var current = (await SoundGroupAsync(path, asset.AssetId, cancellationToken)).Sound;
            if (current is not null) journal.RememberSound(path, current.Id);
            journal.ReconcileAsset(asset.AssetId, asset.Name, current?.Id);
            var desired = Named(candidate, DesiredName(path, current)).Name;
            if (current?.Id != sound?.Id && current is not null && asset.Name != desired && !asset.ReadOnly)
            {
                asset = await uploader.UploadAsync(upload with { Name = desired }, null, null, null, cancellationToken);
                journal.ReconcileAsset(asset.AssetId, asset.Name, current?.Id);
                upload = upload with { Name = desired };
            }
            current = (await SoundGroupAsync(path, asset.AssetId, cancellationToken)).Sound;
            if (asset.Name != candidate.Name || current is not null && Named(candidate, current.Name).Name != candidate.Name)
            {
                if (asset.Name != upload.Name) journal.NoteNameAttempt(asset.AssetId, upload.Name, _clock.GetUtcNow() + NameRetryDelay);
                return RenameDeferred;
            }
            return null;
        }
        catch (CloudLibraryException ex)
        {
            logger.LogInformation("A sound's cloud name couldn't be updated: {Kind}", ex.Kind);
            return RenameDeferred;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogInformation(ex, "A sound's cloud name couldn't be updated because its file couldn't be read.");
            return RenameDeferred;
        }
        finally
        {
            if (converted is not null) Common.SafeFile.TryDelete(converted);
        }
    }

    private async Task<string?> SendCoreAsync(CloudSendScope scope, CancellationToken cancellationToken)
    {
        // Anything an earlier send left in the working folder, for example when the app was closed part way through, goes first.
        converter.Sweep();
        var waitingForTools = 0;
        foreach (var (path, role) in Sources(scope).ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var info = new FileInfo(path);
            if (!info.Exists) continue;

            var candidate = eligibility.Check(path, role, out var problem);
            if (candidate is null)
            {
                if (problem != CloudUploadEligibility.StillWriting && !journal.IsSettled(path, info.Length, info.LastWriteTimeUtc.Ticks)) KeepHere(path, info, problem);
                continue;
            }
            var sound = candidate.Role == CloudAssetRole.Sound ? (await SoundGroupAsync(path, token: cancellationToken)).Sound : null;
            if (sound is not null) journal.RememberSound(path, sound.Id);
            if (candidate.Role == CloudAssetRole.Sound) candidate = Named(candidate, DesiredName(path, sound));
            if (journal.IsSettled(path, info.Length, info.LastWriteTimeUtc.Ticks, candidate.Role == CloudAssetRole.Sound && (sound is not null || journal.Find(path)?.RequestedName is not null) ? candidate.Name : null, _clock.GetUtcNow())) continue;

            string? converted = null;
            try
            {
                var upload = candidate;
                if (candidate.Conversion != CloudConversion.None)
                {
                    // Not remembered: once the tools are there, the file is looked at again.
                    if (!converter.IsAvailable)
                    {
                        waitingForTools++;
                        continue;
                    }

                    Update(s => s with { Current = candidate.Name, Preparing = true, SentBytes = 0, TotalBytes = 0 });
                    converted = await converter.ConvertAsync(candidate.Path, candidate.Conversion, cancellationToken);
                    upload = candidate with { Path = converted, Bytes = new FileInfo(converted).Length };
                }

                if (!await SendOneAsync(candidate, upload, info, cancellationToken, sound?.Id)) continue;
                Update(s => s with { Sent = s.Sent + 1 });
            }
            catch (CloudLibraryException ex) when (ex.Kind is CloudProblemKind.Invalid or CloudProblemKind.OverLimit)
            {
                KeepHere(path, info, ex.Message, sound?.Id);
            }
            catch (CloudLibraryException ex) when (ex.Kind is CloudProblemKind.Busy or CloudProblemKind.NotReady)
            {
                if (ex.Kind == CloudProblemKind.NotReady && candidate.Conversion != CloudConversion.None && converted is null) waitingForTools++;
                logger.LogInformation("A file will be sent later: {Kind}", ex.Kind);
            }
            catch (CloudLibraryException ex)
            {
                // Signing in, permission or connection problems affect every file, so stop here and say why.
                return ex.Message;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogInformation("A file couldn't be read and will be tried again later.");
            }
            finally
            {
                if (converted is not null) Common.SafeFile.TryDelete(converted);
            }
        }

        return waitingForTools switch
        {
            0 => null,
            1 => "1 file needs the streaming tools before it can be sent.",
            _ => $"{waitingForTools} files need the streaming tools before they can be sent.",
        };
    }

    /// <param name="source">The file on this PC, which is what the notes and the change check are about.</param>
    /// <param name="upload">What is sent: the same file, or the converted copy of it.</param>
    private async Task<bool> SendOneAsync(CloudUploadCandidate source, CloudUploadCandidate upload, FileInfo info, CancellationToken cancellationToken, string? soundId)
    {
        var modified = info.LastWriteTimeUtc.Ticks;
        var earlier = journal.Find(source.Path);
        var resume = earlier is { State: CloudSyncState.Sending } && earlier.Bytes == source.Bytes && earlier.ModifiedTicks == modified
            ? earlier.AssetId
            : null;

        for (var attempt = 0; ; attempt++)
        {
            Update(s => s with { Current = upload.Name, Preparing = false, SentBytes = 0, TotalBytes = upload.Bytes });
            string? assetId = resume;
            try
            {
                var asset = await uploader.UploadAsync(upload, resume,
                    new Progress<long>(sent => Update(s => s with { SentBytes = sent })),
                    id =>
                    {
                        assetId = id;
                        journal.SetUpload(Entry(source.Path, source.Bytes, modified, CloudSyncState.Sending, id, null) with { SoundId = soundId });
                    }, cancellationToken);

                // A file that changed while it was being sent isn't what was stored; it will be looked at again.
                info.Refresh();
                if (!info.Exists || info.Length != source.Bytes || info.LastWriteTimeUtc.Ticks != modified)
                {
                    journal.Forget(source.Path);
                    return false;
                }

                var canonical = source.Role == CloudAssetRole.Sound ? (await SoundGroupAsync(source.Path, asset.AssetId, cancellationToken)).Sound : null;
                journal.SetUpload(Entry(source.Path, source.Bytes, modified, CloudSyncState.Sent, asset.AssetId, null) with { Name = asset.Name, SoundId = canonical?.Id ?? soundId });
                if (source.Role == CloudAssetRole.Sound)
                {
                    journal.ReconcileAsset(asset.AssetId, asset.Name, canonical?.Id);
                    if (canonical is not null)
                    {
                        var desired = Named(source, DesiredName(source.Path, canonical)).Name;
                        // A conversion can reveal an existing asset with a different canonical sound than this source knew about.
                        if (canonical.Id != soundId && asset.Name != desired && !asset.ReadOnly)
                        {
                            asset = await uploader.UploadAsync(upload with { Name = desired }, null, null, null, cancellationToken);
                            journal.ReconcileAsset(asset.AssetId, asset.Name, canonical.Id);
                            upload = upload with { Name = desired };
                        }
                        if (asset.Name != desired)
                        {
                            var canonicalPath = media.GetPath(canonical.MediaId);
                            if (canonicalPath is not null) journal.SetRequestedName(canonicalPath, DesiredName(source.Path, canonical) ?? canonical.Name, canonical.Name);
                            if (asset.Name != upload.Name) journal.NoteNameAttempt(asset.AssetId, upload.Name, _clock.GetUtcNow() + NameRetryDelay);
                            return false;
                        }
                    }
                }
                return true;
            }
            catch (CloudLibraryException ex) when (ex.Kind == CloudProblemKind.NotFound && assetId is not null && attempt == 0)
            {
                // The library has let the earlier, half-finished try go. Start it again from the beginning.
                journal.Forget(source.Path);
                resume = null;
            }
        }
    }

    private async Task<bool> TryBringBackAsync(CloudAsset asset, CancellationToken cancellationToken)
    {
        string? downloaded = null;
        try
        {
            downloaded = await downloader.DownloadAsync(asset, paths.CloudDownloadsDir, new Progress<long>(n => Update(s => s with { SentBytes = n })), cancellationToken);
            var placed = await PlaceAsync(asset, downloaded, cancellationToken);
            if (placed is null)
            {
                // Don't ask again; it stays in the library.
                journal.MarkBroughtBack(asset.AssetId);
                return false;
            }

            var info = new FileInfo(placed);
            journal.Set(Entry(placed, info.Length, info.LastWriteTimeUtc.Ticks, CloudSyncState.Sent, asset.AssetId, null));
            journal.MarkBroughtBack(asset.AssetId);
            return true;
        }
        catch (CloudLibraryException ex) when (ex.Kind is CloudProblemKind.Invalid or CloudProblemKind.NotReady or CloudProblemKind.NotFound)
        {
            logger.LogInformation("A library file couldn't be brought back: {Kind}", ex.Kind);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogInformation("A library file couldn't be saved on this PC.");
            return false;
        }
        finally
        {
            if (downloaded is not null) Common.SafeFile.TryDelete(downloaded);
        }
    }

    private async Task<string?> PlaceAsync(CloudAsset asset, string downloaded, CancellationToken cancellationToken)
    {
        switch (asset.Role)
        {
            case CloudAssetRole.Sound or CloudAssetRole.Artwork:
                var imported = await media.ImportFileAsync(downloaded, asset.Role == CloudAssetRole.Sound ? MediaKind.Audio : MediaKind.Image, cancellationToken);
                return imported.Success ? media.GetPath(imported.MediaId) : null;
            default:
                // Videos go back beside the others, under a name that can't collide with or overwrite anything.
                var folder = asset.Role == CloudAssetRole.Clip ? paths.StreamClipsDir : paths.StreamRecordingsDir;
                Directory.CreateDirectory(folder);
                var target = Path.Combine(folder, $"{SafeStem(asset.Name)} (from cloud {asset.AssetId[..8]}){(asset.MimeType == "video/webm" ? ".webm" : ".mp4")}");
                if (!PathGuard.IsUnder(target, folder)) return null;
                File.Move(downloaded, target, overwrite: false);
                return target;
        }
    }

    internal static string SafeStem(string name)
    {
        var stem = Path.GetFileNameWithoutExtension(name ?? "");
        var clean = new string([.. stem.Where(c => !Path.GetInvalidFileNameChars().Contains(c) && !char.IsControl(c))]).Trim(' ', '.');
        if (clean.Length > 80) clean = clean[..80].TrimEnd(' ', '.');
        return clean.Length == 0 ? "Recording" : clean;
    }

    private void KeepHere(string path, FileInfo info, string? reason, string? soundId = null) =>
        journal.SetUpload(Entry(path, info.Length, info.LastWriteTimeUtc.Ticks, CloudSyncState.KeptHere, null, reason) with { SoundId = soundId });

    private static CloudSyncEntry Entry(string path, long bytes, long modified, CloudSyncState state, string? assetId, string? reason) =>
        new() { Path = path, Bytes = bytes, ModifiedTicks = modified, State = state, AssetId = assetId, Reason = reason };

    private static IEnumerable<string> Files(string folder, params string[] extensions)
    {
        if (!Directory.Exists(folder)) return [];
        try
        {
            return Directory.EnumerateFiles(folder)
                .Where(f => extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void Set(CloudSyncStatus next)
    {
        lock (_gate) _status = next;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // Progress arrives on other threads while the run moves on, so each change starts from the status as it is at that moment.
    private void Update(Func<CloudSyncStatus, CloudSyncStatus> change)
    {
        lock (_gate) _status = change(_status);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
