using StreamStudio.CloudLibrary;
using StreamStudio.Core.Common;

namespace StreamStudio.Core.CloudLibrary;

/// <summary>A refusal or failure from the cloud library, in plain words. It never carries a token or a signed address.</summary>
public sealed class CloudLibraryException(CloudProblemKind kind, string message) : Exception(message)
{
    public CloudProblemKind Kind { get; } = kind;
}

/// <summary>Gets a Microsoft sign-in token for the library, asking the person to sign in when needed. The returned token
/// is held in memory and sent only to the library service; it never goes to the editor or to the storage address. MSAL's
/// token cache is persisted separately in secrets.dat, encrypted for the current Windows account.</summary>
public interface ICloudTokenProvider
{
    Task<string> GetTokenAsync(CancellationToken cancellationToken);

    /// <summary>Gets a token again after the library rejected the last one, allowing a provider to bypass a stale cache.</summary>
    Task<string> GetTokenAsync(CancellationToken cancellationToken, bool forceRefresh) =>
        GetTokenAsync(cancellationToken);

    /// <summary>A token only when one is ready without showing anything, or null when the person would have to sign in. For work
    /// nobody asked for, like keeping a screen up to date: it never opens a sign-in window by itself.</summary>
    Task<string?> GetTokenQuietlyAsync(CancellationToken cancellationToken);

    /// <summary>The quiet version of the same retry after the library rejected a token.</summary>
    Task<string?> GetTokenQuietlyAsync(CancellationToken cancellationToken, bool forceRefresh) =>
        GetTokenQuietlyAsync(cancellationToken);
}

/// <summary>Looks at what the library holds without ever asking the person to sign in, so a screen can keep itself up to date.
/// The real one is <see cref="CloudLibraryClient"/>.</summary>
public interface ICloudLibraryLister
{
    /// <exception cref="CloudLibraryException">Of kind <see cref="CloudProblemKind.SignInRequired"/> when that needs a visible sign-in.</exception>
    Task<CloudLibraryListing> ListQuietlyAsync(CancellationToken cancellationToken);
}

/// <summary>The sign-in the library screens show and start. The real one is <see cref="MsalCloudSignIn"/>.</summary>
public interface ICloudSignIn : INotifyChanged
{
    /// <summary>Who is signed in, or null when nobody is.</summary>
    string? SignedInAs { get; }

    /// <summary>Opens the Microsoft sign-in in the person's browser, and finishes when they are signed in.</summary>
    Task SignInAsync(CancellationToken cancellationToken);
}

/// <summary>What the library's file view needs from the sync: what it is doing, which library files are also on this PC, and the
/// clean-up of the library's videos. The real one is <see cref="CloudSyncService"/>.</summary>
public interface ICloudLibrarySync : INotifyChanged
{
    CloudSyncStatus Status { get; }

    /// <summary>What is running that holds sending and bringing files back, in plain words, or null when they can go ahead. It is
    /// worked out each time it is asked.</summary>
    string? WaitingFor { get; }

    /// <summary>The library files that are also on this PC: a file that was sent from here or brought back here, and still is
    /// there, unchanged.</summary>
    IReadOnlySet<string> AssetsOnThisPc();

    Task<bool> ResyncVideosAsync(CancellationToken cancellationToken);

    /// <summary>Removes these videos from the library. A finished video that is no longer on this PC is left alone unless
    /// <paramref name="includeOnlyInLibrary"/> says the person agreed to lose it, because nothing could bring it back.</summary>
    Task<bool> ClearVideosAsync(IReadOnlyCollection<CloudAsset> assets, bool includeOnlyInLibrary, CancellationToken cancellationToken);

    /// <summary>Removes these videos the same way, then sends the recordings and clips on this PC again.</summary>
    Task<bool> ClearAndResyncVideosAsync(IReadOnlyCollection<CloudAsset> assets, bool includeOnlyInLibrary, CancellationToken cancellationToken);

    /// <summary>Stops whatever is running, whichever screen started it. Nothing happens when nothing is running.</summary>
    void Stop();
}

/// <summary>The calls the upload and download code makes to the library service. The real one is <see cref="CloudLibraryClient"/>.</summary>
public interface ICloudLibraryApi
{
    Task<CloudLibraryListing> ListAsync(CancellationToken cancellationToken);

    Task<StartUploadResponse> StartUploadAsync(StartUploadRequest request, CancellationToken cancellationToken);

    Task<TransferGrant> RefreshUploadGrantAsync(string assetId, CancellationToken cancellationToken);

    Task<CloudAsset> CompleteUploadAsync(string assetId, CancellationToken cancellationToken);

    Task<TransferGrant> DownloadGrantAsync(string assetId, CancellationToken cancellationToken);

    Task DeleteAsync(string assetId, CancellationToken cancellationToken);
}

/// <summary>Finds the locked settings copies in the library, which the ordinary listing leaves out. The real one is
/// <see cref="CloudLibraryClient"/>.</summary>
public interface ICloudSettingsLibrary
{
    /// <exception cref="CloudLibraryException">Of kind <see cref="CloudProblemKind.NotReady"/> when the library is too old to keep them.</exception>
    Task<IReadOnlyList<CloudAsset>> ListSettingsAsync(CancellationToken cancellationToken);
}

/// <summary>Writes blocks to one signed address. The real one talks to Azure; tests use a fake.</summary>
public interface IBlockTransport
{
    /// <summary>Blocks already sent and not yet committed, by ID, with their sizes.</summary>
    Task<IReadOnlyDictionary<string, long>> StagedAsync(Uri address, CancellationToken cancellationToken);

    Task StageAsync(Uri address, string blockId, ReadOnlyMemory<byte> data, CancellationToken cancellationToken);

    Task CommitAsync(Uri address, IReadOnlyList<string> blockIds, string mimeType, CancellationToken cancellationToken);
}
