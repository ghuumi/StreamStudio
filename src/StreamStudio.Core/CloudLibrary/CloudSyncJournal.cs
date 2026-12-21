using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using StreamStudio.CloudLibrary;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.CloudLibrary;

[JsonConverter(typeof(JsonStringEnumConverter<CloudSyncState>))]
public enum CloudSyncState
{
    /// <summary>Started but not finished. The next send carries on from here.</summary>
    Sending,

    /// <summary>Safely in the cloud library.</summary>
    Sent,

    /// <summary>The library turned it down, so it stays on this PC only. It is tried again only if the file changes or it is retried by hand.</summary>
    KeptHere
}

public sealed record CloudSyncEntry
{
    public required string Path { get; init; }
    public required long Bytes { get; init; }
    public required long ModifiedTicks { get; init; }
    public required CloudSyncState State { get; init; }
    public string? AssetId { get; init; }
    public string? Name { get; init; }

    /// <summary>The first sound using this media stays canonical while it is still referenced.</summary>
    public string? SoundId { get; init; }

    /// <summary>A requested cloud name, and the studio name it was requested from, so a later studio edit takes precedence.</summary>
    public string? RequestedName { get; init; }
    public string? RequestedSoundName { get; init; }

    /// <summary>The last cloud name tried but not confirmed, and when an unchanged send may try it again.</summary>
    public string? AttemptedName { get; init; }
    public DateTimeOffset? NameRetryAfter { get; init; }

    /// <summary>Why it stays here, in plain words.</summary>
    public string? Reason { get; init; }
}

internal sealed record CloudSyncFile
{
    public int SchemaVersion { get; init; } = 1;
    public List<CloudSyncEntry> Files { get; init; } = [];

    /// <summary>Library files already brought back to this PC (or deliberately skipped), so they aren't fetched twice.</summary>
    public List<string> BroughtBack { get; init; } = [];
}

/// <summary>Remembers what has been sent, so a send can carry on after a restart and nothing is sent twice. It only ever
/// describes files; nothing here changes or removes a local file.</summary>
public sealed class CloudSyncJournal
{
    private const int SchemaVersion = 1;
    private readonly string _path;
    private readonly ILogger<CloudSyncJournal> _logger;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, CloudSyncEntry> _files;
    private readonly HashSet<string> _broughtBack;

    public CloudSyncJournal(AppPaths paths, ILogger<CloudSyncJournal> logger)
    {
        _path = paths.CloudLibraryFile;
        _logger = logger;
        var loaded = JsonFile.Load(_path, () => new CloudSyncFile(), SchemaVersion, "cloud library", logger).Value;
        _files = loaded.Files
            .Where(e => !string.IsNullOrWhiteSpace(e.Path))
            .GroupBy(e => Key(e.Path), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        _broughtBack = new HashSet<string>(loaded.BroughtBack.Where(CloudLibraryRules.IsAssetId), StringComparer.Ordinal);
    }

    public IReadOnlyList<CloudSyncEntry> Entries()
    {
        lock (_gate) return [.. _files.Values.OrderBy(e => e.Path, StringComparer.OrdinalIgnoreCase)];
    }

    public CloudSyncEntry? Find(string path)
    {
        lock (_gate) return _files.GetValueOrDefault(Key(path));
    }

    /// <summary>True when the file is already dealt with: unchanged since it was sent, or since it was turned down.
    /// An unconfirmed name is settled only until its bounded retry time.</summary>
    public bool IsSettled(string path, long bytes, long modifiedTicks, string? name = null, DateTimeOffset? now = null)
    {
        var entry = Find(path);
        return entry is { State: CloudSyncState.Sent or CloudSyncState.KeptHere }
            && entry.Bytes == bytes && entry.ModifiedTicks == modifiedTicks
            && (entry.State != CloudSyncState.Sent || name is null || entry.Name == name
                || entry.AttemptedName == name && entry.NameRetryAfter is { } after && after > (now ?? DateTimeOffset.UtcNow));
    }

    public bool Has(string assetId)
    {
        lock (_gate) return _files.Values.Any(e => e.AssetId == assetId && e.State == CloudSyncState.Sent) || _broughtBack.Contains(assetId);
    }

    /// <summary>The library files that are also on this PC: sent from here, and the file they were sent from is still there,
    /// unchanged. A file that has been moved, replaced or deleted since doesn't count, and neither does one that was only skipped
    /// or only brought back here.</summary>
    public IReadOnlySet<string> AssetsOnThisPc()
    {
        CloudSyncEntry[] sent;
        lock (_gate) sent = [.. _files.Values.Where(e => e.State == CloudSyncState.Sent && e.AssetId is not null)];

        // The files are looked at outside the lock, so a slow disk never holds up a send.
        var here = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in sent)
        {
            if (IsStillHere(entry)) here.Add(entry.AssetId!);
        }

        return here;
    }

    /// <summary>Whether this one library file is on this PC right now, by the same rule as <see cref="AssetsOnThisPc"/>. It looks
    /// at the file each time it is asked, so it is the one to use just before something that can't be undone.</summary>
    public bool IsOnThisPc(string assetId)
    {
        CloudSyncEntry[] sent;
        lock (_gate) sent = [.. _files.Values.Where(e => e.State == CloudSyncState.Sent && e.AssetId == assetId)];
        return sent.Any(IsStillHere);
    }

    private static bool IsStillHere(CloudSyncEntry entry)
    {
        try
        {
            var info = new FileInfo(entry.Path);
            return info.Exists && info.Length == entry.Bytes && info.LastWriteTimeUtc.Ticks == entry.ModifiedTicks;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It can't be looked at, so it isn't counted as being here.
            return false;
        }
    }

    public void Set(CloudSyncEntry entry)
    {
        lock (_gate)
        {
            _files[Key(entry.Path)] = entry;
            Save();
        }
    }

    /// <summary>Keeps the sound and any newer requested name when an upload is noted, including a send already in progress.</summary>
    public void SetUpload(CloudSyncEntry entry)
    {
        lock (_gate)
        {
            var key = Key(entry.Path);
            var earlier = _files.GetValueOrDefault(key);
            _files[key] = entry with
            {
                SoundId = entry.SoundId ?? earlier?.SoundId,
                RequestedName = earlier?.RequestedName,
                RequestedSoundName = earlier?.RequestedSoundName,
                AttemptedName = earlier is not null && earlier.AssetId == entry.AssetId ? earlier.AttemptedName : null,
                NameRetryAfter = earlier is not null && earlier.AssetId == entry.AssetId ? earlier.NameRetryAfter : null,
            };
            Save();
        }
    }

    public void RememberSound(string path, string soundId)
    {
        lock (_gate)
        {
            var key = Key(path);
            if (_files.GetValueOrDefault(key) is not { } entry || entry.SoundId == soundId) return;
            _files[key] = entry with { SoundId = soundId };
            Save();
        }
    }

    /// <summary>Every sent copy of a shared asset reports the same cloud name; a refusal stays a refusal.</summary>
    public void ReconcileAsset(string assetId, string name, string? soundId)
    {
        lock (_gate)
        {
            var changed = false;
            foreach (var (key, entry) in _files)
            {
                if (entry.AssetId != assetId || entry.State != CloudSyncState.Sent
                    || entry.Name == name && (soundId is null || entry.SoundId == soundId) && entry.AttemptedName != name) continue;
                _files[key] = entry with
                {
                    Name = name,
                    SoundId = soundId ?? entry.SoundId,
                    AttemptedName = entry.AttemptedName == name ? null : entry.AttemptedName,
                    NameRetryAfter = entry.AttemptedName == name ? null : entry.NameRetryAfter,
                };
                changed = true;
            }
            if (changed) Save();
        }
    }

    public void SetRequestedName(string path, string name, string? soundName)
    {
        lock (_gate)
        {
            var key = Key(path);
            if (_files.GetValueOrDefault(key) is not { State: CloudSyncState.Sent or CloudSyncState.Sending, AssetId: not null } entry) return;
            if (entry.RequestedName == name && entry.RequestedSoundName == soundName) return;
            _files[key] = entry with
            {
                RequestedName = name, RequestedSoundName = soundName,
                AttemptedName = null, NameRetryAfter = null,
            };
            Save();
        }
    }

    /// <summary>Notes an unconfirmed name across every sent copy, without claiming the broker accepted it.</summary>
    public void NoteNameAttempt(string assetId, string name, DateTimeOffset retryAfter)
    {
        lock (_gate)
        {
            var changed = false;
            foreach (var (key, entry) in _files)
            {
                if (entry.AssetId != assetId || entry.State != CloudSyncState.Sent || entry.Name == name
                    || entry.AttemptedName == name && entry.NameRetryAfter == retryAfter) continue;
                _files[key] = entry with { AttemptedName = name, NameRetryAfter = retryAfter };
                changed = true;
            }
            if (changed) Save();
        }
    }

    /// <summary>Lets a manual retry try an unconfirmed name immediately, without forgetting the safely sent file.</summary>
    public bool ResetNameAttempt(string path)
    {
        lock (_gate)
        {
            if (_files.GetValueOrDefault(Key(path)) is not { State: CloudSyncState.Sent, AssetId: { } assetId, AttemptedName: not null }) return false;
            foreach (var (key, entry) in _files)
                if (entry.AssetId == assetId && entry.AttemptedName is not null)
                    _files[key] = entry with { AttemptedName = null, NameRetryAfter = null };
            Save();
            return true;
        }
    }

    public void ClearRequestedName(string path, string name, string? soundName)
    {
        lock (_gate)
        {
            var key = Key(path);
            if (_files.GetValueOrDefault(key) is not { RequestedName: { } requested } entry
                || requested != name || entry.RequestedSoundName != soundName) return;
            _files[key] = entry with { RequestedName = null, RequestedSoundName = null };
            Save();
        }
    }

    /// <summary>Forgets a file so it is looked at afresh next time.</summary>
    public void Forget(string path)
    {
        lock (_gate)
        {
            if (_files.Remove(Key(path))) Save();
        }
    }

    /// <summary>Forgets every file the test picks, so each is looked at afresh next time. Only the notes go; no file is touched.
    /// The test runs while the notes are locked, so it must be quick and must not call back in.</summary>
    public int ForgetWhere(Func<CloudSyncEntry, bool> test)
    {
        lock (_gate)
        {
            var gone = _files.Where(p => test(p.Value)).Select(p => p.Key).ToList();
            foreach (var key in gone) _files.Remove(key);
            if (gone.Count > 0) Save();
            return gone.Count;
        }
    }

    /// <summary>Forgets what is known about library files that have been removed from the library: that they were sent, and that
    /// they were brought back. A file that is still on this PC is sent again by the next send.</summary>
    public void ForgetAssets(IReadOnlyCollection<string> assetIds)
    {
        if (assetIds.Count == 0) return;
        var ids = assetIds.ToHashSet(StringComparer.Ordinal);
        lock (_gate)
        {
            var gone = _files.Where(p => p.Value.AssetId is { } id && ids.Contains(id)).Select(p => p.Key).ToList();
            foreach (var key in gone) _files.Remove(key);
            var marks = _broughtBack.RemoveWhere(ids.Contains);
            if (gone.Count + marks > 0) Save();
        }
    }

    public void MarkBroughtBack(string assetId)
    {
        lock (_gate)
        {
            if (_broughtBack.Add(assetId)) Save();
        }
    }

    private static string Key(string path) => System.IO.Path.GetFullPath(path).ToUpperInvariant();

    private void Save()
    {
        try
        {
            JsonFile.Save(_path, new CloudSyncFile { SchemaVersion = SchemaVersion, Files = [.. _files.Values], BroughtBack = [.. _broughtBack] });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Losing the note only means a file may be looked at again; the library's own duplicate check stops a second copy.
            _logger.LogWarning(ex, "Could not save the cloud library notes.");
        }
    }
}
