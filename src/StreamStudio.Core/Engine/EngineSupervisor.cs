using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Hosting;
using StreamStudio.Core.Logging;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Processes;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tools;
using StreamStudio.Engine.Contracts;
using StreamStudio.Engine.Contracts.Ipc;

namespace StreamStudio.Core.Engine;

public sealed record EngineSupervisorOptions
{
    /// <summary>How long the engine may take to open its end of the pipe after starting.</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>How long loading libobs, its plugins and the scenes may take.</summary>
    public TimeSpan InitializeTimeout { get; init; } = TimeSpan.FromSeconds(45);

    /// <summary>Requests the supervisor sends itself (going live again after a restart).</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>How long a clean shutdown (save, stop outputs, obs_shutdown) may take before the engine is ended.</summary>
    public TimeSpan ShutdownRequestTimeout { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>How long to wait for the process to exit after shutting down or losing contact.</summary>
    public TimeSpan ExitWait { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Waits before each restart in a row; the last one repeats.</summary>
    public IReadOnlyList<TimeSpan> RestartDelays { get; init; } =
        [TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];

    /// <summary>After running this long, a crash counts as the first in a row again.</summary>
    public TimeSpan StableAfter { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>More than <see cref="MaxFailures"/> failures within this window and it stops trying.</summary>
    public TimeSpan FailureWindow { get; init; } = TimeSpan.FromMinutes(2);

    public int MaxFailures { get; init; } = 5;

    /// <summary>After a crash while live, it goes live again if the engine is back within this time.</summary>
    public TimeSpan ResumeWindow { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How long a stream it put back on air counts as still starting (so an update waits for it) when the engine doesn't
    /// say the stream has started or stopped.
    /// </summary>
    public TimeSpan PendingStartLimit { get; init; } = PendingStart.DefaultLimit;

    /// <summary>A fresh scene collection gets desktop audio and the default microphone, like a fresh OBS.</summary>
    public bool CreateAudioDefaults { get; init; } = true;

    public int EventSubscriptions { get; init; } = ObsEventSubscriptions.Default;

    /// <summary>Debug-level libobs logging.</summary>
    public bool Verbose { get; init; }

    /// <summary>
    /// How long a start waits for game capture's files when they still need downloading (about 1 MB, normally only
    /// on the first start after updating from 0.3). The engine starts without game capture if they take longer.
    /// </summary>
    public TimeSpan GameCaptureWait { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>After game capture's files couldn't be downloaded, starts within this time don't try again.</summary>
    public TimeSpan GameCaptureRetryAfter { get; init; } = TimeSpan.FromMinutes(10);
}

/// <inheritdoc cref="IEngineSupervisor"/>
public sealed class EngineSupervisor : IEngineSupervisor, IHostedService, IAsyncDisposable
{
    private const int MaxRecentNotices = 10;
    private static readonly TimeSpan DefaultShutdownTimeout = TimeSpan.FromSeconds(6);

    private readonly ISettingsService _settings;
    private readonly IToolsManager _tools;
    private readonly IRelayEngine _relay;
    private readonly AppPaths _paths;
    private readonly ILogger _logger;
    private readonly IEngineProcessLauncher _launcher;
    private readonly bool _ownsLauncher;
    private readonly IEngineHostFiles _files;
    private readonly EngineSupervisorOptions _options;
    private readonly BackoffSchedule? _restartBackoff;
    private readonly TimeProvider _time;
    private readonly CancellationTokenSource _stopping = new();
    private readonly List<EngineNotice> _recentNotices = [];
    private readonly Lock _startGate = new();

    private TaskCompletionSource _wake = NewSignal();
    private TaskCompletionSource _pulse = NewSignal();
    private BuiltInEngineStatus _status = BuiltInEngineStatus.Off;
    private EngineConnection? _current;
    private Task? _loop;
    private int _pauseCount;
    private string? _pauseReason;
    // Each PauseAsync takes a ticket; the loop acknowledges every ticket taken before it found the engine stopped.
    private long _pauseTickets;
    private long _pauseAcknowledged;
    private int _retryRequested;
    private volatile bool _shuttingDown;
    private bool _disposed;

    // Owned by the loop.
    private RunningEngine? _running;
    private readonly Queue<DateTimeOffset> _failureTimes = new();
    private int _failuresInRow;
    private DateTimeOffset? _nextStartAt;
    private string? _failedMessage;
    private bool _recovering;
    private readonly ICrashReportWriter? _crashes;
    private readonly IStudioActivityGate? _activityGate;
    private int _restarts;
    private DateTimeOffset? _resumeStreamUntil;
    private Task<bool>? _gameCaptureFiles;
    private DateTimeOffset _gameCaptureFilesAskedAt;

    public EngineSupervisor(
        ISettingsService settings,
        IToolsManager tools,
        IRelayEngine relay,
        AppPaths paths,
        ILogger<EngineSupervisor> logger,
        EngineSupervisorOptions? options = null,
        TimeProvider? timeProvider = null,
        HelperProcesses? helpers = null,
        ICrashReportWriter? crashes = null,
        IStudioActivityGate? activityGate = null)
        : this(settings, tools, relay, paths, logger, helpers is null ? null : new Win32EngineProcessLauncher(helpers), null, options, timeProvider, crashes, activityGate)
    {
        _ownsLauncher = true;
    }

    internal EngineSupervisor(
        ISettingsService settings,
        IToolsManager tools,
        IRelayEngine relay,
        AppPaths paths,
        ILogger logger,
        IEngineProcessLauncher? launcher,
        IEngineHostFiles? files,
        EngineSupervisorOptions? options = null,
        TimeProvider? timeProvider = null,
        ICrashReportWriter? crashes = null,
        IStudioActivityGate? activityGate = null)
    {
        _crashes = crashes;
        _activityGate = activityGate;
        _settings = settings;
        _tools = tools;
        _relay = relay;
        _paths = paths;
        _logger = logger;
        _ownsLauncher = launcher is null;
        _launcher = launcher ?? new Win32EngineProcessLauncher();
        _files = files ?? EngineHostFiles.ForApp();
        _options = options ?? new EngineSupervisorOptions();
        _restartBackoff = _options.RestartDelays.Count == 0 ? null : new BackoffSchedule(_options.RestartDelays);
        _time = timeProvider ?? TimeProvider.System;
    }

    public BuiltInEngineStatus Status => Volatile.Read(ref _status);

    public EngineConnection? Current => Volatile.Read(ref _current) is { IsOpen: true } connection ? connection : null;

    public IReadOnlyList<EngineNotice> RecentNotices
    {
        get
        {
            lock (_recentNotices)
            {
                return [.. _recentNotices];
            }
        }
    }

    public event EventHandler? StatusChanged;

    public event EventHandler<EngineConnection>? Connected;

    public event EventHandler<EngineNotice>? Notice;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        lock (_startGate)
        {
            if (_loop is not null || _shuttingDown)
            {
                return Task.CompletedTask;
            }

            _settings.Changed += OnInputsChanged;
            _tools.Changed += OnInputsChanged;
            _loop = Task.Run(RunLoopAsync, CancellationToken.None);
        }

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken) =>
        await ShutdownAsync(DefaultShutdownTimeout).WaitAsync(cancellationToken).ConfigureAwait(false);

    public async Task<EngineConnection> GetConnectionAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var pulse = Volatile.Read(ref _pulse).Task;
            var status = Status;
            // A pipe that just closed is about to be noticed by the run loop (which changes the status), so wait for that.
            if (status.State == BuiltInEngineState.Running && Current is { IsOpen: true } current)
            {
                return current;
            }

            if (status.State == BuiltInEngineState.Failed)
            {
                throw new EngineUnavailableException(status.Message ?? "The video engine couldn't start.") { Permanent = true };
            }

            if (status.State == BuiltInEngineState.Off || _shuttingDown)
            {
                var (run, reason) = Evaluate();
                if (!run || _shuttingDown || Volatile.Read(ref _loop) is null)
                {
                    throw new EngineUnavailableException(reason ?? status.Message ?? "The built-in video engine is off.");
                }
            }

            await pulse.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<IAsyncDisposable> PauseAsync(string reason, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Volatile.Write(ref _pauseReason, reason);
        Interlocked.Increment(ref _pauseCount);
        var ticket = Interlocked.Increment(ref _pauseTickets);
        var pause = new PauseHandle(this);
        Wake();
        try
        {
            while (true)
            {
                var pulse = Volatile.Read(ref _pulse).Task;
                // The loop acknowledges a ticket only after it has seen the pause and stopped the engine, so neither
                // an engine that's about to start nor a stale Failed status (which would make GetConnectionAsync give
                // up right after the pause ends) slips through.
                if (Interlocked.Read(ref _pauseAcknowledged) >= ticket)
                {
                    return pause;
                }

                if (Volatile.Read(ref _loop) is not { IsCompleted: false })
                {
                    return pause;
                }

                await pulse.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            await pause.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public void Retry()
    {
        Interlocked.Exchange(ref _retryRequested, 1);
        Wake();
    }

    public async Task ShutdownAsync(TimeSpan timeout)
    {
        Task? loop;
        lock (_startGate)
        {
            _shuttingDown = true;
            loop = _loop;
        }

        Wake();
        if (loop is null)
        {
            SetStatus(BuiltInEngineStatus.Off);
            return;
        }

        try
        {
            await loop.WaitAsync(timeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("The video engine didn't close in time, so it was ended.");
            Volatile.Read(ref _running)?.Process.Kill();
            await _stopping.CancelAsync().ConfigureAwait(false);
            try
            {
                await loop.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
            {
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await ShutdownAsync(DefaultShutdownTimeout).ConfigureAwait(false);
        _settings.Changed -= OnInputsChanged;
        _tools.Changed -= OnInputsChanged;
        if (_ownsLauncher && _launcher is IDisposable disposable)
        {
            disposable.Dispose();
        }

        _stopping.Dispose();
    }

    // --- The loop ----------------------------------------------------------------------------------------------

    private async Task RunLoopAsync()
    {
        while (true)
        {
            var wake = Volatile.Read(ref _wake).Task;
            try
            {
                if (Interlocked.Exchange(ref _retryRequested, 0) == 1)
                {
                    ClearFailures();
                }

                // Read before Evaluate: every ticket up to here was taken after its pause was counted, so if this
                // pass stops the engine, those pauses are in effect.
                var tickets = Interlocked.Read(ref _pauseTickets);
                var (run, reason) = Evaluate();
                if (!run)
                {
                    if (_running is { } running)
                    {
                        await StopRunningAsync(running).ConfigureAwait(false);
                    }

                    ClearFailures();
                    _recovering = false;
                    _resumeStreamUntil = null;
                    Interlocked.Exchange(ref _pauseAcknowledged, tickets);
                    SetStatus(new BuiltInEngineStatus(BuiltInEngineState.Off, reason));
                    Interlocked.Exchange(ref _pulse, NewSignal()).TrySetResult();
                    if (_shuttingDown)
                    {
                        return;
                    }

                    await wake.ConfigureAwait(false);
                    continue;
                }

                if (_running is { } current)
                {
                    await Task.WhenAny(wake, current.Channel.Completion).ConfigureAwait(false);
                    if (current.Channel.Completion.IsCompleted && ReferenceEquals(_running, current))
                    {
                        await HandleLostAsync(current).ConfigureAwait(false);
                    }

                    continue;
                }

                if (_failedMessage is not null)
                {
                    SetStatus(new BuiltInEngineStatus(BuiltInEngineState.Failed, _failedMessage) { Restarts = _restarts });
                    await wake.ConfigureAwait(false);
                    continue;
                }

                var now = _time.GetUtcNow();
                if (_nextStartAt is { } at && at > now)
                {
                    using var cancelDelay = new CancellationTokenSource();
                    var delay = Task.Delay(at - now, _time, cancelDelay.Token);
                    await Task.WhenAny(wake, delay).ConfigureAwait(false);
                    await cancelDelay.CancelAsync().ConfigureAwait(false);
                    continue;
                }

                _nextStartAt = null;
                await StartEngineAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // Never let the loop die: note it and try again after a pause.
                _logger.LogError(ex, "The video engine supervisor hit an unexpected problem.");
                RecordFailure("Something went wrong with the video engine.", permanent: false, ranSince: null);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), _time, _stopping.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    /// <summary>Whether the engine should run now, and if not, why (in plain words, or null when it's just not in use).</summary>
    private (bool Run, string? Reason) Evaluate()
    {
        if (_shuttingDown)
        {
            return (false, null);
        }

        if (_settings.Current.VideoEngine != VideoEngineKind.BuiltIn)
        {
            return (false, null);
        }

        if (Volatile.Read(ref _pauseCount) > 0)
        {
            return (false, Volatile.Read(ref _pauseReason) ?? "The video engine is paused.");
        }

        var tools = _tools.Status;
        if (tools.EngineState == ToolsState.Installing)
        {
            return (false, "Downloading the video engine…");
        }

        if (string.IsNullOrEmpty(_tools.EngineRuntimeDirectory))
        {
            return (false, tools.EngineState == ToolsState.Failed && !string.IsNullOrWhiteSpace(tools.EngineError)
                ? tools.EngineError
                : "The video engine isn't downloaded yet. Open Setup to download it.");
        }

        return (true, null);
    }

    private async Task StartEngineAsync()
    {
        var runtimeDirectory = _tools.EngineRuntimeDirectory;
        if (string.IsNullOrEmpty(runtimeDirectory))
        {
            return;
        }

        var recovering = _recovering;
        SetStatus(new BuiltInEngineStatus(
            recovering ? BuiltInEngineState.Restarting : BuiltInEngineState.Starting,
            recovering ? "Restarting the video engine…" : "Starting the video engine…") { Restarts = _restarts });
        await WaitForGameCaptureFilesAsync(recovering).ConfigureAwait(false);
        RunningEngine running;
        try
        {
            running = await LaunchAsync(runtimeDirectory, _stopping.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            throw;
        }
        catch (EngineUnavailableException ex)
        {
            _logger.LogWarning(ex.InnerException, "The video engine couldn't start: {Reason}", ex.Message);
            RecordFailure(ex.Message, ex.Permanent, ranSince: null);
            return;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The video engine couldn't start.");
            RecordFailure("The video engine couldn't start.", permanent: false, ranSince: null);
            return;
        }

        _running = running;
        Volatile.Write(ref _current, running.Connection);
        var info = running.Connection.Info;
        _logger.LogInformation(
            "The video engine is running (process {Pid}, OBS {Version}, {Encoder}, {Scenes} scenes, {Inputs} sources).",
            running.Process.Id, info.ObsVersion, info.VideoEncoder, info.SceneCount, info.InputCount);
        foreach (var module in info.Modules.Where(m => !m.Loaded))
        {
            _logger.LogWarning("Video engine plugin {Module} didn't load: {Detail}", module.Name, module.Detail);
        }

        if (recovering)
        {
            _restarts++;
        }

        string? resumeResult = null;
        var resumed = false;
        if (_resumeStreamUntil is { } until)
        {
            _resumeStreamUntil = null;
            if (until > _time.GetUtcNow())
            {
                (resumed, resumeResult) = await ResumeStreamAsync(running).ConfigureAwait(false);
            }
        }

        _recovering = false;
        SetStatus(new BuiltInEngineStatus(BuiltInEngineState.Running, null)
        {
            ObsVersion = info.ObsVersion,
            VideoEncoder = info.VideoEncoder,
            NvencAvailable = info.NvencAvailable,
            Restarts = _restarts,
        });
        RaiseConnected(running.Connection);

        if (info.RestoredFromBackup is { } backup)
        {
            RaiseNotice(EngineNoticeLevel.Warning, $"Your scenes file couldn't be read, so Stream Studio loaded the backup from {DescribeBackup(backup)}.");
        }

        foreach (var notice in info.Notices)
        {
            RaiseNotice(EngineNoticeLevel.Warning, notice);
        }

        if (recovering)
        {
            RaiseNotice(
                resumeResult is null || resumed ? EngineNoticeLevel.Warning : EngineNoticeLevel.Error,
                resumed ? "The video engine stopped unexpectedly and was restarted. Your scenes are back and you're live again; viewers may have seen a short pause."
                : resumeResult is not null ? $"The video engine stopped unexpectedly and was restarted, but it couldn't go live again: {resumeResult} Press Go Live to try again."
                : "The video engine stopped unexpectedly and was restarted. Your scenes are back.");
        }
    }

    /// <summary>
    /// Engines installed by Stream Studio 0.3 don't have game capture's files, and the engine only picks them up as it
    /// starts, so they're fetched first (checking them takes a moment; downloading them is about 1 MB). A slow or failed
    /// download never holds the engine up for long, and never delays a restart after a crash: the engine then starts
    /// without game capture, and the files are used from its next start.
    /// </summary>
    private async Task WaitForGameCaptureFilesAsync(bool recovering)
    {
        var now = _time.GetUtcNow();
        var task = _gameCaptureFiles;
        if (task is null || (task.IsCompleted && ((task.IsCompletedSuccessfully && task.Result) || now - _gameCaptureFilesAskedAt >= _options.GameCaptureRetryAfter)))
        {
            _gameCaptureFilesAskedAt = now;
            try
            {
                task = _gameCaptureFiles = _tools.EnsureGameCaptureFilesAsync(allowFullDownload: false, _stopping.Token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Couldn't check game capture's files.");
                task = _gameCaptureFiles = Task.FromResult(false);
            }
        }

        if (task.IsCompleted || recovering)
        {
            return;
        }

        SetStatus(new BuiltInEngineStatus(BuiltInEngineState.Starting, "Getting game capture ready…") { Restarts = _restarts });
        using (var wait = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token))
        {
            await Task.WhenAny(task, Task.Delay(_options.GameCaptureWait, _time, wait.Token)).ConfigureAwait(false);
            await wait.CancelAsync().ConfigureAwait(false);
        }

        if (!task.IsCompleted)
        {
            _logger.LogInformation("Starting the video engine before game capture's files finished downloading; game capture will work from its next start.");
        }

        SetStatus(new BuiltInEngineStatus(BuiltInEngineState.Starting, "Starting the video engine…") { Restarts = _restarts });
    }

    private async Task<(bool Resumed, string? Problem)> ResumeStreamAsync(RunningEngine running)
    {
        IDisposable? start = null;
        if (_activityGate is not null && !_activityGate.TryBeginStart(StudioBusy.Streaming, out start))
            return (false, "Stream Studio is closing for an update.");
        try
        {
            var stopsBefore = running.StreamStops;
            await running.Channel.RequestAsync("StartStream", null, _options.RequestTimeout, _stopping.Token).ConfigureAwait(false);
            _logger.LogInformation("Went live again after the video engine restarted.");
            if (start is not null)
            {
                // The engine accepted it, but its output may still be connecting, which isn't streaming yet. The start stays
                // pending past the connection being published and the OBS connection reading the stream state; the
                // connection then takes it over (see ObsController.HoldPendingStart).
                var pending = new PendingStart(start, _options.PendingStartLimit, _time);
                start = null;
                running.Connection.ResumedStart = pending;
                // A stop that came before the start was published had nothing to release.
                if (running.StreamStops != stopsBefore) pending.Dispose();
            }

            return (true, null);
        }
        catch (EngineRequestException ex)
        {
            _logger.LogWarning("Couldn't go live again after the video engine restarted: {Comment}", ex.Comment);
            return (false, EnsureSentence(ex.Comment ?? "the stream didn't start."));
        }
        catch (Exception ex) when (ex is TimeoutException or IOException)
        {
            _logger.LogWarning(ex, "Couldn't go live again after the video engine restarted.");
            return (false, "the video engine didn't answer.");
        }
        finally
        {
            start?.Dispose();
        }
    }

    private async Task<RunningEngine> LaunchAsync(string runtimeDirectory, CancellationToken cancellationToken)
    {
        var target = _files.Prepare(runtimeDirectory);
        try
        {
            Directory.CreateDirectory(_paths.EngineDir);
            Directory.CreateDirectory(_paths.EngineBackupsDir);
            Directory.CreateDirectory(_paths.EngineCacheDir);
            Directory.CreateDirectory(_paths.LogsDir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new EngineUnavailableException("Stream Studio couldn't create the video engine's folders. Check there's free space on your drive.", ex);
        }

        var pipeName = EnginePipe.NewName();
        var server = EnginePipe.CreateServer(pipeName);
        IEngineProcess? process = null;
        EngineChannel? channel = null;
        try
        {
            List<string> arguments =
            [
                "--ss-pipe=" + pipeName,
                "--ss-parent=" + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "--ss-data=" + _paths.EngineCacheDir,
                "--ss-logs=" + _paths.LogsDir,
            ];
            if (_options.Verbose || _settings.Current.Problems.DetailedLog)
            {
                arguments.Add("--ss-verbose");
            }

            process = _launcher.Start(new EngineLaunch(target.ExecutablePath, target.WorkingDirectory, arguments));
            _logger.LogInformation("Started the video engine (process {Pid}).", process.Id);
            await AcceptAsync(server, process, cancellationToken).ConfigureAwait(false);

            channel = new EngineChannel(server);
            var running = new RunningEngine(process, channel, _time.GetUtcNow());
            channel.EventReceived += (type, data) => OnEngineEvent(running, type, data);
            channel.HandlerFailed += ex => _logger.LogWarning(ex, "A video engine message couldn't be handled, or its connection closed badly.");
            channel.Start();

            JsonElement response;
            try
            {
                response = await channel.RequestAsync(EngineProtocol.Initialize, BuildInitializeRequest(), _options.InitializeTimeout, cancellationToken).ConfigureAwait(false);
            }
            catch (EngineRequestException ex)
            {
                throw new EngineUnavailableException(EnsureSentence(ex.Comment ?? "The video engine couldn't start."), ex);
            }
            catch (EngineDisconnectedException ex)
            {
                var code = await WaitForExitCodeAsync(process, _options.ExitWait).ConfigureAwait(false);
                throw new EngineUnavailableException(code is { } c ? EngineExitCodes.Describe(c) : "The video engine stopped while it was starting.", ex)
                {
                    Permanent = code is { } p && IsPermanent(p),
                };
            }
            catch (TimeoutException ex)
            {
                throw new EngineUnavailableException("The video engine took too long to start.", ex);
            }

            running.Connection = new EngineConnection(channel, process, EngineStartInfo.Parse(response));
            return running;
        }
        catch
        {
            if (channel is not null)
            {
                channel.Close();
            }
            else
            {
                await server.DisposeAsync().ConfigureAwait(false);
            }

            if (process is not null)
            {
                await EndProcessAsync(process).ConfigureAwait(false);
                process.Dispose();
            }

            throw;
        }
    }

    private async Task AcceptAsync(System.IO.Pipes.NamedPipeServerStream server, IEngineProcess process, CancellationToken cancellationToken)
    {
        using var connect = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        connect.CancelAfter(_options.ConnectTimeout);
        var accept = EnginePipe.AcceptAsync(server, process.Id, connect.Token);
        var exited = process.WaitForExitAsync(connect.Token);
        await Task.WhenAny(accept, exited).ConfigureAwait(false);
        if (!accept.IsCompleted && exited.IsCompletedSuccessfully)
        {
            await connect.CancelAsync().ConfigureAwait(false);
            await accept.ContinueWith(static _ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default).ConfigureAwait(false);
            var code = process.ExitCode;
            throw new EngineUnavailableException(code is { } c ? EngineExitCodes.Describe(c) : "The video engine stopped while it was starting.")
            {
                Permanent = code is { } p && IsPermanent(p),
            };
        }

        try
        {
            await accept.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new EngineUnavailableException("The video engine didn't start in time.");
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new EngineUnavailableException("Another program tried to connect to the video engine, so Stream Studio stopped it.", ex);
        }
        finally
        {
            await connect.CancelAsync().ConfigureAwait(false);
            _ = exited.ContinueWith(static t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        }
    }

    private JsonObject BuildInitializeRequest()
    {
        var request = new JsonObject
        {
            ["protocolVersion"] = EngineProtocol.Version,
            ["collection"] = new JsonObject
            {
                ["path"] = _paths.EngineScenesFile,
                ["backupDirectory"] = _paths.EngineBackupsDir,
            },
            ["settingsPath"] = _paths.EngineSettingsFile,
            ["audio"] = new JsonObject { ["createDefaults"] = _options.CreateAudioDefaults },
            ["eventSubscriptions"] = _options.EventSubscriptions,
        };

        try
        {
            var server = _relay.ObsServerUrl;
            var key = _relay.ObsStreamKey;
            if (!string.IsNullOrEmpty(server) && !string.IsNullOrEmpty(key))
            {
                request["stream"] = new JsonObject { ["server"] = server, ["key"] = key };
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't read the relay's address for the video engine.");
        }

        return request;
    }

    private void OnEngineEvent(RunningEngine running, string type, JsonElement data)
    {
        if (type == "StreamStateChanged")
        {
            var state = data.TryGetProperty("outputState", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
            running.StreamActive = state switch
            {
                "OBS_WEBSOCKET_OUTPUT_STARTING" or "OBS_WEBSOCKET_OUTPUT_STARTED" or "OBS_WEBSOCKET_OUTPUT_RECONNECTING" or "OBS_WEBSOCKET_OUTPUT_RECONNECTED" => true,
                "OBS_WEBSOCKET_OUTPUT_STOPPING" or "OBS_WEBSOCKET_OUTPUT_STOPPED" => false,
                _ => data.TryGetProperty("outputActive", out var active) && active.ValueKind == JsonValueKind.True,
            };
            if (state is "OBS_WEBSOCKET_OUTPUT_STOPPING" or "OBS_WEBSOCKET_OUTPUT_STOPPED")
            {
                running.NoteStreamStopped();
            }
        }
        else if (type == EngineProtocol.NoticeEvent)
        {
            var message = data.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            var level = data.TryGetProperty("level", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null;
            RaiseNotice(level switch { "error" => EngineNoticeLevel.Error, "info" => EngineNoticeLevel.Info, _ => EngineNoticeLevel.Warning }, message);
        }
    }

    /// <summary>The engine's pipe closed without being asked to: it crashed, was ended, or stopped answering.</summary>
    private async Task HandleLostAsync(RunningEngine running)
    {
        _running = null;
        Volatile.Write(ref _current, null);
        running.Connection.ResumedStart?.Dispose();
        var reason = running.Channel.Completion.IsCompletedSuccessfully ? running.Channel.Completion.Result : null;
        var code = await WaitForExitCodeAsync(running.Process, _options.ExitWait).ConfigureAwait(false);
        if (code is null && !running.Process.HasExited)
        {
            running.Process.Kill();
        }

        var errorTail = running.Process.ErrorTail;
        running.Process.Dispose();
        if (errorTail.Length > 0)
        {
            _logger.LogWarning("The video engine said, just before it stopped:{NewLine}{Lines}", Environment.NewLine, errorTail);
        }

        _crashes?.Write("video engine", new EngineStoppedException($"The video engine stopped unexpectedly (exit code {code?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none"}).{(errorTail.Length > 0 ? Environment.NewLine + "Its last words:" + Environment.NewLine + errorTail : "")}", reason));
        _logger.LogWarning(reason, "The video engine stopped unexpectedly (exit code {Code}).", code?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none");
        if (running.StreamActive)
        {
            _resumeStreamUntil = _time.GetUtcNow() + _options.ResumeWindow;
        }

        _recovering = true;
        var message = code is { } c && c != EngineExitCodes.Ok ? EngineExitCodes.Describe(c) : "The video engine stopped unexpectedly.";
        RecordFailure(message, code is { } permanent && IsPermanent(permanent), running.StartedAt);
    }

    private async Task StopRunningAsync(RunningEngine running)
    {
        _running = null;
        Volatile.Write(ref _current, null);
        running.Connection.ResumedStart?.Dispose();
        SetStatus(new BuiltInEngineStatus(BuiltInEngineState.Stopping, "Closing the video engine…"));
        if (running.Channel.IsOpen)
        {
            try
            {
                await running.Channel.RequestAsync(EngineProtocol.Shutdown, null, _options.ShutdownRequestTimeout, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is EngineRequestException or TimeoutException or IOException)
            {
                _logger.LogWarning(ex, "The video engine didn't close cleanly.");
            }
        }

        await EndProcessAsync(running.Process).ConfigureAwait(false);
        running.Channel.Close();
        running.Process.Dispose();
        _logger.LogInformation("The video engine was closed.");
    }

    /// <summary>Waits briefly for the process to exit by itself, then ends it.</summary>
    private async Task EndProcessAsync(IEngineProcess process)
    {
        if (await WaitForExitCodeAsync(process, _options.ExitWait).ConfigureAwait(false) is null && !process.HasExited)
        {
            process.Kill();
            await WaitForExitCodeAsync(process, TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        }
    }

    private static async Task<int?> WaitForExitCodeAsync(IEngineProcess process, TimeSpan timeout)
    {
        if (!process.HasExited)
        {
            try
            {
                await process.WaitForExitAsync(CancellationToken.None).WaitAsync(timeout).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                return null;
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return null;
            }
        }

        return process.ExitCode;
    }

    private void RecordFailure(string message, bool permanent, DateTimeOffset? ranSince)
    {
        var now = _time.GetUtcNow();
        if (ranSince is { } since && now - since >= _options.StableAfter)
        {
            _failuresInRow = 0;
        }

        _failuresInRow++;
        _failureTimes.Enqueue(now);
        while (_failureTimes.Count > 0 && now - _failureTimes.Peek() > _options.FailureWindow)
        {
            _failureTimes.Dequeue();
        }

        if (permanent || _failureTimes.Count >= _options.MaxFailures)
        {
            _failedMessage = permanent
                ? message
                : $"{EnsureSentence(message)} It keeps happening, so Stream Studio stopped trying. Press Try again, or restart your PC if it keeps happening.";
            _resumeStreamUntil = null;
            SetStatus(new BuiltInEngineStatus(BuiltInEngineState.Failed, _failedMessage) { Restarts = _restarts });
            RaiseNotice(EngineNoticeLevel.Error, _failedMessage);
            return;
        }

        var delay = _restartBackoff?.Delay(_failuresInRow) ?? TimeSpan.FromSeconds(1);
        _nextStartAt = now + delay;
        SetStatus(new BuiltInEngineStatus(BuiltInEngineState.Restarting, $"{EnsureSentence(message)} Starting it again…") { Restarts = _restarts });
    }

    private void ClearFailures()
    {
        _failureTimes.Clear();
        _failuresInRow = 0;
        _nextStartAt = null;
        _failedMessage = null;
    }

    private static bool IsPermanent(int exitCode) =>
        exitCode is EngineExitCodes.BadArguments or EngineExitCodes.LibobsLoadFailed or EngineExitCodes.VersionMismatch or EngineExitCodes.VisualCppRuntimeTooOld;

    private static string EnsureSentence(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length == 0 || trimmed[^1] is '.' or '!' or '?' or '…' ? trimmed : trimmed + ".";
    }

    private static string DescribeBackup(string fileName)
    {
        // Backups are named scenes-yyyyMMdd-HHmmss.json (local time); fall back to the file name.
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var parts = stem.Split('-');
        if (parts.Length >= 3
            && DateTime.TryParseExact(parts[^2] + parts[^1], "yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeLocal, out var when))
        {
            return when.ToString("g", System.Globalization.CultureInfo.CurrentCulture);
        }

        return fileName;
    }

    // --- Status, notices and signals ---------------------------------------------------------------------------

    private void SetStatus(BuiltInEngineStatus status)
    {
        var previous = Volatile.Read(ref _status);
        if (previous with { Since = null } == status with { Since = null })
        {
            return;
        }

        Volatile.Write(ref _status, status with { Since = _time.GetUtcNow() });
        Interlocked.Exchange(ref _pulse, NewSignal()).TrySetResult();
        SafeEvents.Raise(StatusChanged, this, _logger, LogLevel.Warning, "A video engine status handler failed.");
    }

    private void RaiseConnected(EngineConnection connection) =>
        SafeEvents.Raise(Connected, this, connection, _logger, LogLevel.Warning, "A video engine connection handler failed.");

    private void RaiseNotice(EngineNoticeLevel level, string message)
    {
        var notice = new EngineNotice(level, message, _time.GetUtcNow());
        lock (_recentNotices)
        {
            _recentNotices.Add(notice);
            if (_recentNotices.Count > MaxRecentNotices)
            {
                _recentNotices.RemoveAt(0);
            }
        }

        _logger.Log(level switch { EngineNoticeLevel.Error => LogLevel.Error, EngineNoticeLevel.Warning => LogLevel.Warning, _ => LogLevel.Information }, "Video engine: {Message}", message);
        SafeEvents.Raise(Notice, this, notice, _logger, LogLevel.Warning, "A video engine notice handler failed.");
    }

    private void OnInputsChanged(object? sender, EventArgs e) => Wake();

    private void Wake() => Interlocked.Exchange(ref _wake, NewSignal()).TrySetResult();

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private sealed class RunningEngine(IEngineProcess process, EngineChannel channel, DateTimeOffset startedAt)
    {
        private int _streamActive;
        private int _streamStops;

        public IEngineProcess Process { get; } = process;

        public EngineChannel Channel { get; } = channel;

        public DateTimeOffset StartedAt { get; } = startedAt;

        public EngineConnection Connection { get; set; } = null!;

        public bool StreamActive
        {
            get => Volatile.Read(ref _streamActive) != 0;
            set => Volatile.Write(ref _streamActive, value ? 1 : 0);
        }

        /// <summary>How many times the engine said the stream was stopping or stopped.</summary>
        public int StreamStops => Volatile.Read(ref _streamStops);

        /// <summary>The stream is stopping or stopped, so a start that was waiting for it to show up has ended.</summary>
        public void NoteStreamStopped()
        {
            Interlocked.Increment(ref _streamStops);
            // Null while the engine is still being set up: no stream has been put back on air yet.
            Connection?.ResumedStart?.Dispose();
        }
    }

    private sealed class PauseHandle(EngineSupervisor owner) : IAsyncDisposable
    {
        private int _released;

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                Interlocked.Decrement(ref owner._pauseCount);
                owner.Wake();
            }

            return ValueTask.CompletedTask;
        }
    }
}
