using System.Globalization;
using System.Text.Json;
using StreamStudio.Core.Common;
using StreamStudio.Core.Security;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.SettingsTransfer;

/// <summary>How the last bringing-over of settings went, for the Cloud library page to say once.</summary>
public sealed record SettingsRestoreResult(bool Succeeded, string PcName, DateTimeOffset CreatedAt, string? SafetyCopy);

/// <summary>
/// Swaps settings brought from another PC in for this PC's, when Stream Studio opens and before anything reads them. This PC's
/// files are moved to a dated folder in settings-backups first, so nothing is lost; if any step fails, everything is put back as
/// it was. This PC's own entries (window places, devices, programs) and its own secrets (see
/// <see cref="SettingsPackage.SecretsKeptHere"/>) are kept.
/// </summary>
public static class PendingSettingsRestore
{
    internal const string ReadyFile = "ready.json";
    internal const string FilesFolder = "files";
    internal const string SecretsFile = "secrets.dat";
    internal const int SafetyCopiesKept = 3;
    private const string SafetyCopyPrefix = "before-";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>True when settings are waiting to be swapped in the next time Stream Studio opens.</summary>
    public static bool IsWaiting(AppPaths paths) => File.Exists(Path.Combine(paths.SettingsRestoreDir, ReadyFile));

    /// <summary>Throws the waiting settings away, so this PC keeps its own.</summary>
    public static void Cancel(AppPaths paths) => SafeFile.TryDeleteFolder(paths.SettingsRestoreDir, recursive: true);

    /// <summary>Swaps waiting settings in. Runs once at startup, while no other copy of Stream Studio is open. Never throws: a
    /// failure is put right and written to <see cref="AppPaths.SettingsRestoreResultFile"/> for the page to say.</summary>
    public static SettingsRestoreResult? ApplyIfWaiting(AppPaths paths)
    {
        try
        {
            return ApplyIfWaiting(paths, DateTimeOffset.Now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The safety copy's folder couldn't be made, so nothing was moved. The settings stay waiting for the next start.
            return null;
        }
    }

    internal static SettingsRestoreResult? ApplyIfWaiting(AppPaths paths, DateTimeOffset now)
    {
        var staging = paths.SettingsRestoreDir;
        if (!Directory.Exists(staging)) return null;
        SettingsManifest? manifest = null;
        try
        {
            if (File.Exists(Path.Combine(staging, ReadyFile)))
                manifest = JsonSerializer.Deserialize<SettingsManifest>(File.ReadAllBytes(Path.Combine(staging, ReadyFile)), Json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
        }

        if (manifest is null)
        {
            // Left half-ready when Stream Studio closed while it was being prepared.
            Cancel(paths);
            return null;
        }

        var safety = SafetyCopyFolder(paths, now);
        var movedAside = new List<(string From, string To)>();
        var placed = new List<string>();
        SettingsRestoreResult result;
        try
        {
            var currentSettings = File.Exists(paths.SettingsFile) ? File.ReadAllText(paths.SettingsFile) : null;
            var currentSecrets = ReadSecrets(paths.SecretsFile);

            foreach (var relative in Replaced())
            {
                var from = SettingsPackage.Full(paths.RoamingRoot, relative);
                if (!File.Exists(from) && !Directory.Exists(from)) continue;
                var to = SettingsPackage.Full(safety, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                Move(from, to);
                movedAside.Add((from, to));
            }

            var files = Path.Combine(staging, FilesFolder);
            foreach (var relative in SettingsPackage.Files.Concat(SettingsPackage.Folders))
            {
                var from = SettingsPackage.Full(files, relative);
                if (!File.Exists(from) && !Directory.Exists(from)) continue;
                var to = SettingsPackage.Full(paths.RoamingRoot, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                Move(from, to);
                placed.Add(to);
            }

            if (File.Exists(paths.SettingsFile))
                AtomicFile.WriteText(paths.SettingsFile, SettingsPackage.KeepThisPcSettings(File.ReadAllText(paths.SettingsFile), currentSettings),
                    new System.Text.UTF8Encoding(false));

            var secrets = ReadSecrets(Path.Combine(staging, SecretsFile)) ?? [];
            foreach (var name in SettingsPackage.SecretsKeptHere)
            {
                secrets.Remove(name);
                if (currentSecrets?.TryGetValue(name, out var value) == true) secrets[name] = value;
            }

            placed.Add(paths.SecretsFile);
            AtomicFile.WriteDurably(paths.SecretsFile, SecretStore.Protect(secrets));
            result = new SettingsRestoreResult(true, manifest.PcName, manifest.CreatedAt, safety);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
            or System.Security.Cryptography.CryptographicException or NotSupportedException)
        {
            PutBack(placed, movedAside);
            result = new SettingsRestoreResult(false, manifest.PcName, manifest.CreatedAt, null);
        }

        Cancel(paths);
        if (!Directory.EnumerateFiles(safety, "*", SearchOption.AllDirectories).Any()) SafeFile.TryDeleteFolder(safety, recursive: true);
        PruneSafetyCopies(paths);
        TryWriteResult(paths, result);
        return result;
    }

    /// <summary>The last result, read once: it's removed so the page says it a single time.</summary>
    public static SettingsRestoreResult? TakeResult(AppPaths paths)
    {
        var path = paths.SettingsRestoreResultFile;
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<SettingsRestoreResult>(File.ReadAllBytes(path), Json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
        finally
        {
            SafeFile.TryDelete(path);
        }
    }

    // Everything a copy can replace, and the files beside them that would otherwise disagree with what arrives.
    private static IEnumerable<string> Replaced() =>
        SettingsPackage.Files
            .SelectMany(file => new[] { file, file + ".bak" })
            .Concat(SettingsPackage.Folders)
            .Concat(SettingsPackage.SetAside)
            .Append(SecretsFile);

    private static string SafetyCopyFolder(AppPaths paths, DateTimeOffset now)
    {
        var name = SafetyCopyPrefix + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var folder = Path.Combine(paths.SettingsSafetyCopiesDir, name);
        for (var i = 2; Directory.Exists(folder); i++) folder = Path.Combine(paths.SettingsSafetyCopiesDir, $"{name}-{i}");
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static void PruneSafetyCopies(AppPaths paths)
    {
        if (!Directory.Exists(paths.SettingsSafetyCopiesDir)) return;
        foreach (var old in Directory.EnumerateDirectories(paths.SettingsSafetyCopiesDir, SafetyCopyPrefix + "*")
            .OrderByDescending(Path.GetFileName, StringComparer.Ordinal).Skip(SafetyCopiesKept))
            SafeFile.TryDeleteFolder(old, recursive: true);
    }

    private static Dictionary<string, string>? ReadSecrets(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            return SecretStore.Unprotect(File.ReadAllBytes(path));
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or JsonException or NotSupportedException)
        {
            // Made for another Windows account: nothing in it can be kept.
            return null;
        }
    }

    private static void Move(string from, string to)
    {
        if (Directory.Exists(from)) Directory.Move(from, to);
        else File.Move(from, to);
    }

    private static void PutBack(List<string> placed, List<(string From, string To)> movedAside)
    {
        foreach (var path in placed)
        {
            if (Directory.Exists(path)) SafeFile.TryDeleteFolder(path, recursive: true);
            else SafeFile.TryDelete(path);
        }

        foreach (var (from, to) in Enumerable.Reverse(movedAside))
        {
            try
            {
                Move(to, from);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // It's still in the safety copy, which isn't deleted while it holds anything.
            }
        }
    }

    private static void TryWriteResult(AppPaths paths, SettingsRestoreResult result)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(paths.SettingsRestoreResultFile)!);
            File.WriteAllBytes(paths.SettingsRestoreResultFile, JsonSerializer.SerializeToUtf8Bytes(result, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
