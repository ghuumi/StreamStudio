using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.Security;

internal sealed class SecretStore : ISecretStore, IDisposable
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("StreamStudio.v1");
    private readonly Lock _gate = new();
    private readonly AppPaths _paths;
    private readonly ISecretRegistry _registry;
    private readonly ILogger<SecretStore> _logger;
    private Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private bool _dirty;

    public SecretStore(AppPaths paths, ISecretRegistry registry, ILogger<SecretStore> logger)
    {
        _paths = paths;
        _registry = registry;
        _logger = logger;
        Load();
    }

    public string? LoadWarning { get; private set; }

    public event EventHandler<string>? Changed;

    public string? Get(string name)
    {
        lock (_gate)
        {
            return _values.GetValueOrDefault(name);
        }
    }

    public bool Has(string name)
    {
        lock (_gate)
        {
            return _values.ContainsKey(name);
        }
    }

    /// <summary>Every value as it is now, for a locked settings copy. Never logged or shown.</summary>
    internal IReadOnlyDictionary<string, string> Snapshot()
    {
        lock (_gate)
        {
            return new Dictionary<string, string>(_values, StringComparer.Ordinal);
        }
    }

    public void Set(string name, string? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        bool changed;
        lock (_gate)
        {
            if (string.IsNullOrEmpty(value))
            {
                changed = _values.Remove(name);
            }
            else
            {
                _registry.Register(value);
                changed = !_values.TryGetValue(name, out var existing) || existing != value;
                _values[name] = value;
            }

            if (changed)
            {
                _dirty = true;
            }

            if (_dirty)
            {
                TrySaveLocked();
            }
        }

        if (changed)
        {
            Changed?.Invoke(this, name);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_dirty)
            {
                TrySaveLocked();
            }
        }
    }

    private void Load()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_paths.SecretsFile)!);
        if (!File.Exists(_paths.SecretsFile))
        {
            return;
        }

        byte[] protectedBytes;
        try
        {
            protectedBytes = ReadAllBytesWithRetry(_paths.SecretsFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not read secrets.dat after retrying.");
            LoadWarning = "Stream Studio couldn't read your saved stream keys. Please try again in a moment.";
            return;
        }

        try
        {
            var values = Unprotect(protectedBytes);
            _values = new Dictionary<string, string>(values, StringComparer.Ordinal);
            foreach (var secretValue in _values.Values)
            {
                _registry.Register(secretValue);
            }
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or NotSupportedException)
        {
            _logger.LogWarning(ex, "Could not unlock saved secrets.");
            var timestamp = DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var target = _paths.SecretsFile + ".unreadable-" + timestamp;
            try
            {
                File.Move(_paths.SecretsFile, target, overwrite: true);
            }
            catch (Exception moveEx)
            {
                _logger.LogWarning(moveEx, "Could not move unreadable secrets.dat aside.");
            }

            _values.Clear();
            LoadWarning = "Your saved stream keys couldn't be unlocked on this PC or Windows account. Please enter them again.";
        }
    }

    private void TrySaveLocked()
    {
        try
        {
            SaveLocked();
            _dirty = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            _logger.LogError(ex, "Could not save secrets.dat. Stream Studio will try again after the next secret change.");
            _dirty = true;
        }
    }

    private void SaveLocked()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_paths.SecretsFile)!);
        AtomicFile.WriteDurably(_paths.SecretsFile, Protect(_values));
    }

    /// <summary>The bytes secrets.dat holds for these values, locked for the current Windows account.</summary>
    internal static byte[] Protect(IReadOnlyDictionary<string, string> values) =>
        ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(values, StudioJson.File), Entropy, DataProtectionScope.CurrentUser);

    /// <summary>The values in secrets.dat's bytes. Throws when another Windows account or PC locked them.</summary>
    internal static Dictionary<string, string> Unprotect(byte[] protectedBytes) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(
            ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser), StudioJson.File) ?? [];

    private static byte[] ReadAllBytesWithRetry(string path) =>
        IoRetry.Run(() => File.ReadAllBytes(path), attempts: 5, TimeSpan.FromMilliseconds(200), static ex => ex is IOException or UnauthorizedAccessException);
}
