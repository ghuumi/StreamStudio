using System.Globalization;
using System.Text.Json;
using StreamStudio.Core.Shell;
using StreamStudio.Engine.Contracts.Ipc;
using StreamStudio.Engine.Contracts.Json;

namespace StreamStudio.Core.Engine;

public enum BuiltInEngineState { Off, Starting, Running, Restarting, Stopping, Failed }

/// <summary>What the built-in video engine is doing, for the owner.</summary>
/// <param name="Message">Plain words about the state (why it's off, what failed), or null when there's nothing to say.</param>
public sealed record BuiltInEngineStatus(BuiltInEngineState State, string? Message)
{
    public static BuiltInEngineStatus Off { get; } = new(BuiltInEngineState.Off, null);

    public string? ObsVersion { get; init; }

    /// <summary>The encoder the stream uses: "obs_nvenc_h264_tex" (the graphics card) or "obs_x264" (the processor).</summary>
    public string? VideoEncoder { get; init; }

    public bool NvencAvailable { get; init; }

    /// <summary>How often it was restarted after stopping unexpectedly since Stream Studio started.</summary>
    public int Restarts { get; init; }

    /// <summary>When it entered this state.</summary>
    public DateTimeOffset? Since { get; init; }

    public bool IsRunning => State == BuiltInEngineState.Running;
}

public enum EngineNoticeLevel { Info, Warning, Error }

/// <summary>Something the owner should hear about, in plain words (a restart, a source that couldn't load, ...).</summary>
public sealed record EngineNotice(EngineNoticeLevel Level, string Message, DateTimeOffset At);

/// <summary>The built-in engine can't be used right now; <see cref="Exception.Message"/> says why in plain words.</summary>
public sealed class EngineUnavailableException : Exception
{
    public EngineUnavailableException(string message) : base(message) { }

    public EngineUnavailableException(string message, Exception? inner) : base(message, inner) { }

    /// <summary>True when trying again won't help until something changes (files repaired, settings changed).</summary>
    public bool Permanent { get; init; }
}

/// <summary>
/// Runs Stream Studio's built-in video engine (StreamStudio.Engine.exe, which drives OBS's libobs) as an invisible
/// helper process, the way a browser app runs Chromium: it starts it when the built-in engine is chosen and
/// installed, connects to it over a private pipe, restarts it if it stops unexpectedly (going live again if she was
/// live) and shuts it down cleanly when Stream Studio closes.
/// </summary>
public interface IEngineSupervisor
{
    BuiltInEngineStatus Status { get; }

    event EventHandler? StatusChanged;

    /// <summary>The running engine, or null.</summary>
    EngineConnection? Current { get; }

    /// <summary>Raised (on a background thread) each time an engine has started and loaded the scenes.</summary>
    event EventHandler<EngineConnection>? Connected;

    /// <summary>Raised (on a background thread) for anything the owner should be told.</summary>
    event EventHandler<EngineNotice>? Notice;

    /// <summary>The last few notices, newest last, for screens opened after they were raised.</summary>
    IReadOnlyList<EngineNotice> RecentNotices { get; }

    /// <summary>The running engine, waiting while it starts.</summary>
    /// <exception cref="EngineUnavailableException">It's off, not installed or failed; the message says why.</exception>
    Task<EngineConnection> GetConnectionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops the engine and keeps it stopped until the returned handle is disposed (e.g. while its files are being
    /// repaired, which can't happen while it runs). It also clears an earlier failure, so the engine starts afresh
    /// once the handle is disposed.
    /// </summary>
    Task<IAsyncDisposable> PauseAsync(string reason, CancellationToken cancellationToken = default);

    /// <summary>After <see cref="BuiltInEngineState.Failed"/>: tries to start it again now.</summary>
    void Retry();

    /// <summary>Saves, stops any stream and closes the engine (Stream Studio is quitting).</summary>
    Task ShutdownAsync(TimeSpan timeout);
}

/// <summary>One running engine: its pipe, its process and what it reported when it started.</summary>
public sealed class EngineConnection
{
    private readonly IEngineProcess _process;
    private int _defaultSetupClaimed;
    private PendingStart? _resumedStart;

    internal EngineConnection(EngineChannel channel, IEngineProcess process, EngineStartInfo info)
    {
        Channel = channel;
        _process = process;
        Info = info;
    }

    /// <summary>Requests and events: obs-websocket's subset plus <see cref="EngineProtocol"/>'s own.</summary>
    public EngineChannel Channel { get; }

    public int ProcessId => _process.Id;

    public EngineStartInfo Info { get; }

    public bool IsOpen => Channel.IsOpen;

    /// <summary>Completes when this engine's pipe closes (it stopped, crashed or was shut down).</summary>
    public Task Closed => Channel.Completion;

    /// <summary>Copies a handle (e.g. the preview's shared memory) into the engine process; returns its value there.</summary>
    public long ShareHandle(IntPtr handle) => _process.DuplicateHandleInto(handle);

    /// <summary>Closes a copy <see cref="ShareHandle"/> made that the engine was never told about (best effort).</summary>
    public void UnshareHandle(long handle) => _process.CloseHandleIn(handle);

    /// <summary>
    /// True once, for the first caller, when the engine had no saved scenes and made a fresh starter scene: the
    /// caller then adds Stream Studio's overlay to it.
    /// </summary>
    public bool TryClaimDefaultSetup() => Info.CreatedDefaultCollection && Interlocked.Exchange(ref _defaultSetupClaimed, 1) == 0;

    /// <summary>
    /// The start of the stream the supervisor put back on air after a restart, kept pending until that stream shows up
    /// (whoever sees it, the supervisor or the OBS connection, releases it) or has ended.
    /// </summary>
    internal PendingStart? ResumedStart
    {
        get => Volatile.Read(ref _resumedStart);
        // A full fence: the supervisor checks for a stop right after setting this (see EngineSupervisor.ResumeStreamAsync).
        set { Interlocked.Exchange(ref _resumedStart, value); }
    }
}

public sealed record EngineModuleInfo(string Name, bool Loaded, string? Detail);

/// <summary>
/// A source (or one of its filters) the engine kept but can't show, because the plugin that makes it isn't part of
/// Stream Studio. <paramref name="Filter"/> is null when the source itself is the problem.
/// </summary>
public sealed record EngineUnsupportedItem(string Source, string Kind, string? Filter);

/// <summary>How game capture is set up in the engine that's running.</summary>
/// <param name="Loaded">Screen, window and game capture loaded (false only when game capture's files couldn't be made safe).</param>
/// <param name="FilesReady">Game capture's files are downloaded; when false, it needs a small download and an engine restart.</param>
/// <param name="VulkanReady">Games that draw with Vulkan can be captured (OBS Studio or Streamlabs registered the shared Vulkan layer).</param>
public sealed record EngineGameCaptureInfo(bool Loaded, bool FilesReady, bool VulkanReady)
{
    internal static EngineGameCaptureInfo? Parse(JsonElement response)
    {
        if (!response.TryGetProperty("gameCapture", out var game) || game.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new EngineGameCaptureInfo(JsonRead.IsTrue(game, "loaded"), JsonRead.IsTrue(game, "filesReady"), JsonRead.IsTrue(game, "vulkanReady"));
    }
}

/// <summary>What the engine reported after starting libobs and loading the scenes.</summary>
public sealed record EngineStartInfo(
    string ObsVersion,
    string? VideoEncoder,
    bool NvencAvailable,
    bool CreatedDefaultCollection,
    string? RestoredFromBackup,
    int SceneCount,
    int InputCount,
    IReadOnlyList<string> Notices,
    IReadOnlyList<EngineModuleInfo> Modules)
{
    /// <summary>Sources and filters in the scenes that need a plugin the engine doesn't load.</summary>
    public IReadOnlyList<EngineUnsupportedItem> Unsupported { get; init; } = [];

    /// <summary>How game capture is set up; null when the engine didn't say.</summary>
    public EngineGameCaptureInfo? GameCapture { get; init; }

    internal static EngineStartInfo Parse(JsonElement response)
    {
        var hasCollection = response.TryGetProperty("collection", out var collection) && collection.ValueKind == JsonValueKind.Object;
        var notices = new List<string>();
        if (response.TryGetProperty("notices", out var n) && n.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in n.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } text)
                {
                    notices.Add(text);
                }
            }
        }

        var modules = new List<EngineModuleInfo>();
        if (response.TryGetProperty("modules", out var m) && m.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in m.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object && JsonRead.String(item, "name") is { } name)
                {
                    modules.Add(new EngineModuleInfo(name, JsonRead.IsTrue(item, "loaded"), JsonRead.String(item, "detail")));
                }
            }
        }

        var unsupported = new List<EngineUnsupportedItem>();
        if (hasCollection && collection.TryGetProperty("unsupported", out var u) && u.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in u.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object && JsonRead.String(item, "source") is { Length: > 0 } source && JsonRead.String(item, "kind") is { Length: > 0 } kind)
                {
                    unsupported.Add(new EngineUnsupportedItem(source, kind, JsonRead.String(item, "filter")));
                }
            }
        }

        return new EngineStartInfo(
            JsonRead.String(response, "obsVersion") ?? "unknown",
            JsonRead.String(response, "videoEncoder"),
            JsonRead.IsTrue(response, "nvencAvailable"),
            hasCollection && JsonRead.IsTrue(collection, "createdDefault"),
            hasCollection ? JsonRead.String(collection, "fromBackup") : null,
            hasCollection ? Count(collection, "scenes") : 0,
            hasCollection ? Count(collection, "inputs") : 0,
            notices,
            modules)
        {
            Unsupported = unsupported,
            GameCapture = EngineGameCaptureInfo.Parse(response),
        };
    }

    /// <summary>A number, the length of a list, or a number written as text; 0 for anything else.</summary>
    private static int Count(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return 0;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out var number) => number,
            JsonValueKind.Array => value.GetArrayLength(),
            JsonValueKind.String when int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => 0,
        };
    }
}
