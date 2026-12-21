using System.IO;
using System.IO.Compression;
using System.Text.Json;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Studio;

namespace StreamStudio.App.Recording;

internal sealed record ReelForgeSoundboardSound(string Name, string Path);

internal sealed record ReelForgeSoundboardBatch(
    IReadOnlyList<ReelForgeSoundboardSound> Sounds,
    int Skipped,
    string? TemporaryDirectory = null);

internal sealed class ReelForgeSoundboardProblem(string message) : Exception(message);

/// <summary>
/// The two local soundboard sources ReelForge knows about: Stream Studio's current board and Soundboard's portable
/// backup. Desktop, web and mobile Soundboard builds all use the same backup format.
/// </summary>
internal static class ReelForgeSoundboardImport
{
    private const string Format = "soundboard-backup";
    private const int Version = 1;
    private const long MaxBackupBytes = 500 * 1024 * 1024;
    private const long MaxManifestBytes = 8 * 1024 * 1024;
    private const long MaxSoundBytes = 20 * 1024 * 1024;
    private const int MaxEntries = 10_000;
    private const int MaxSounds = 5_000;
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3",
        ".wav",
        ".ogg",
        ".m4a",
    };

    public static ReelForgeSoundboardBatch FromStreamStudio(StudioState? state, string mediaDirectory, string? temporaryDirectory = null, string? ffmpeg = null)
    {
        var snapshot = SoundboardSoundFiles.Read(state, mediaDirectory, temporaryDirectory, ffmpeg);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sounds = snapshot.Files
            .Where(sound => seen.Add(sound.Path))
            .Select(sound => new ReelForgeSoundboardSound(RecordingNames.Sanitize(sound.Name), sound.Path))
            .ToArray();
        return new ReelForgeSoundboardBatch(sounds, snapshot.Unreadable, snapshot.TemporaryDirectory ?? (temporaryDirectory is not null && Directory.Exists(temporaryDirectory) ? temporaryDirectory : null));
    }

    public static async Task<ReelForgeSoundboardBatch> FromBackupAsync(string backupPath, string temporaryDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(temporaryDirectory);

        try
        {
            var file = new FileInfo(backupPath);
            if (!file.Exists)
            {
                throw new ReelForgeSoundboardProblem("That Soundboard backup can't be found. Choose it again.");
            }
            if (file.Length > MaxBackupBytes)
            {
                throw new ReelForgeSoundboardProblem("That Soundboard backup is too big (the limit is 500 MB).");
            }

            Directory.CreateDirectory(temporaryDirectory);
            await using var input = new FileStream(backupPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, useAsync: true);
            using var archive = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: false);
            if (archive.Entries.Count > MaxEntries)
            {
                throw new ReelForgeSoundboardProblem("That Soundboard backup has too many files to open safely.");
            }

            var byName = archive.Entries
                .Where(entry => entry.FullName.Length > 0 && !IsJunk(EntryKey(entry.FullName)))
                .GroupBy(entry => EntryKey(entry.FullName), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var manifestEntry = byName
                .Where(pair =>
                {
                    var parts = pair.Key.Split('/');
                    return parts.Length is > 0 and <= 2
                           && string.Equals(parts[^1], "boards.json", StringComparison.Ordinal);
                })
                .OrderBy(pair => pair.Key.Split('/').Length)
                .ThenBy(pair => pair.Key, StringComparer.Ordinal)
                .FirstOrDefault();
            if (manifestEntry.Key is null)
            {
                throw new ReelForgeSoundboardProblem("Choose a backup ZIP made by the Soundboard app.");
            }
            if (manifestEntry.Value.Length > MaxManifestBytes)
            {
                throw new ReelForgeSoundboardProblem("That Soundboard backup couldn't be read. Make a new backup and try again.");
            }

            var slash = manifestEntry.Key.LastIndexOf('/');
            var folder = slash < 0 ? string.Empty : manifestEntry.Key[..(slash + 1)];
            var manifest = await ReadManifestAsync(manifestEntry.Value);
            var sounds = new List<ReelForgeSoundboardSound>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            long total = 0;
            foreach (var reference in manifest.Sounds)
            {
                if (!seen.Add(reference.Reference))
                {
                    continue;
                }

                var entryKey = folder + reference.Reference;
                if (!byName.TryGetValue(entryKey, out var entry)
                    || entry.Length == 0
                    || entry.Length > MaxSoundBytes
                    || !AudioExtensions.Contains(Path.GetExtension(reference.Reference)))
                {
                    manifest.Skipped++;
                    continue;
                }

                total += entry.Length;
                if (total > MaxBackupBytes)
                {
                    throw new ReelForgeSoundboardProblem("That Soundboard backup is too big to unpack.");
                }

                var output = Path.Combine(temporaryDirectory, $"sound-{sounds.Count + 1:D4}{Path.GetExtension(reference.Reference).ToLowerInvariant()}");
                await CopyEntryAsync(entry, output, MaxSoundBytes);
                sounds.Add(new ReelForgeSoundboardSound(reference.Name, output));
            }

            return new ReelForgeSoundboardBatch(sounds, manifest.Skipped, temporaryDirectory);
        }
        catch (ReelForgeSoundboardProblem)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException
            or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            throw new ReelForgeSoundboardProblem("That Soundboard backup couldn't be read. Make a new backup and try again.");
        }
    }

    private static async Task<BackupManifest> ReadManifestAsync(ZipArchiveEntry entry)
    {
        var bytes = await ReadEntryAsync(entry, MaxManifestBytes);
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("format", out var format)
                || format.ValueKind != JsonValueKind.String
                || !string.Equals(format.GetString(), Format, StringComparison.Ordinal))
            {
                throw new ReelForgeSoundboardProblem("Choose a backup ZIP made by the Soundboard app.");
            }

            if (!root.TryGetProperty("version", out var version)
                || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt32(out var number))
            {
                throw new ReelForgeSoundboardProblem("That Soundboard backup couldn't be read. Make a new backup and try again.");
            }
            if (number > Version)
            {
                throw new ReelForgeSoundboardProblem("That Soundboard backup came from a newer app. Update Stream Studio and try again.");
            }
            if (number < 1)
            {
                throw new ReelForgeSoundboardProblem("That Soundboard backup couldn't be read. Make a new backup and try again.");
            }

            var result = new BackupManifest();
            if (!root.TryGetProperty("boards", out var boards) || boards.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (var board in boards.EnumerateArray())
            {
                if (board.ValueKind != JsonValueKind.Object
                    || !board.TryGetProperty("sounds", out var boardSounds)
                    || boardSounds.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var sound in boardSounds.EnumerateArray())
                {
                    if (result.Sounds.Count + result.Skipped >= MaxSounds)
                    {
                        throw new ReelForgeSoundboardProblem("That Soundboard backup has too many sounds to open safely.");
                    }

                    var reference = ReadReference(sound);
                    if (reference is null)
                    {
                        result.Skipped++;
                        continue;
                    }

                    var rawName = sound.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
                        ? name.GetString()
                        : null;
                    result.Sounds.Add(new BackupSound(RecordingNames.Sanitize(rawName), reference));
                }
            }

            return result;
        }
        catch (JsonException)
        {
            throw new ReelForgeSoundboardProblem("That Soundboard backup couldn't be read. Make a new backup and try again.");
        }
    }

    private static string? ReadReference(JsonElement sound)
    {
        if (sound.ValueKind != JsonValueKind.Object
            || !sound.TryGetProperty("file", out var file)
            || file.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var reference = file.GetString();
        if (string.IsNullOrWhiteSpace(reference) || reference.Length > 500)
        {
            return null;
        }

        var key = EntryKey(reference);
        var parts = key.Split('/');
        if (parts.Length < 2
            || !string.Equals(parts[0], "sounds", StringComparison.Ordinal)
            || parts.Any(part => part.Length == 0 || part is "." or "..")
            || !AudioExtensions.Contains(Path.GetExtension(key)))
        {
            return null;
        }

        return key;
    }

    private static async Task<byte[]> ReadEntryAsync(ZipArchiveEntry entry, long limit)
    {
        if (entry.Length > limit)
        {
            throw new ReelForgeSoundboardProblem("That Soundboard backup has a file that is too big to open safely.");
        }
        await using var input = entry.Open();
        using var output = new MemoryStream(entry.Length <= int.MaxValue ? (int)entry.Length : 0);
        var buffer = new byte[64 * 1024];
        var total = 0L;
        while (true)
        {
            var read = await input.ReadAsync(buffer);
            if (read == 0)
            {
                break;
            }
            total += read;
            if (total > limit)
            {
                throw new ReelForgeSoundboardProblem("That Soundboard backup has a file that is too big to open safely.");
            }
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }

    private static async Task CopyEntryAsync(ZipArchiveEntry entry, string destination, long limit)
    {
        if (entry.Length > limit)
        {
            throw new ReelForgeSoundboardProblem("That Soundboard backup has a sound that is too big to open safely.");
        }
        await using var input = entry.Open();
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, useAsync: true);
        var buffer = new byte[64 * 1024];
        var total = 0L;
        while (true)
        {
            var read = await input.ReadAsync(buffer);
            if (read == 0)
            {
                break;
            }
            total += read;
            if (total > limit)
            {
                throw new ReelForgeSoundboardProblem("That Soundboard backup has a sound that is too big to open safely.");
            }
            await output.WriteAsync(buffer.AsMemory(0, read));
        }
    }

    private static string EntryKey(string name)
    {
        var key = name.Replace('\\', '/');
        while (key.StartsWith("./", StringComparison.Ordinal))
        {
            key = key[2..];
        }
        return key.Normalize().ToLowerInvariant();
    }

    private static bool IsJunk(string key) =>
        key.EndsWith('/')
        || key.StartsWith("__macosx/", StringComparison.Ordinal)
        || key.Split('/').Any(part =>
            part is ".ds_store" or "thumbs.db" or "desktop.ini"
            || part.StartsWith("._", StringComparison.Ordinal));

    private sealed class BackupManifest
    {
        public List<BackupSound> Sounds { get; } = [];
        public int Skipped { get; set; }
    }

    private sealed record BackupSound(string Name, string Reference);
}
