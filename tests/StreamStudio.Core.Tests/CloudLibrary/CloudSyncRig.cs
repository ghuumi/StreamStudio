using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StreamStudio.CloudLibrary;
using StreamStudio.Core.CloudLibrary;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Tests.CloudLibrary;

/// <summary>
/// The cloud sync wired to stand-ins for everything outside this PC: an in-memory library, its storage, the file converter and
/// the stream. This PC's files are real, in a folder that is removed afterwards.
/// </summary>
internal sealed class CloudSyncRig : IDisposable
{
    private readonly HttpClient _http = new();

    public CloudSyncRig()
    {
        Root = Path.Combine(Path.GetTempPath(), "ss-cloudsync-" + Guid.NewGuid().ToString("N"));
        Paths = AppPaths.ForRoot(Root);
        Api = new FakeLibraryApi();
        Transport = new FakeBlockTransport(Api);
        Converter = new FakeConverter(Paths);
        Activity = new FakeActivity();
        Media = new NoMediaLibrary(Paths);
        Open();
    }

    public string Root { get; }

    public AppPaths Paths { get; }

    public FakeLibraryApi Api { get; }

    public FakeBlockTransport Transport { get; }

    public FakeConverter Converter { get; }

    public FakeActivity Activity { get; }

    public FakeTimeProvider Clock { get; } = new();

    public NoMediaLibrary Media { get; }

    public StreamStudio.Core.Tests.Storage.InMemoryStudio Studio { get; } = new();

    public CloudSyncJournal Journal { get; private set; } = null!;

    public CloudSyncService Service { get; private set; } = null!;

    /// <summary>Starts again the way the app does after it was closed: the notes about each file are read back from the disk.</summary>
    public void Restart() => Open();

    public string Write(string folder, string name, byte[] bytes)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public void Dispose()
    {
        _http.Dispose();
        try
        {
            Directory.Delete(Root, true);
        }
        catch (IOException)
        {
        }
    }

    private void Open()
    {
        Journal = new CloudSyncJournal(Paths, NullLogger<CloudSyncJournal>.Instance);
        Service = new CloudSyncService(
            Paths,
            new CloudUploadEligibility(Paths),
            new CloudUploader(Api, Transport, TimeProvider.System),
            new CloudDownloader(Api, _http),
            Api,
            Media,
            Journal,
            Converter,
            Activity,
            NullLogger<CloudSyncService>.Instance,
            Studio,
            Clock);
    }
}

/// <summary>What the library holds, and what it was asked to do. It follows the real library's rules: a file whose bytes are
/// already stored isn't stored twice, and an upload only finishes once its bytes have arrived.</summary>
internal sealed class FakeLibraryApi : ICloudLibraryApi
{
    private readonly List<CloudAsset> _assets = [];
    private readonly HashSet<string> _arrived = [];
    private int _next;

    public IReadOnlyList<CloudAsset> Assets => [.. _assets];

    public List<StartUploadRequest> Requests { get; } = [];

    public int Starts => Requests.Count;

    public int Lists { get; private set; }

    public List<string> Deleted { get; } = [];

    public List<string> DownloadRequests { get; } = [];

    /// <summary>What starting an upload throws, standing for a refusal or a connection problem.</summary>
    public Exception? Refuse { get; set; }

    public bool KeepDeduplicatedName { get; set; }

    /// <summary>What looking at the library throws.</summary>
    public Exception? ListFails { get; set; }

    /// <summary>What removing one library file throws, by its ID.</summary>
    public Dictionary<string, Exception> DeleteFails { get; } = [];

    /// <summary>Runs when a library file is about to be removed, with its ID, before it is. A test uses it to make something happen part way through a clear.</summary>
    public Func<string, Task>? OnDelete { get; set; }

    public Func<StartUploadRequest, Task>? OnStart { get; set; }

    /// <summary>Puts a file in the library that didn't come from this PC.</summary>
    public CloudAsset Seed(CloudAssetRole role, string name, CloudAssetState state = CloudAssetState.Committed, bool readOnly = false)
    {
        var (kind, mime) = role switch
        {
            CloudAssetRole.Sound => (CloudAssetKind.Audio, CloudFileFormats.Mp3),
            CloudAssetRole.Artwork => (CloudAssetKind.Image, CloudFileFormats.Png),
            _ => (CloudAssetKind.Video, CloudFileFormats.Mp4),
        };
        return Add(new StartUploadRequest
        {
            Kind = kind,
            Role = role,
            Name = name,
            MimeType = mime,
            Bytes = 1000,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(name)))
        }, state, readOnly);
    }

    /// <summary>Takes a file out of the library, as if it was removed somewhere else.</summary>
    public void Remove(string assetId) => _assets.RemoveAll(a => a.AssetId == assetId);

    /// <summary>The bytes of a file have reached the storage, so its upload can finish.</summary>
    public void Arrived(string assetId) => _arrived.Add(assetId);

    public Task<CloudLibraryListing> ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Lists++;
        if (ListFails is not null) throw ListFails;
        return Task.FromResult(new CloudLibraryListing
        {
            Assets = [.. _assets],
            UsedBytes = _assets.Sum(a => a.Bytes),
            LimitBytes = CloudLibraryRules.LimitBytes
        });
    }

    public async Task<StartUploadResponse> StartUploadAsync(StartUploadRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request);
        if (OnStart is { } hook) await hook(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (Refuse is not null) throw Refuse;

        var same = _assets.FirstOrDefault(a => a.Sha256 == request.Sha256 && a.Bytes == request.Bytes && a.Role == request.Role && a.Kind == request.Kind);
        if (same is { State: CloudAssetState.Committed })
        {
            if (!same.ReadOnly && !KeepDeduplicatedName && same.Name != request.Name)
            {
                var index = _assets.IndexOf(same);
                same = _assets[index] = same with { Name = request.Name };
            }
            return new StartUploadResponse { Asset = same, Grant = null };
        }

        var asset = same ?? Add(request, CloudAssetState.Pending);
        return new StartUploadResponse { Asset = asset, Grant = GrantFor(asset) };
    }

    public Task<TransferGrant> RefreshUploadGrantAsync(string assetId, CancellationToken cancellationToken) =>
        Task.FromResult(GrantFor(Find(assetId)));

    public Task<CloudAsset> CompleteUploadAsync(string assetId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var index = _assets.FindIndex(a => a.AssetId == assetId);
        if (index < 0) throw new CloudLibraryException(CloudProblemKind.NotFound, "That file isn't in the library.");
        if (_assets[index].State == CloudAssetState.Committed) return Task.FromResult(_assets[index]);
        if (!_arrived.Contains(assetId)) throw new CloudLibraryException(CloudProblemKind.NotReady, "That file hasn't finished arriving.");

        _assets[index] = _assets[index] with { State = CloudAssetState.Committed };
        return Task.FromResult(_assets[index]);
    }

    public Task<TransferGrant> DownloadGrantAsync(string assetId, CancellationToken cancellationToken)
    {
        DownloadRequests.Add(assetId);
        throw new CloudLibraryException(CloudProblemKind.NotFound, "That file isn't available.");
    }

    public async Task DeleteAsync(string assetId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (OnDelete is { } hook) await hook(assetId);
        cancellationToken.ThrowIfCancellationRequested();
        if (DeleteFails.TryGetValue(assetId, out var failure)) throw failure;
        if (_assets.RemoveAll(a => a.AssetId == assetId) == 0)
            throw new CloudLibraryException(CloudProblemKind.NotFound, "That file isn't in the library.");

        Deleted.Add(assetId);
    }

    private CloudAsset Add(StartUploadRequest request, CloudAssetState state, bool readOnly = false)
    {
        var asset = new CloudAsset
        {
            ReadOnly = readOnly,
            AssetId = (++_next).ToString("x32"),
            AssetVersion = 2,
            Kind = request.Kind,
            Role = request.Role,
            Name = request.Name,
            MimeType = request.MimeType,
            Bytes = request.Bytes,
            Sha256 = request.Sha256,
            State = state,
            CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(_next)
        };
        _assets.Add(asset);
        return asset;
    }

    private CloudAsset Find(string assetId) =>
        _assets.FirstOrDefault(a => a.AssetId == assetId) ?? throw new CloudLibraryException(CloudProblemKind.NotFound, "That file isn't in the library.");

    private static TransferGrant GrantFor(CloudAsset asset) => new()
    {
        AssetId = asset.AssetId,
        AssetVersion = asset.AssetVersion,
        Url = $"https://account.blob.core.windows.net/library/assets/{asset.AssetId}/v{asset.AssetVersion}{CloudFileFormats.ExtensionFor(asset.MimeType)}?sig=x",
        ExpiresAt = DateTimeOffset.UtcNow.AddHours(1)
    };
}

/// <summary>A file as the library's storage holds it once an upload is committed.</summary>
internal sealed record StoredFile(string AssetId, string MimeType, byte[] Content);

/// <summary>The library's storage: blocks wait on an address until they are committed, as they do in the real one.</summary>
internal sealed class FakeBlockTransport(FakeLibraryApi api) : IBlockTransport
{
    private readonly Dictionary<string, Dictionary<string, byte[]>> _waiting = [];

    public List<StoredFile> Commits { get; } = [];

    /// <summary>Runs when a block is about to be stored, before it is. A test uses it to make something happen part way through a send.</summary>
    public Func<Task>? OnStage { get; set; }

    public Task<IReadOnlyDictionary<string, long>> StagedAsync(Uri address, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyDictionary<string, long> sizes = Waiting(AssetId(address)).ToDictionary(b => b.Key, b => (long)b.Value.Length);
        return Task.FromResult(sizes);
    }

    public async Task StageAsync(Uri address, string blockId, ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (OnStage is { } hook) await hook();
        cancellationToken.ThrowIfCancellationRequested();
        Waiting(AssetId(address))[blockId] = data.ToArray();
    }

    public Task CommitAsync(Uri address, IReadOnlyList<string> blockIds, string mimeType, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var id = AssetId(address);
        var blocks = Waiting(id);
        Commits.Add(new StoredFile(id, mimeType, [.. blockIds.SelectMany(block => blocks[block])]));
        _waiting.Remove(id);
        api.Arrived(id);
        return Task.CompletedTask;
    }

    private Dictionary<string, byte[]> Waiting(string assetId)
    {
        if (!_waiting.TryGetValue(assetId, out var blocks)) _waiting[assetId] = blocks = [];
        return blocks;
    }

    // The address is .../assets/{id}/v2.mp3
    private static string AssetId(Uri address) => address.Segments[^2].TrimEnd('/');
}

/// <summary>Turns a file into one of the kept formats by writing a small valid file of that format, so what is sent can be
/// checked without running FFmpeg.</summary>
internal sealed class FakeConverter(AppPaths paths) : ICloudFileConverter
{
    public bool IsAvailable { get; set; } = true;

    /// <summary>What converting throws, standing for a file that can't be converted or tools that aren't ready.</summary>
    public Exception? Fail { get; set; }

    public List<(string Source, CloudConversion Conversion)> Converted { get; } = [];

    public int Sweeps { get; private set; }

    public string? LastOutput { get; private set; }

    public byte[]? LastOutputBytes { get; private set; }

    public byte[]? OutputBytes { get; set; }

    /// <summary>Runs while a file is being converted, before its copy is made.</summary>
    public Func<Task>? OnConvert { get; set; }

    public async Task<string> ConvertAsync(string source, CloudConversion conversion, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Converted.Add((source, conversion));
        if (OnConvert is { } hook) await hook();
        cancellationToken.ThrowIfCancellationRequested();
        if (Fail is not null) throw Fail;

        // What the copy holds depends on what went in, so two different files never end up the same.
        var fingerprint = SHA256.HashData(await File.ReadAllBytesAsync(source, cancellationToken));
        var (extension, start) = conversion switch
        {
            CloudConversion.SoundToMp3 => (".mp3", (byte[])[.. "ID3"u8, 4, 0, 0, 0, 0, 0, 0]),
            CloudConversion.WebpToPng => (".png", (byte[])[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
            CloudConversion.WebpToGif => (".gif", (byte[])[.. "GIF89a"u8]),
            _ => throw new ArgumentOutOfRangeException(nameof(conversion), conversion, "Nothing to convert."),
        };

        Directory.CreateDirectory(paths.CloudConvertDir);
        LastOutput = Path.Combine(paths.CloudConvertDir, Guid.NewGuid().ToString("N") + extension);
        LastOutputBytes = OutputBytes ?? [.. start, .. fingerprint];
        await File.WriteAllBytesAsync(LastOutput, LastOutputBytes, cancellationToken);
        return LastOutput;
    }

    public void Sweep()
    {
        Sweeps++;
        if (!Directory.Exists(paths.CloudConvertDir)) return;
        foreach (var file in Directory.EnumerateFiles(paths.CloudConvertDir)) File.Delete(file);
    }
}

/// <summary>Says whether a stream or a recording is running, and tells the sync when that changes.</summary>
internal sealed class FakeActivity : IStudioActivity
{
    private readonly Queue<StudioBusy> _reads = new();
    private StudioBusy _current;

    public StudioBusy Busy => _reads.Count > 0 ? _reads.Dequeue() : _current;

    public event EventHandler? Changed;

    public void Set(StudioBusy busy)
    {
        _current = busy;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>What the next looks at <see cref="Busy"/> say, one each, before it goes back to what <see cref="Set"/> last said.
    /// It stands for something starting between two looks, with no change announced yet.</summary>
    public void ScriptReads(params StudioBusy[] reads)
    {
        foreach (var read in reads) _reads.Enqueue(read);
    }
}

internal sealed class NoMediaLibrary(AppPaths paths) : IMediaLibrary
{
    public List<string?> Lookups { get; } = [];

    public Task<MediaImportResult> ImportAsync(Stream content, string originalFileName, MediaKind? expected = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(MediaImportResult.Fail("no"));

    public Task<MediaImportResult> ImportFileAsync(string path, MediaKind? expected = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(MediaImportResult.Fail("no"));

    public string? GetPath(string? mediaId)
    {
        Lookups.Add(mediaId);
        return mediaId is not null && File.Exists(Path.Combine(paths.MediaDir, mediaId)) ? Path.Combine(paths.MediaDir, mediaId) : null;
    }

    public void Delete(string? mediaId)
    {
    }
}
