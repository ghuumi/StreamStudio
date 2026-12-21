using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using StreamStudio.Core.CloudLibrary;
using StreamStudio.Core.Common;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Storage;
using StreamStudio.Engine.Contracts.Secrets;

namespace StreamStudio.Core.SettingsTransfer;

/// <summary>Which PC a settings copy came from and when. It travels inside the locked copy.</summary>
public sealed record SettingsManifest
{
    public const int CurrentFormat = 1;

    public int Format { get; init; } = CurrentFormat;

    public required string PcName { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public string? AppVersion { get; init; }
}

/// <summary>
/// What a settings copy holds and how it's made portable. The copy is a zip with the manifest, the secrets (stream keys and
/// sign-ins, in plain text because the whole zip is locked with the password) and the files below, all relative to the roaming
/// folder. Paths that point into this PC's folders are written with a placeholder and turned back into the other PC's folders
/// when the copy is opened there. Private scene links, which Windows locks to one PC, are unlocked for the copy and locked
/// again for the PC that opens it.
/// </summary>
internal static class SettingsPackage
{
    public const string ManifestEntry = "manifest.json";
    public const string SecretsEntry = "secrets.json";
    public const string FilesPrefix = "files/";
    public const string SettingsFile = "settings.json";
    public const string ScenesFile = "engine/scenes.json";

    /// <summary>Single files that are copied, relative to the roaming folder.</summary>
    public static readonly string[] Files =
    [
        SettingsFile, "studio.json", "shallot.json", "layouts.json", "face-looks.json", ScenesFile, "engine/engine-settings.json",
    ];

    /// <summary>Folders copied with everything in them: media, My recordings and the pictures used in scenes.</summary>
    public static readonly string[] Folders = ["media", "recordings", "obs-pictures"];

    /// <summary>Not copied, and moved out of the way when settings are brought in: they describe this PC's own history with the
    /// scenes (what came from OBS here, the last undo), which wouldn't match the scenes that arrive.</summary>
    public static readonly string[] SetAside = ["engine/import-ledger.json", "engine/import-last-undo.json", "engine/import-report.json"];

    /// <summary>Deleted recordings waiting to be emptied stay on this PC.</summary>
    private static readonly string[] SkippedFolders = ["recordings/trash"];

    private static readonly HashSet<string> PortableJson = new(Files.Append("recordings/library.json"), StringComparer.OrdinalIgnoreCase);

    /// <summary>Secrets that belong to this PC and stay here: the cloud library sign-in (the other PC signs in itself), the copy of
    /// this PC's own OBS stream settings, and the private publish key this PC's streaming tools use (each PC makes its own).</summary>
    public static readonly string[] SecretsKeptHere = [MsalCloudTokenCache.SecretName, SecretNames.ObsBackup, SecretNames.PublishKey];

    /// <summary>Settings that describe this PC rather than her choices: where windows sit, its devices and programs, and whether
    /// Windows opens Stream Studio. The PC that receives a copy keeps its own.</summary>
    internal static readonly string[][] ThisPcSettings =
    [
        ["window"], ["startWithWindows"], ["obs", "obsPath"], ["tools", "customFfmpegPath"], ["recorder", "microphoneId"],
        ["recorder", "speakersId"], ["relay", "allowLanIngest"], ["relay", "lanPublisherAddress"], ["chatWindow", "placement"],
        ["soundboardWindow", "placement"], ["cameraWindow", "placement"],
    ];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>Every file that goes in the copy that exists now, relative to the roaming folder with '/' between folders.</summary>
    public static IEnumerable<string> FilesToCopy(AppPaths paths)
    {
        foreach (var relative in Files)
        {
            if (File.Exists(Full(paths.RoamingRoot, relative))) yield return relative;
        }

        foreach (var folder in Folders)
        {
            var root = Full(paths.RoamingRoot, folder);
            if (!Directory.Exists(root)) continue;
            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(paths.RoamingRoot, file).Replace('\\', '/');
                if (IsAllowed(relative) && !relative.EndsWith(AtomicFile.TemporarySuffix, StringComparison.OrdinalIgnoreCase)) yield return relative;
            }
        }
    }

    /// <summary>Writes the copy's zip into <paramref name="output"/>, which needn't be seekable.</summary>
    /// <param name="progress">Bytes of this PC's files read so far.</param>
    public static void Write(Stream output, AppPaths paths, SettingsManifest manifest, IReadOnlyDictionary<string, string> secrets,
        IProgress<long>? progress, CancellationToken cancellationToken)
    {
        var roots = SettingsPathRoots.For(paths);
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        WriteEntry(zip, ManifestEntry, JsonSerializer.SerializeToUtf8Bytes(manifest, Json));
        WriteEntry(zip, SecretsEntry, JsonSerializer.SerializeToUtf8Bytes(
            secrets.Where(s => !SecretsKeptHere.Contains(s.Key)).ToDictionary(s => s.Key, s => s.Value, StringComparer.Ordinal), Json));

        long done = 0;
        var buffer = new byte[81920];
        foreach (var relative in FilesToCopy(paths))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var full = Full(paths.RoamingRoot, relative);
            FileStream source;
            try
            {
                source = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 81920, FileOptions.SequentialScan);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                // Deleted (a sticker cleaned up, say) since the list was made: there's nothing of it to keep.
                continue;
            }

            using (source)
            {
                if (PortableJson.Contains(relative))
                {
                    using var text = new MemoryStream();
                    source.CopyTo(text);
                    WriteEntry(zip, FilesPrefix + relative, Portable(relative, text.ToArray(), roots));
                    done += text.Length;
                    progress?.Report(done);
                    continue;
                }

                var entry = zip.CreateEntry(FilesPrefix + relative, CompressionLevel.NoCompression);
                entry.LastWriteTime = File.GetLastWriteTime(full);
                using var target = entry.Open();
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    target.Write(buffer, 0, read);
                    done += read;
                    progress?.Report(done);
                }
            }
        }
    }

    /// <summary>Unpacks a copy's zip into <paramref name="staging"/>, ready for <see cref="PendingSettingsRestore"/> to swap in when
    /// Stream Studio next opens. The secrets are locked for this Windows account straight away; nothing is left readable on disk.</summary>
    /// <exception cref="InvalidDataException">It isn't a settings copy this version understands.</exception>
    public static SettingsManifest Stage(string zipPath, AppPaths paths, string staging, CancellationToken cancellationToken)
    {
        using var file = File.OpenRead(zipPath);
        return Stage(file, paths, staging, cancellationToken);
    }

    /// <inheritdoc cref="Stage(string, AppPaths, string, CancellationToken)"/>
    public static SettingsManifest Stage(Stream zipStream, AppPaths paths, string staging, CancellationToken cancellationToken)
    {
        var roots = SettingsPathRoots.For(paths);
        SafeFile.TryDeleteFolder(staging, recursive: true);
        var files = Path.Combine(staging, PendingSettingsRestore.FilesFolder);
        Directory.CreateDirectory(files);

        using var zip = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true);
        var manifest = ReadJson<SettingsManifest>(zip, ManifestEntry)
            ?? throw new InvalidDataException("The copy has no description.");
        if (manifest.Format != SettingsManifest.CurrentFormat)
            throw new InvalidDataException("The copy was made by a newer Stream Studio.");

        foreach (var entry in zip.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!entry.FullName.StartsWith(FilesPrefix, StringComparison.Ordinal) || entry.FullName.EndsWith('/')) continue;
            var relative = entry.FullName[FilesPrefix.Length..];
            if (!IsAllowed(relative)) throw new InvalidDataException("The copy holds a file Stream Studio doesn't bring over.");
            var target = Full(files, relative);
            if (!PathGuard.IsUnder(target, files)) throw new InvalidDataException("The copy holds a file outside its folders.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);

            if (PortableJson.Contains(relative))
            {
                using var source = entry.Open();
                using var text = new MemoryStream();
                source.CopyTo(text);
                File.WriteAllBytes(target, Local(relative, text.ToArray(), roots));
            }
            else
            {
                entry.ExtractToFile(target, overwrite: true);
            }
        }

        var secrets = ReadJson<Dictionary<string, string>>(zip, SecretsEntry) ?? [];
        foreach (var name in SecretsKeptHere) secrets.Remove(name);
        File.WriteAllBytes(Path.Combine(staging, PendingSettingsRestore.SecretsFile), SecretStore.Protect(secrets));

        // Written last: until it's there, the folder is ignored and thrown away.
        File.WriteAllBytes(Path.Combine(staging, PendingSettingsRestore.ReadyFile), JsonSerializer.SerializeToUtf8Bytes(manifest, Json));
        return manifest;
    }

    /// <summary>The received settings.json with this PC's own entries (see <see cref="ThisPcSettings"/>) put back. One this PC
    /// never had is left out, so Stream Studio uses its usual starting value.</summary>
    internal static string KeepThisPcSettings(string incoming, string? current)
    {
        if (JsonNode.Parse(incoming) is not JsonObject received) return incoming;
        JsonObject? mine = null;
        try
        {
            mine = current is null ? null : JsonNode.Parse(current) as JsonObject;
        }
        catch (JsonException)
        {
            // This PC's settings were damaged: there's nothing of its own to keep.
        }

        foreach (var path in ThisPcSettings)
        {
            var value = Find(mine, path);
            var parent = path.Length == 1 ? received : Find(received, path[..^1]) as JsonObject;
            if (parent is null) continue;
            if (value is null) parent.Remove(path[^1]);
            else parent[path[^1]] = value.DeepClone();
        }

        return received.ToJsonString(Json);
    }

    internal static bool IsAllowed(string relative)
    {
        if (relative.Length == 0 || relative.Contains('\\') || relative.Contains(':') || relative.StartsWith('/')
            || relative.Split('/').Any(part => part is "" or "." or ".."))
            return false;
        if (Files.Contains(relative, StringComparer.OrdinalIgnoreCase)) return true;
        return Folders.Any(folder => relative.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase))
            && !SkippedFolders.Any(skip => relative.StartsWith(skip + "/", StringComparison.OrdinalIgnoreCase));
    }

    internal static string Full(string root, string relative) => Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));

    private static byte[] Portable(string relative, byte[] text, SettingsPathRoots roots)
    {
        var node = ParseOrNull(text);
        if (node is null) return text;
        if (string.Equals(relative, ScenesFile, StringComparison.OrdinalIgnoreCase) && node is JsonObject scenes)
        {
            WebAddressSecrets.RevealCollection(scenes);
            ForgetUnlockedLinks(scenes);
        }

        SettingsPathRoots.Rewrite(node, roots.Portable);
        return JsonSerializer.SerializeToUtf8Bytes(node, Json);
    }

    private static byte[] Local(string relative, byte[] text, SettingsPathRoots roots)
    {
        var node = ParseOrNull(text);
        if (node is null) return text;
        SettingsPathRoots.Rewrite(node, roots.Local);
        if (string.Equals(relative, ScenesFile, StringComparison.OrdinalIgnoreCase) && node is JsonObject scenes)
            WebAddressSecrets.ProtectCollection(scenes);
        return JsonSerializer.SerializeToUtf8Bytes(node, Json);
    }

    // A link that was unlocked now travels as itself, so its old lock (which only opens on this PC) is dropped; the other PC locks
    // it again for itself. One that couldn't be unlocked here keeps its note, and asks to be pasted again there too.
    private static void ForgetUnlockedLinks(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["ss_secret_url"] is not null && obj["url"]?.GetValueKind() == JsonValueKind.String
                    && obj["url"]!.GetValue<string>().Length > 0 && obj["ss_url_error"] is null)
                    obj.Remove("ss_secret_url");
                foreach (var (_, child) in obj.ToList()) ForgetUnlockedLinks(child);
                break;
            case JsonArray array:
                foreach (var child in array) ForgetUnlockedLinks(child);
                break;
        }
    }

    private static JsonNode? ParseOrNull(byte[] text)
    {
        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            // Copied as it is: Stream Studio's own damaged-file handling deals with it on the other PC, as it would here.
            return null;
        }
    }

    private static JsonNode? Find(JsonNode? node, IEnumerable<string> path)
    {
        foreach (var name in path)
        {
            if (node is not JsonObject obj || !obj.TryGetPropertyValue(name, out node)) return null;
        }

        return node;
    }

    private static void WriteEntry(ZipArchive zip, string name, byte[] bytes)
    {
        using var stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
        stream.Write(bytes);
    }

    private static T? ReadJson<T>(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name);
        if (entry is null) return default;
        using var stream = entry.Open();
        try
        {
            return JsonSerializer.Deserialize<T>(stream, Json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("The copy's " + name + " couldn't be read.", ex);
        }
    }
}

/// <summary>This PC's folders, and the placeholders a settings copy uses for them so their paths work on another PC whose
/// Windows account (and so folder) has a different name.</summary>
internal sealed class SettingsPathRoots
{
    private readonly (string Root, string Token)[] _roots;

    private SettingsPathRoots((string Root, string Token)[] roots) =>
        _roots = roots.Select(r => (Path.TrimEndingDirectorySeparator(Path.GetFullPath(r.Root)), r.Token))
            .OrderByDescending(r => r.Item1.Length).ToArray();

    public static SettingsPathRoots For(AppPaths paths) => new(
    [
        (paths.RoamingRoot, "%STREAMSTUDIO_ROAMING%"),
        (paths.LocalRoot, "%STREAMSTUDIO_LOCAL%"),
        (paths.StreamRecordingsDir, "%STREAMSTUDIO_VIDEOS%"),
        (paths.EmotesDir, "%STREAMSTUDIO_EMOTES%"),
    ]);

    /// <summary>The value with this PC's folder swapped for its placeholder. Paths written with '/' (as OBS does) work too.</summary>
    public string Portable(string value)
    {
        var normalized = value.Replace('/', '\\');
        foreach (var (root, token) in _roots)
        {
            if (normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                && (normalized.Length == root.Length || normalized[root.Length] == '\\'))
                return token + value[root.Length..];
        }

        return value;
    }

    /// <summary>The value with a placeholder swapped for this PC's folder, keeping the '/' or '\' the rest of the path uses.</summary>
    public string Local(string value)
    {
        foreach (var (root, token) in _roots)
        {
            if (!value.StartsWith(token, StringComparison.Ordinal)) continue;
            var rest = value[token.Length..];
            return (rest.Contains('/') && !rest.Contains('\\') ? root.Replace('\\', '/') : root) + rest;
        }

        return value;
    }

    /// <summary>Runs <paramref name="map"/> over every text value in the JSON, in place.</summary>
    public static void Rewrite(JsonNode? node, Func<string, string> map)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (name, child) in obj.ToList())
                {
                    if (IsText(child, out var text))
                    {
                        var mapped = map(text);
                        if (mapped != text) obj[name] = mapped;
                    }
                    else
                    {
                        Rewrite(child, map);
                    }
                }

                break;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    if (IsText(array[i], out var text))
                    {
                        var mapped = map(text);
                        if (mapped != text) array[i] = mapped;
                    }
                    else
                    {
                        Rewrite(array[i], map);
                    }
                }

                break;
        }
    }

    private static bool IsText(JsonNode? node, out string text)
    {
        text = "";
        if (node is not JsonValue value || value.GetValueKind() != JsonValueKind.String) return false;
        text = value.GetValue<string>();
        return true;
    }
}
