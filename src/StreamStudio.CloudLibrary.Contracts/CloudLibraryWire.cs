using System.Text.Json;
using System.Text.Json.Serialization;

namespace StreamStudio.CloudLibrary;

/// <summary>The kind of file in the library. File is reserved for view-only entries from other apps.</summary>
public enum CloudAssetKind
{
    Video,
    Audio,
    Image,
    File
}

/// <summary>What the file is for. File is reserved for view-only entries from other apps. Settings is a password-locked copy of
/// Stream Studio's settings, only shown to clients that ask for it with <see cref="CloudLibraryCapabilities.Settings"/>.</summary>
public enum CloudAssetRole
{
    Recording,
    Clip,
    Sound,
    Artwork,
    Export,
    File,
    Reel,
    Settings
}

public enum CloudAssetState
{
    /// <summary>Reserved, with bytes still on their way.</summary>
    Pending,

    /// <summary>All bytes arrived and were checked.</summary>
    Committed
}

public sealed record StartUploadRequest
{
    public required CloudAssetKind Kind { get; init; }

    public required CloudAssetRole Role { get; init; }

    public required string Name { get; init; }

    public required string MimeType { get; init; }

    public required long Bytes { get; init; }

    /// <summary>Lowercase hex SHA-256 of the whole file.</summary>
    public required string Sha256 { get; init; }
}

/// <summary>Short-lived permission to write (or read) exactly one object. The address already carries the signature.</summary>
public sealed record TransferGrant
{
    public required string AssetId { get; init; }

    public required int AssetVersion { get; init; }

    public required string Url { get; init; }

    public required DateTimeOffset ExpiresAt { get; init; }
}

public sealed record CloudAsset
{
    /// <summary>A file owned by another app, shown here without allowing sync or cleanup to change it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ReadOnly { get; init; }

    public required string AssetId { get; init; }

    public required int AssetVersion { get; init; }

    public required CloudAssetKind Kind { get; init; }

    public required CloudAssetRole Role { get; init; }

    public required string Name { get; init; }

    public required string MimeType { get; init; }

    public required long Bytes { get; init; }

    public required string Sha256 { get; init; }

    public required CloudAssetState State { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}

public sealed record StartUploadResponse
{
    public required CloudAsset Asset { get; init; }

    /// <summary>Where to write the bytes. Null when the library already holds this exact file, so nothing needs sending.</summary>
    public required TransferGrant? Grant { get; init; }
}

public sealed record CloudLibraryListing
{
    public required IReadOnlyList<CloudAsset> Assets { get; init; }

    /// <summary>Bytes in finished assets plus bytes reserved by uploads in progress.</summary>
    public required long UsedBytes { get; init; }

    public required long LimitBytes { get; init; }
}

/// <summary>Which Microsoft sign-in a library expects, so an app given only the library address can connect. These are
/// IDs, not secrets, and the broker shares them with anyone who asks.</summary>
public sealed record CloudLibraryConnection
{
    public const int CurrentVersion = 1;

    public required int Version { get; init; }

    public required string TenantId { get; init; }

    public required string ClientId { get; init; }
}

/// <summary>The plain problem body every failed broker call returns. It never carries a token, a signed address or a path.</summary>
public sealed record CloudProblem
{
    public required CloudProblemKind Kind { get; init; }

    public required string Message { get; init; }
}

public enum CloudProblemKind
{
    SignInRequired,
    NotAllowed,
    Invalid,
    NotFound,
    OverLimit,
    NotReady,
    Busy,
    Unavailable
}

public static class CloudLibraryJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
}

public static class CloudLibraryCapabilities
{
    public const string HeaderName = "X-StreamStudio-Library-Capabilities";
    public const string Reels = "reels";

    /// <summary>Settings copies are listed and stored. Older clients reject the unknown role, so they never see them.</summary>
    public const string Settings = "settings";

    /// <summary>What an up-to-date library says it can do, in <see cref="HeaderName"/> on every answer.</summary>
    public const string Offered = Reels + ", " + Settings;

    public static bool SupportsReels(IEnumerable<string> values) => Supports(values, Reels);

    public static bool SupportsSettings(IEnumerable<string> values) => Supports(values, Settings);

    public static bool Supports(IEnumerable<string> values, string capability) =>
        values.SelectMany(value => value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Contains(capability, StringComparer.OrdinalIgnoreCase);
}
