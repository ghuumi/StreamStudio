using System.Text.RegularExpressions;

namespace StreamStudio.CloudLibrary;

/// <summary>The limits and checks both sides apply, so a bad request is refused before any byte moves.</summary>
public static partial class CloudLibraryRules
{
    public const long LimitBytes = 1024L * 1024 * 1024 * 1024;

    /// <summary>One file can't be bigger than this, so a single upload can't use the whole library.</summary>
    public const long MaxAssetBytes = 64L * 1024 * 1024 * 1024;

    public const int MaxNameLength = 200;

    public const int MaxAssets = 20_000;

    /// <summary>A block is 8 MiB, so the largest file (64 GiB) needs 8,192 blocks, well under Azure's 50,000.</summary>
    public const int BlockBytes = 8 * 1024 * 1024;

    public static readonly TimeSpan GrantLifetime = TimeSpan.FromHours(1);

    public static readonly TimeSpan ReservationLifetime = TimeSpan.FromDays(2);

    public static bool IsAssetId(string? value) => value is { Length: > 0 and <= 64 } && AssetIdPattern().IsMatch(value);

    public static bool IsSha256(string? value) => value is { Length: 64 } && Sha256Pattern().IsMatch(value);

    /// <summary>A problem with the request, in plain words, or null when it is acceptable.</summary>
    public static string? Check(StartUploadRequest? request)
    {
        if (request is null) return "The upload request is missing.";
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > MaxNameLength
            || request.Name.Any(char.IsControl))
            return "The file name isn't usable.";
        if (request.Bytes is < 1 or > MaxAssetBytes) return "The file is empty or too large.";
        if (!IsSha256(request.Sha256)) return "The file's checksum is missing.";
        if (!Enum.IsDefined(request.Kind) || !Enum.IsDefined(request.Role)) return "The kind of file isn't supported.";
        if (!RoleMatchesKind(request.Role, request.Kind)) return "The file's use doesn't match its kind.";
        if (!MimeAllowed(request.Kind, request.MimeType)) return "That file format isn't supported.";
        if (!CloudFileFormats.NameMatches(request.Name, request.MimeType)) return "The file name doesn't match its format.";
        return null;
    }

    public static bool RoleMatchesKind(CloudAssetRole role, CloudAssetKind kind) => role switch
    {
        CloudAssetRole.Recording or CloudAssetRole.Clip or CloudAssetRole.Export or CloudAssetRole.Reel => kind == CloudAssetKind.Video,
        CloudAssetRole.Sound => kind == CloudAssetKind.Audio,
        CloudAssetRole.Artwork => kind is CloudAssetKind.Image or CloudAssetKind.Video,
        CloudAssetRole.Settings => kind == CloudAssetKind.File,
        _ => false
    };

    /// <summary>Only <see cref="CloudFileFormats"/>: MP4 video, MP3 sound, PNG, JPEG or GIF pictures, and Stream Studio's own locked
    /// settings copies. Nothing executable or scriptable.</summary>
    public static bool MimeAllowed(CloudAssetKind kind, string? mimeType) => CloudFileFormats.IsAllowed(kind, mimeType);

    /// <summary>The first layout, which named every object "v1" with no extension. Files sent before the library kept to
    /// <see cref="CloudFileFormats"/> still use it.</summary>
    public const int ExtensionlessVersion = 1;

    /// <summary>The object name inside the private container, in the first layout. See <see cref="BlobName(CloudAsset)"/> for any file.</summary>
    public static string BlobName(string assetId, int version) => $"assets/{assetId}/v{version}";

    /// <summary>
    /// The object name inside the private container: the asset ID, the layout version and the extension of its format, so
    /// the storage itself shows ".mp4" or ".mp3". It is built from the ID and the type alone, never from a file name.
    /// </summary>
    public static string BlobName(CloudAsset asset) => asset.AssetVersion <= ExtensionlessVersion
        ? BlobName(asset.AssetId, asset.AssetVersion)
        : BlobName(asset.AssetId, asset.AssetVersion) + CloudFileFormats.ExtensionFor(asset.MimeType);

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]*$")]
    private static partial Regex AssetIdPattern();

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256Pattern();
}
