using StreamStudio.Core.Engine;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tests.Obs;
using StreamStudio.Engine.Contracts;

namespace StreamStudio.Core.Tests.Engine;

/// <summary>An <see cref="EngineSupervisor"/> wired to in-process fake engines, with its data in a throwaway folder.</summary>
internal sealed class EngineTestHarness : IAsyncDisposable
{
    public static readonly EngineSupervisorOptions DefaultOptions = new()
    {
        ConnectTimeout = TimeSpan.FromSeconds(10),
        InitializeTimeout = TimeSpan.FromSeconds(10),
        RequestTimeout = TimeSpan.FromSeconds(5),
        ShutdownRequestTimeout = TimeSpan.FromMilliseconds(500),
        ExitWait = TimeSpan.FromMilliseconds(500),
        RestartDelays = [TimeSpan.FromMilliseconds(10)],
        CreateAudioDefaults = false,
    };

    private static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(10);

    private readonly List<BuiltInEngineStatus> _history = [];
    private readonly List<EngineNotice> _notices = [];
    private readonly List<EngineConnection> _connections = [];

    public EngineTestHarness(EngineSupervisorOptions? options = null, bool withCrashReports = false, IStudioActivityGate? activityGate = null)
    {
        Root = Path.Combine(Path.GetTempPath(), "ss-engine-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        Paths = AppPaths.ForRoot(Root);
        Settings.Current.VideoEngine = VideoEngineKind.BuiltIn;
        Options = options ?? DefaultOptions;
        if (withCrashReports) CrashReports = StreamStudio.Core.Logging.CrashReportWriter.CreateStandalone(Paths);
        Supervisor = new EngineSupervisor(Settings, Tools, Relay, Paths, Logger, Launcher, Files, Options, null, CrashReports, activityGate);
        Supervisor.StatusChanged += (_, _) => { lock (_history) _history.Add(Supervisor.Status); };
        Supervisor.Notice += (_, notice) => { lock (_notices) _notices.Add(notice); };
        Supervisor.Connected += (_, connection) => { lock (_connections) _connections.Add(connection); };
    }

    public StreamStudio.Core.Logging.CrashReportWriter? CrashReports { get; }

    public string Root { get; }

    public AppPaths Paths { get; }

    public TestSettings Settings { get; } = new();

    public TestRelay Relay { get; } = new();

    public FakeEngineTools Tools { get; } = new();

    public FakeEngineLauncher Launcher { get; } = new();

    public FakeHostFiles Files { get; } = new();

    public CaptureLogger Logger { get; } = new();

    public EngineSupervisorOptions Options { get; }

    public EngineSupervisor Supervisor { get; }

    /// <summary>Every status it went through, in order.</summary>
    public IReadOnlyList<BuiltInEngineStatus> StatusHistory { get { lock (_history) return [.. _history]; } }

    /// <summary>Every notice it raised, in order.</summary>
    public IReadOnlyList<EngineNotice> Notices { get { lock (_notices) return [.. _notices]; } }

    /// <summary>Every Connected event, in order.</summary>
    public IReadOnlyList<EngineConnection> Connections { get { lock (_connections) return [.. _connections]; } }

    public Task StartAsync() => Supervisor.StartAsync(CancellationToken.None);

    /// <summary>
    /// Starts the supervisor and waits for a running engine. The connection is handed out as soon as the status says
    /// Running, a moment before StatusChanged and Connected are raised, so this also waits for those.
    /// </summary>
    public async Task<EngineConnection> StartRunningAsync()
    {
        await StartAsync();
        var connection = await ConnectionAsync();
        await WaitUntilAsync(() => Connections.Any(c => ReferenceEquals(c, connection)), "Connected to be raised for the running engine");
        return connection;
    }

    public Task<EngineConnection> ConnectionAsync() =>
        Supervisor.GetConnectionAsync(TestContext.Current.CancellationToken).WaitAsync(DefaultWait, TestContext.Current.CancellationToken);

    public async Task<BuiltInEngineStatus> WaitForStateAsync(BuiltInEngineState state, Func<BuiltInEngineStatus, bool>? also = null, TimeSpan? timeout = null)
    {
        await WaitUntilAsync(() => Supervisor.Status.State == state && (also is null || also(Supervisor.Status)), $"the engine to be {state}", timeout);
        return Supervisor.Status;
    }

    /// <summary>
    /// Waits until the <paramref name="number"/>th engine launched is the one running (and Connected was raised for it).
    /// A new engine only starts once the previous one is gone, so the running one is always the latest.
    /// </summary>
    public async Task<FakeEngineProcess> WaitForRunningEngineAsync(int number, TimeSpan? timeout = null)
    {
        await WaitUntilAsync(
            () => Launcher.Started.Count == number
                && Supervisor.Status.IsRunning
                && Supervisor.Current is { } current
                && Connections.Count > 0
                && ReferenceEquals(Connections[^1], current),
            $"engine #{number} to be running (launched so far: {Launcher.Started.Count})",
            timeout);
        return Launcher.Started[number - 1];
    }

    /// <summary>Polls <paramref name="condition"/>; on timeout fails with what the supervisor went through.</summary>
    public async Task WaitUntilAsync(Func<bool> condition, string because, TimeSpan? timeout = null)
    {
        if (!await PollAsync(condition, timeout ?? DefaultWait))
        {
            Assert.Fail($"Timed out waiting for {because}. Status: {Describe(Supervisor.Status)}. History: {string.Join(" → ", StatusHistory.Select(Describe))}");
        }
    }

    public static async Task EventuallyAsync(Func<bool> condition, string because, TimeSpan? timeout = null)
    {
        if (!await PollAsync(condition, timeout ?? DefaultWait))
        {
            Assert.Fail($"Timed out waiting for {because}.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await Supervisor.DisposeAsync();
        foreach (var process in Launcher.Started)
        {
            process.Exit(EngineExitCodes.Ok);
        }

        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static async Task<bool> PollAsync(Func<bool> condition, TimeSpan timeout)
    {
        var until = DateTime.UtcNow + timeout;
        while (!condition())
        {
            if (DateTime.UtcNow >= until)
            {
                return false;
            }

            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        return true;
    }

    private static string Describe(BuiltInEngineStatus status) => status.Message is null ? status.State.ToString() : $"{status.State} ({status.Message})";
}
