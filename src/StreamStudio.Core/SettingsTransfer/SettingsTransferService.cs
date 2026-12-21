using Microsoft.Extensions.Logging;
using StreamStudio.CloudLibrary;
using StreamStudio.Core.CloudLibrary;
using StreamStudio.Core.Common;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.SettingsTransfer;

/// <summary>What saving or bringing over settings is doing right now. <see cref="Work"/> is null when nothing is.</summary>
public sealed record SettingsTransferStatus(string? Work, long Done, long Total)
{
    public static SettingsTransferStatus Idle { get; } = new(null, 0, 0);

    public bool Busy => Work is not null;
}

/// <summary>
/// Puts a password-locked copy of this PC's settings in the cloud library, and brings a copy from another PC here. Bringing one
/// here only gets it ready: it replaces this PC's settings the next time Stream Studio opens (see <see cref="PendingSettingsRestore"/>),
/// because almost everything in Stream Studio reads them while it runs. Nothing is sent or replaced unless she asks.
/// </summary>
public sealed class SettingsTransferService : INotifyChanged
{
    private readonly AppPaths _paths;
    private readonly ICloudSettingsLibrary _library;
    private readonly ICloudLibraryApi _api;
    private readonly CloudUploader _uploader;
    private readonly CloudDownloader _downloader;
    private readonly IStudioActivity _activity;
    private readonly Func<Task> _flush;
    private readonly Func<IReadOnlyDictionary<string, string>> _secrets;
    private readonly ILogger<SettingsTransferService> _logger;
    private readonly TimeProvider _clock;
    private readonly string _pcName;
    private readonly int _iterations;
    private readonly SemaphoreSlim _busy = new(1, 1);
    private readonly Lock _gate = new();
    private SettingsTransferStatus _status = SettingsTransferStatus.Idle;

    public SettingsTransferService(AppPaths paths, ICloudSettingsLibrary library, ICloudLibraryApi api, CloudUploader uploader,
        CloudDownloader downloader, IStudioActivity activity, Func<Task> flush, Func<IReadOnlyDictionary<string, string>> secrets,
        ILogger<SettingsTransferService> logger, TimeProvider? clock = null, string? pcName = null, int iterations = SettingsCipher.DefaultIterations)
    {
        _paths = paths;
        _library = library;
        _api = api;
        _uploader = uploader;
        _downloader = downloader;
        _activity = activity;
        _flush = flush;
        _secrets = secrets;
        _logger = logger;
        _clock = clock ?? TimeProvider.System;
        _pcName = pcName ?? Environment.MachineName;
        _iterations = iterations;
    }

    public event EventHandler? Changed;

    public SettingsTransferStatus Status
    {
        get { lock (_gate) return _status; }
    }

    /// <summary>Settings from another PC are ready and replace this PC's when Stream Studio next opens.</summary>
    public bool RestoreWaiting => PendingSettingsRestore.IsWaiting(_paths);

    /// <summary>Why saving and bringing over are held back right now, in plain words, or null when they can go ahead.</summary>
    public string? WaitingFor => _activity.Busy switch
    {
        StudioBusy.Streaming => "A stream is live, so your settings can't be saved or brought here until it ends.",
        StudioBusy.Recording => "A recording is running, so your settings can't be saved or brought here until it stops.",
        _ => null,
    };

    /// <summary>How the last bringing-over went, said once after Stream Studio opened with it.</summary>
    public SettingsRestoreResult? TakeLastRestore() => PendingSettingsRestore.TakeResult(_paths);

    /// <summary>The settings copies in the library, newest first. Unfinished uploads are left out.</summary>
    public async Task<IReadOnlyList<CloudAsset>> ListAsync(CancellationToken cancellationToken) =>
        (await _library.ListSettingsAsync(cancellationToken))
            .Where(a => a.State == CloudAssetState.Committed)
            .OrderByDescending(a => a.CreatedAt)
            .ToArray();

    /// <summary>Locks this PC's settings with <paramref name="password"/> and sends them to the library.</summary>
    public async Task<CloudAsset> SaveAsync(string password, CancellationToken cancellationToken)
    {
        if (password.Length < SettingsCipher.MinPasswordLength)
            throw new CloudLibraryException(CloudProblemKind.Invalid, $"Use a password of at least {SettingsCipher.MinPasswordLength} characters.");

        await EnterAsync();
        var path = Path.Combine(_paths.SettingsTransferDir, Guid.NewGuid().ToString("N") + CloudFileFormats.SettingsBackupExtension);
        try
        {
            Set("Checking your library…");
            await _library.ListSettingsAsync(cancellationToken);
            Set("Getting your settings ready…");
            await _flush();

            var manifest = new SettingsManifest
            {
                PcName = _pcName,
                CreatedAt = _clock.GetLocalNow(),
                AppVersion = typeof(SettingsTransferService).Assembly.GetName().Version?.ToString(3),
            };
            Directory.CreateDirectory(_paths.SettingsTransferDir);
            await Task.Run(() =>
            {
                var total = SettingsPackage.FilesToCopy(_paths).Sum(relative => Length(SettingsPackage.Full(_paths.RoamingRoot, relative)));
                Set("Locking your settings with your password…", 0, total);
                using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920);
                using var locked = SettingsCipher.Lock(file, password, _iterations);
                SettingsPackage.Write(locked, _paths, manifest, _secrets(), Reporter("Locking your settings with your password…", total), cancellationToken);
                locked.Finish();
            }, cancellationToken);

            var bytes = new FileInfo(path).Length;
            Set("Sending your settings to your library…", 0, bytes);
            var candidate = new CloudUploadCandidate(path, CloudAssetKind.File, CloudAssetRole.Settings, CloudFileFormats.SettingsBackup,
                bytes, CopyName(_pcName, manifest.CreatedAt));
            var asset = await _uploader.UploadAsync(candidate, null, Reporter("Sending your settings to your library…", bytes), null, cancellationToken);
            _logger.LogInformation("Settings copy saved to the cloud library ({Bytes} bytes).", bytes);
            return asset;
        }
        finally
        {
            SafeFile.TryDelete(path);
            Leave();
        }
    }

    /// <summary>Downloads a copy, opens it with <paramref name="password"/> and gets it ready to replace this PC's settings when
    /// Stream Studio next opens. A copy that was already waiting is replaced by this one.</summary>
    public async Task<SettingsManifest> BringHereAsync(CloudAsset asset, string password, CancellationToken cancellationToken)
    {
        if (asset.Role != CloudAssetRole.Settings)
            throw new CloudLibraryException(CloudProblemKind.Invalid, "That isn't a settings copy.");

        await EnterAsync();
        string? download = null;
        var zip = Path.Combine(_paths.SettingsTransferDir, Guid.NewGuid().ToString("N") + ".zip");
        var staging = false;
        try
        {
            Set("Downloading your settings…", 0, asset.Bytes);
            download = await _downloader.DownloadAsync(asset, _paths.SettingsTransferDir, Reporter("Downloading your settings…", asset.Bytes), cancellationToken);
            Set("Opening your settings with your password…", 0, asset.Bytes);
            var manifest = await Task.Run(async () =>
            {
                // The unlocked copy holds keys in plain text, so Windows deletes it as soon as it's closed, even if Stream Studio stops.
                await using var plain = new FileStream(zip, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920,
                    FileOptions.Asynchronous | FileOptions.DeleteOnClose);
                await using (var source = new FileStream(download, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous))
                {
                    await SettingsCipher.UnlockAsync(source, plain, password, cancellationToken);
                }

                await plain.FlushAsync(cancellationToken);
                plain.Position = 0;
                Set("Getting your settings ready for this PC…");
                staging = true;
                return SettingsPackage.Stage(plain, _paths, _paths.SettingsRestoreDir, cancellationToken);
            }, cancellationToken);
            _logger.LogInformation("Settings copy is ready and will be used when Stream Studio next opens.");
            return manifest;
        }
        catch (InvalidDataException ex)
        {
            _logger.LogWarning(ex, "A settings copy couldn't be read.");
            throw new CloudLibraryException(CloudProblemKind.Invalid, "These settings couldn't be opened here. Update Stream Studio on this PC, then try again.");
        }
        finally
        {
            if (staging && !RestoreWaiting) PendingSettingsRestore.Cancel(_paths);
            SafeFile.TryDelete(download);
            SafeFile.TryDelete(zip);
            Leave();
        }
    }

    /// <summary>Deletes a settings copy from the library. Nothing on this PC changes.</summary>
    public Task RemoveAsync(CloudAsset asset, CancellationToken cancellationToken) =>
        asset.Role == CloudAssetRole.Settings
            ? _api.DeleteAsync(asset.AssetId, cancellationToken)
            : throw new CloudLibraryException(CloudProblemKind.Invalid, "That isn't a settings copy.");

    /// <summary>Throws away settings waiting to be used, so this PC keeps its own.</summary>
    public void CancelWaitingRestore()
    {
        PendingSettingsRestore.Cancel(_paths);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The name a copy has in the library: which PC it's from and when.</summary>
    internal static string CopyName(string pcName, DateTimeOffset createdAt)
    {
        var pc = new string(pcName.Where(c => !char.IsControl(c) && c is not ('/' or '\\')).ToArray()).Trim();
        if (pc.Length == 0) pc = "a PC";
        if (pc.Length > 60) pc = pc[..60].Trim();
        return $"Settings from {pc} {createdAt:yyyy-MM-dd HH.mm}{CloudFileFormats.SettingsBackupExtension}";
    }

    private async Task EnterAsync()
    {
        if (!await _busy.WaitAsync(0))
            throw new CloudLibraryException(CloudProblemKind.Busy, "Your settings are already being saved or brought here.");
        if (WaitingFor is { } reason)
        {
            _busy.Release();
            throw new CloudLibraryException(CloudProblemKind.Busy, reason);
        }
    }

    private void Leave()
    {
        Set(null);
        _busy.Release();
    }

    private void Set(string? work, long done = 0, long total = 0)
    {
        lock (_gate) _status = new SettingsTransferStatus(work, done, total);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // Says how far along the work is, but only when the whole percent changes, so a page isn't redrawn for every few kilobytes.
    private IProgress<long> Reporter(string work, long total)
    {
        var shown = -1L;
        return new Progress(done =>
        {
            var percent = total <= 0 ? 0 : Math.Min(100, done * 100 / total);
            if (Interlocked.Exchange(ref shown, percent) != percent) Set(work, done, total);
        });
    }

    private static long Length(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private sealed class Progress(Action<long> report) : IProgress<long>
    {
        public void Report(long value) => report(value);
    }
}
