namespace StreamStudio.CloudLibrary;

/// <summary>The few file types StreamStudio uploads, so those copies open on any device: video is MP4, sound is MP3, and
/// pictures are PNG, JPEG or GIF. The app converts other files before sending, and the service refuses anything else. The one
/// exception is <see cref="SettingsBackup"/>: Stream Studio's own password-locked settings, which only Stream Studio opens.</summary>
public static class CloudFileFormats
{
    public const string Mp4 = "video/mp4";
    public const string Mp3 = "audio/mpeg";
    public const string Png = "image/png";
    public const string Jpeg = "image/jpeg";
    public const string Gif = "image/gif";
    public const string SettingsBackup = "application/vnd.streamstudio.settings";
    public const string SettingsBackupExtension = ".ssbackup";

    // Extensions of files the app may meet on this PC. A name ending in one of these has it replaced, not added to.
    private static readonly HashSet<string> MediaExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".webm", ".mp3", ".wav", ".ogg", ".png", ".jpg", ".jpeg", ".gif", ".webp"
    };

    public static bool IsAllowed(CloudAssetKind kind, string? mimeType) => kind switch
    {
        CloudAssetKind.Video => mimeType == Mp4,
        CloudAssetKind.Audio => mimeType == Mp3,
        CloudAssetKind.Image => mimeType is Png or Jpeg or Gif,
        CloudAssetKind.File => mimeType == SettingsBackup,
        _ => false
    };

    /// <summary>The type a file extension (with or without its dot) stands for, or null when the library doesn't keep that type.</summary>
    public static string? MimeForExtension(string? extension) => extension?.TrimStart('.').ToLowerInvariant() switch
    {
        "mp4" => Mp4,
        "mp3" => Mp3,
        "png" => Png,
        "jpg" or "jpeg" => Jpeg,
        "gif" => Gif,
        "ssbackup" => SettingsBackup,
        _ => null
    };

    /// <summary>The extension (with its dot) a kept type is stored under, or null for any other type.</summary>
    public static string? ExtensionFor(string? mimeType) => mimeType switch
    {
        Mp4 => ".mp4",
        Mp3 => ".mp3",
        Png => ".png",
        Jpeg => ".jpg",
        Gif => ".gif",
        SettingsBackup => SettingsBackupExtension,
        _ => null
    };

    /// <summary>Whether the name ends with an extension that belongs to <paramref name="mimeType"/> (.jpg and .jpeg both belong to JPEG).</summary>
    public static bool NameMatches(string? name, string? mimeType) =>
        mimeType is not null && MimeForExtension(Path.GetExtension(name)) == mimeType;

    /// <summary>
    /// The file's name with the extension its type needs: "Fight night.wav" becomes "Fight night.mp3", and a JPEG keeps
    /// its own ".jpg" or ".jpeg". The name is cut short when it would be longer than the library allows.
    /// </summary>
    public static string NameFor(string fileName, string mimeType)
    {
        var extension = Path.GetExtension(fileName);
        var wanted = NameMatches(fileName, mimeType) ? extension.ToLowerInvariant() : ExtensionFor(mimeType) ?? "";
        var stem = MediaExtensions.Contains(extension) ? Path.GetFileNameWithoutExtension(fileName) : fileName;

        var room = CloudLibraryRules.MaxNameLength - wanted.Length;
        if (stem.Length > room)
        {
            var length = char.IsHighSurrogate(stem[room - 1]) ? room - 1 : room;
            stem = stem[..length];
        }

        stem = stem.Trim();
        return (stem.Length == 0 ? "file" : stem) + wanted;
    }
}
