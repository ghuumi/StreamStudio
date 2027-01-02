using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using StreamStudio.Core.Engine;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Tests.Obs;
using StreamStudio.Core.Tools;
using StreamStudio.Engine.Contracts;
using StreamStudio.Engine.Contracts.Ipc;

namespace StreamStudio.Core.Tests.Engine;

public sealed class EngineSupervisorTests
{
    private const string Starting = "Starting the video engine…";
    private const string Restarting = "Restarting the video engine…";
    private const string NotDownloaded = "The video engine isn't downloaded yet. Open Setup to download it.";
    private const string ScenesBack = "The video engine stopped unexpectedly and was restarted. Your scenes are back.";
    private const string LiveAgain = "The video engine stopped unexpectedly and was restarted. Your scenes are back and you're live again; viewers may have seen a short pause.";
    private static readonly TimeSpan Long = TimeSpan.FromMinutes(5);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- Starting --------------------------------------------------------------------------------------------------

    [Fact]
    public async Task StartsTheEngineAndConnects()
    {
        await using var harness = new EngineTestHarness();

        var connection = await harness.StartRunningAsync();

        Assert.Equal([Status(BuiltInEngineState.Starting, Starting), Running()], History(harness));
        Assert.Same(connection, harness.Supervisor.Current);
        Assert.Same(connection, Assert.Single(harness.Connections));
        Assert.NotNull(harness.Supervisor.Status.Since);
        Assert.Empty(harness.Notices);
        Assert.Equal(1, harness.Files.Calls);
        Assert.Equal("32.2.2", connection.Info.ObsVersion);
        Assert.Equal(1, connection.Info.SceneCount);
        Assert.False(connection.TryClaimDefaultSetup());
        Assert.Contains(harness.Logger.Messages, m => m.StartsWith("Information: The video engine is running (process ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task HandlersThatThrowAreLoggedAsWarningsAndSkipTheHandlersAfterThem()
    {
        await using var harness = new EngineTestHarness();
        var later = 0;
        harness.Supervisor.StatusChanged += (sender, _) =>
        {
            Assert.Same(harness.Supervisor, sender);
            throw new InvalidOperationException("The status page broke.");
        };
        harness.Supervisor.StatusChanged += (_, _) => Interlocked.Increment(ref later);
        harness.Supervisor.Connected += (_, _) => throw new InvalidOperationException("The connection page broke.");
        harness.Supervisor.Connected += (_, _) => Interlocked.Increment(ref later);

        await harness.StartRunningAsync();
        // Connected reaches the harness's own handler first, so the one that throws may still be on its way to the log.
        await harness.WaitUntilAsync(
            () => harness.Logger.Messages.Any(m => m.StartsWith("Warning: A video engine connection handler failed.", StringComparison.Ordinal)),
            "the connection handler's failure to be logged");

        Assert.Equal([Status(BuiltInEngineState.Starting, Starting), Running()], History(harness));
        Assert.Equal(0, Volatile.Read(ref later));
        Assert.Contains(harness.Logger.Messages, m => m.StartsWith("Warning: A video engine status handler failed.", StringComparison.Ordinal) && m.Contains("The status page broke.", StringComparison.Ordinal));
        Assert.Contains(harness.Logger.Messages, m => m.StartsWith("Warning: A video engine connection handler failed.", StringComparison.Ordinal) && m.Contains("The connection page broke.", StringComparison.Ordinal));
    }

    [Fact]
    public void WaitsHalfASecondThenTwoFiveTenAndThirtySecondsBeforeRestartsInARow() =>
        Assert.Equal(
            [TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)],
            new EngineSupervisorOptions().RestartDelays);

    [Fact]
    public async Task EachRestartInARowWaitsTheNextStepAndTheLastStepRepeats()
    {
        await using var harness = new EngineTestHarness(EngineTestHarness.DefaultOptions with { RestartDelays = [TimeSpan.FromMilliseconds(10), Long] });
        await harness.StartRunningAsync();

        harness.Launcher.Latest!.Crash();
        await harness.WaitForRunningEngineAsync(2);
        harness.Launcher.Latest!.Crash();
        await harness.WaitForStateAsync(BuiltInEngineState.Restarting);
        await Task.Delay(300, Ct);

        Assert.Equal(2, harness.Launcher.Started.Count);
        Assert.Equal(BuiltInEngineState.Restarting, harness.Supervisor.Status.State);
    }

    [Fact]
    public async Task LaunchesTheEngineFromTheRuntimeFolderWithItsArguments()
    {
        await using var harness = new EngineTestHarness();

        await harness.StartRunningAsync();

        var launch = Assert.Single(harness.Launcher.Started).Launch;
        var bin = Path.Combine(@"C:\fake\obs-runtime", "bin", "64bit");
        Assert.Equal(Path.Combine(bin, EngineHostFiles.ExecutableName), launch.ExecutablePath);
        Assert.Equal(bin, launch.WorkingDirectory);
        Assert.Equal(4, launch.Arguments.Count);
        Assert.Matches(@"^--ss-pipe=StreamStudio\.Engine\.\d+\.[0-9a-f]{32}$", launch.Arguments[0]);
        Assert.Equal("--ss-parent=" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture), launch.Arguments[1]);
        Assert.Equal("--ss-data=" + harness.Paths.EngineCacheDir, launch.Arguments[2]);
        Assert.Equal("--ss-logs=" + harness.Paths.LogsDir, launch.Arguments[3]);
        Assert.True(Directory.Exists(harness.Paths.EngineDir));
        Assert.True(Directory.Exists(harness.Paths.EngineBackupsDir));
        Assert.True(Directory.Exists(harness.Paths.EngineCacheDir));
        Assert.True(Directory.Exists(harness.Paths.LogsDir));
    }

    [Fact]
    public async Task TellsTheEngineWhereItsScenesAreAndWhereToStream()
    {
        await using var harness = new EngineTestHarness();

        await harness.StartRunningAsync();

        var engine = harness.Launcher.Latest!;
        var data = engine.InitializeData!.Value;
        Assert.Equal(EngineProtocol.Version, data.GetProperty("protocolVersion").GetInt32());
        Assert.Equal(harness.Paths.EngineScenesFile, data.GetProperty("collection").GetProperty("path").GetString());
        Assert.Equal(harness.Paths.EngineBackupsDir, data.GetProperty("collection").GetProperty("backupDirectory").GetString());
        Assert.Equal(harness.Paths.EngineSettingsFile, data.GetProperty("settingsPath").GetString());
        Assert.False(data.GetProperty("audio").GetProperty("createDefaults").GetBoolean());
        Assert.Equal(ObsEventSubscriptions.Default, data.GetProperty("eventSubscriptions").GetInt32());
        Assert.Equal("rtmp://127.0.0.1:1935", data.GetProperty("stream").GetProperty("server").GetString());
        Assert.Equal(TestRelay.StreamKey, data.GetProperty("stream").GetProperty("key").GetString());
        Assert.Equal(ObsEventSubscriptions.Default, engine.Subscriptions);
        Assert.Equal([EngineProtocol.Initialize], engine.RequestTypes);
        Assert.DoesNotContain("fakefakefake", harness.Logger.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PassesOnVerboseLoggingAndAudioDefaults()
    {
        await using var harness = new EngineTestHarness(EngineTestHarness.DefaultOptions with { Verbose = true, CreateAudioDefaults = true });

        await harness.StartRunningAsync();

        var engine = harness.Launcher.Latest!;
        Assert.Equal(5, engine.Launch.Arguments.Count);
        Assert.Equal("--ss-verbose", engine.Launch.Arguments[^1]);
        Assert.True(engine.InitializeData!.Value.GetProperty("audio").GetProperty("createDefaults").GetBoolean());
    }

    [Fact]
    public async Task OnlyTheFirstCallerSetsUpAFreshSceneCollection()
    {
        await using var harness = new EngineTestHarness();
        harness.Launcher.DefaultPlan = new FakeEnginePlan { CreatedDefaultCollection = true };

        var connection = await harness.StartRunningAsync();

        Assert.True(connection.Info.CreatedDefaultCollection);
        Assert.True(connection.TryClaimDefaultSetup());
        Assert.False(connection.TryClaimDefaultSetup());
    }

    [Fact]
    public async Task IsOffUntilStarted()
    {
        await using var harness = new EngineTestHarness();

        var ex = await Assert.ThrowsAsync<EngineUnavailableException>(() => harness.Supervisor.GetConnectionAsync(Ct));

        Assert.Equal("The built-in video engine is off.", ex.Message);
        Assert.False(ex.Permanent);
        Assert.Equal(BuiltInEngineStatus.Off, WithoutTime(harness.Supervisor.Status));
        Assert.Null(harness.Supervisor.Current);
        Assert.Empty(harness.Launcher.Started);
    }

    // --- Crashes and restarts --------------------------------------------------------------------------------------

    [Fact]
    public async Task RestartsTheEngineAfterACrashAndSaysSo()
    {
        await using var harness = new EngineTestHarness();
        var first = await harness.StartRunningAsync();
        var engine1 = harness.Launcher.Latest!;

        engine1.Crash();
        var engine2 = await harness.WaitForRunningEngineAsync(2);
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal(
            [
                Status(BuiltInEngineState.Starting, Starting),
                Running(),
                Status(BuiltInEngineState.Restarting, "The video engine crashed. Starting it again…"),
                Status(BuiltInEngineState.Restarting, Restarting),
                Running(restarts: 1),
            ],
            History(harness));
        Assert.True(engine1.Disposed);
        Assert.False(engine1.Killed);
        Assert.False(first.IsOpen);
        Assert.NotSame(first, harness.Supervisor.Current);
        Assert.Equal(2, harness.Connections.Count);
        Assert.Equal(2, harness.Files.Calls);
        Assert.Equal([EngineProtocol.Initialize], engine2.RequestTypes);
        Assert.False(engine2.Streaming);
        Assert.Equal([$"Warning: {ScenesBack}"], Describe(harness.Notices));
        Assert.Contains(harness.Logger.Messages, m => m.StartsWith("Warning: The video engine stopped unexpectedly (exit code 30).", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SavesAReportWithTheEnginesLastWordsWhenItStops()
    {
        await using var harness = new EngineTestHarness(withCrashReports: true);
        await harness.StartRunningAsync();

        harness.Launcher.Latest!.ErrorTail = "pipe exploded at frame 12";
        harness.Launcher.Latest!.Crash();
        await harness.WaitForRunningEngineAsync(2);

        var report = Assert.Single(harness.CrashReports!.List());
        var text = await File.ReadAllTextAsync(report.Path);
        Assert.Contains("video engine", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("pipe exploded at frame 12", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CountsRestarts()
    {
        await using var harness = new EngineTestHarness();
        await harness.StartRunningAsync();

        harness.Launcher.Latest!.Crash();
        await harness.WaitForRunningEngineAsync(2);
        harness.Launcher.Latest!.Crash();
        await harness.WaitForRunningEngineAsync(3);

        Assert.Equal(2, harness.Supervisor.Status.Restarts);
        Assert.Equal([0, 0, 0, 0, 1, 1, 1, 2], harness.StatusHistory.Select(s => s.Restarts));
    }

    [Theory]
    [InlineData(EngineExitCodes.Ok, "The video engine stopped unexpectedly. Starting it again…")]
    [InlineData(EngineExitCodes.Crashed, "The video engine crashed. Starting it again…")]
    [InlineData(EngineExitCodes.IpcFailed, "The video engine lost contact with Stream Studio. Starting it again…")]
    [InlineData(77, "The video engine stopped unexpectedly (code 77). Starting it again…")]
    public async Task SaysWhyTheEngineStopped(int exitCode, string expected)
    {
        await using var harness = new EngineTestHarness(EngineTestHarness.DefaultOptions with { RestartDelays = [Long] });
        await harness.StartRunningAsync();

        harness.Launcher.Latest!.Exit(exitCode);
        var status = await harness.WaitForStateAsync(BuiltInEngineState.Restarting);

        Assert.Equal(expected, status.Message);
        Assert.Null(harness.Supervisor.Current);
        Assert.Empty(harness.Notices);
    }

    [Fact]
    public async Task GetConnectionWaitsForTheRestartedEngine()
    {
        await using var harness = new EngineTestHarness(EngineTestHarness.DefaultOptions with { RestartDelays = [TimeSpan.FromMilliseconds(300)] });
        var first = await harness.StartRunningAsync();
        harness.Launcher.Latest!.Crash();
        // The restart is only 300 ms away, so on a busy machine the new engine can be running before a poll sees
        // Restarting. The history always has it.
        await harness.WaitUntilAsync(() => harness.StatusHistory.Any(s => s.State == BuiltInEngineState.Restarting), "the engine to be Restarting");

        var connection = await harness.ConnectionAsync();

        Assert.NotSame(first, connection);
        Assert.True(connection.IsOpen);
        Assert.Same(harness.Supervisor.Current, connection);
        Assert.Equal(2, harness.Launcher.Started.Count);
    }

    [Fact]
    public async Task StopsTryingWhenTheEngineReportsTheWrongVersion()
    {
        await using var harness = new EngineTestHarness();
        await harness.StartRunningAsync();

        harness.Launcher.Latest!.Crash(EngineExitCodes.VersionMismatch);
        var failed = await harness.WaitForStateAsync(BuiltInEngineState.Failed);
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal(EngineExitCodes.Describe(EngineExitCodes.VersionMismatch), failed.Message);
        Assert.Equal([$"Error: {failed.Message}"], Describe(harness.Notices));
        Assert.Single(harness.Launcher.Started);
        Assert.Null(harness.Supervisor.Current);
        var ex = await Assert.ThrowsAsync<EngineUnavailableException>(() => harness.Supervisor.GetConnectionAsync(Ct));
        Assert.True(ex.Permanent);
        Assert.Equal(failed.Message, ex.Message);
    }

    // --- Going live again ------------------------------------------------------------------------------------------

    [Fact]
    public async Task GoesLiveAgainAfterACrashWhileLive()
    {
        await using var harness = new EngineTestHarness();
        var connection = await harness.StartRunningAsync();
        await StartStreamAsync(connection);

        harness.Launcher.Latest!.Crash();
        var engine2 = await harness.WaitForRunningEngineAsync(2);
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal([EngineProtocol.Initialize, "StartStream"], engine2.RequestTypes);
        Assert.True(engine2.Streaming);
        Assert.Equal([$"Warning: {LiveAgain}"], Describe(harness.Notices));
        Assert.Equal(1, harness.Supervisor.Status.Restarts);
    }

    [Fact]
    public async Task A_closed_activity_gate_prevents_an_engine_restart_from_resuming_streaming()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var activity = new StudioActivity(services);
        await using var harness = new EngineTestHarness(activityGate: activity);
        var connection = await harness.StartRunningAsync();
        await StartStreamAsync(connection);
        var block = activity.BlockNewStarts();
        block.Commit();
        block.Dispose();

        harness.Launcher.Latest!.Crash();
        var engine2 = await harness.WaitForRunningEngineAsync(2);
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal([EngineProtocol.Initialize], engine2.RequestTypes);
        Assert.False(engine2.Streaming);
    }

    [Fact]
    public async Task A_stream_put_back_on_air_stays_pending_until_the_engine_says_it_stopped()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var activity = new StudioActivity(services);
        await using var harness = new EngineTestHarness(activityGate: activity);
        // The second engine accepts going live again, but its output is still connecting: it says nothing more.
        harness.Launcher.Enqueue(
            new FakeEnginePlan(),
            new FakeEnginePlan { Extra = (type, _) => type == "StartStream" ? (true, EngineStatus.Success, null, null) : null });
        var connection = await harness.StartRunningAsync();
        await StartStreamAsync(connection);

        harness.Launcher.Latest!.Crash();
        await harness.WaitForRunningEngineAsync(2);
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal(StudioBusy.Streaming, PendingStarts(activity));

        Assert.True(harness.Launcher.Latest!.SendEvent("StreamStateChanged", new JsonObject { ["outputActive"] = false, ["outputState"] = "OBS_WEBSOCKET_OUTPUT_STOPPED" }));
        await harness.WaitUntilAsync(() => PendingStarts(activity) == StudioBusy.Nothing, "the stopped stream to stop being pending");
    }

    [Fact]
    public async Task SaysPlainlyWhenItCouldNotGoLiveAgain()
    {
        await using var harness = new EngineTestHarness();
        harness.Launcher.Enqueue(new FakeEnginePlan(), new FakeEnginePlan { StartStreamFailure = "Relay is down" });
        var connection = await harness.StartRunningAsync();
        await StartStreamAsync(connection);

        harness.Launcher.Latest!.Crash();
        var engine2 = await harness.WaitForRunningEngineAsync(2);
        await WaitForNoticesAsync(harness, 1);

        Assert.False(engine2.Streaming);
        Assert.True(harness.Supervisor.Status.IsRunning);
        Assert.Equal(
            ["Error: The video engine stopped unexpectedly and was restarted, but it couldn't go live again: Relay is down. Press Go Live to try again."],
            Describe(harness.Notices));
    }

    [Fact]
    public async Task DoesNotGoLiveAgainAfterTheStreamWasStopped()
    {
        await using var harness = new EngineTestHarness();
        var connection = await harness.StartRunningAsync();
        await connection.Channel.RequestAsync("StartStream", cancellationToken: Ct);
        await connection.Channel.RequestAsync("StopStream", cancellationToken: Ct);
        await connection.Channel.RequestAsync("GetStreamStatus", cancellationToken: Ct);

        harness.Launcher.Latest!.Crash();
        var engine2 = await harness.WaitForRunningEngineAsync(2);
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal([EngineProtocol.Initialize], engine2.RequestTypes);
        Assert.False(engine2.Streaming);
        Assert.Equal([$"Warning: {ScenesBack}"], Describe(harness.Notices));
    }

    [Fact]
    public async Task DoesNotGoLiveAgainWhenTheRestartTookTooLong()
    {
        await using var harness = new EngineTestHarness(EngineTestHarness.DefaultOptions with { ResumeWindow = TimeSpan.Zero });
        var connection = await harness.StartRunningAsync();
        await StartStreamAsync(connection);

        harness.Launcher.Latest!.Crash();
        var engine2 = await harness.WaitForRunningEngineAsync(2);
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal([EngineProtocol.Initialize], engine2.RequestTypes);
        Assert.False(engine2.Streaming);
        Assert.Equal([$"Warning: {ScenesBack}"], Describe(harness.Notices));
    }

    // --- Engines that don't start ----------------------------------------------------------------------------------

    [Fact]
    public async Task StopsTryingWhenTheEngineFilesAreBrokenUntilAskedToTryAgain()
    {
        var broken = EngineExitCodes.Describe(EngineExitCodes.LibobsLoadFailed);
        await using var harness = new EngineTestHarness();
        harness.Launcher.Enqueue(new FakeEnginePlan { ExitBeforeConnect = EngineExitCodes.LibobsLoadFailed });
        await harness.StartAsync();

        var failed = await harness.WaitForStateAsync(BuiltInEngineState.Failed);
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal(broken, failed.Message);
        Assert.Equal([$"Error: {broken}"], Describe(harness.Notices));
        Assert.True(Assert.Single(harness.Launcher.Started).Disposed);
        var ex = await Assert.ThrowsAsync<EngineUnavailableException>(() => harness.Supervisor.GetConnectionAsync(Ct));
        Assert.True(ex.Permanent);
        Assert.Equal(broken, ex.Message);

        harness.Supervisor.Retry();
        await harness.WaitForRunningEngineAsync(2);

        Assert.Equal(
            [Status(BuiltInEngineState.Starting, Starting), Status(BuiltInEngineState.Failed, broken), Status(BuiltInEngineState.Starting, Starting), Running()],
            History(harness));
    }

    [Fact]
    public async Task GivesUpWhenItKeepsCrashingWhileStarting()
    {
        const string GaveUp = "The video engine crashed. It keeps happening, so Stream Studio stopped trying. Press Try again, or restart your PC if it keeps happening.";
        await using var harness = new EngineTestHarness(EngineTestHarness.DefaultOptions with { MaxFailures = 3 });
        harness.Launcher.DefaultPlan = new FakeEnginePlan { CrashDuringInitialize = EngineExitCodes.Crashed };
        await harness.StartAsync();

        var failed = await harness.WaitForStateAsync(BuiltInEngineState.Failed);
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal(GaveUp, failed.Message);
        Assert.Equal([$"Error: {GaveUp}"], Describe(harness.Notices));
        Assert.Equal(3, harness.Launcher.Started.Count);
        Assert.All(harness.Launcher.Started, engine => Assert.True(engine.Disposed));
        Assert.Equal(
            [
                BuiltInEngineState.Starting, BuiltInEngineState.Restarting, BuiltInEngineState.Starting,
                BuiltInEngineState.Restarting, BuiltInEngineState.Starting, BuiltInEngineState.Failed,
            ],
            harness.StatusHistory.Select(s => s.State));
        Assert.Equal("The video engine crashed. Starting it again…", harness.StatusHistory[1].Message);
        Assert.Equal(0, failed.Restarts);
    }

    [Fact]
    public async Task TriesAgainWhenTheEngineCannotStartThePicture()
    {
        await using var harness = new EngineTestHarness(EngineTestHarness.DefaultOptions with { RestartDelays = [Long] });
        harness.Launcher.Enqueue(new FakeEnginePlan { FailInitialize = (EngineStatus.RequestProcessingFailed, "Your graphics card couldn't start the picture") });
        await harness.StartAsync();

        var status = await harness.WaitForStateAsync(BuiltInEngineState.Restarting);

        Assert.Equal("Your graphics card couldn't start the picture. Starting it again…", status.Message);
        Assert.True(Assert.Single(harness.Launcher.Started).Disposed);
        Assert.Null(harness.Supervisor.Current);
        Assert.Empty(harness.Notices);
    }

    [Fact]
    public async Task EndsAnEngineThatNeverConnectsAndTriesAgain()
    {
        await using var harness = new EngineTestHarness(EngineTestHarness.DefaultOptions with { ConnectTimeout = TimeSpan.FromMilliseconds(300), RestartDelays = [Long] });
        harness.Launcher.Enqueue(new FakeEnginePlan { NeverConnect = true });
        await harness.StartAsync();

        var status = await harness.WaitForStateAsync(BuiltInEngineState.Restarting);

        Assert.Equal("The video engine didn't start in time. Starting it again…", status.Message);
        var engine = Assert.Single(harness.Launcher.Started);
        Assert.True(engine.Killed);
        Assert.True(engine.Disposed);
    }

    [Fact]
    public async Task TriesAgainWhenTheEngineTakesTooLongToStart()
    {
        await using var harness = new EngineTestHarness(EngineTestHarness.DefaultOptions with { InitializeTimeout = TimeSpan.FromMilliseconds(300), RestartDelays = [Long] });
        harness.Launcher.Enqueue(new FakeEnginePlan { NeverAnswerInitialize = true });
        await harness.StartAsync();

        var status = await harness.WaitForStateAsync(BuiltInEngineState.Restarting);

        Assert.Equal("The video engine took too long to start. Starting it again…", status.Message);
        Assert.True(Assert.Single(harness.Launcher.Started).Disposed);
    }

    [Fact]
    public async Task BrokenEngineFilesStopItWithTheirOwnWords()
    {
        const string Broken = "The video engine files are missing or damaged. Open Setup and download the video engine again.";
        await using var harness = new EngineTestHarness();
        harness.Files.Failure = new EngineUnavailableException(Broken) { Permanent = true };
        await harness.StartAsync();

        var failed = await harness.WaitForStateAsync(BuiltInEngineState.Failed);
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal(Broken, failed.Message);
        Assert.Equal([$"Error: {Broken}"], Describe(harness.Notices));
        Assert.Empty(harness.Launcher.Started);
    }

    [Fact]
    public async Task TriesAgainAfterAnUnexpectedProblemPreparingTheEngine()
    {
        await using var harness = new EngineTestHarness(EngineTestHarness.DefaultOptions with { RestartDelays = [Long] });
        harness.Files.Failure = new InvalidOperationException("boom");
        await harness.StartAsync();

        var status = await harness.WaitForStateAsync(BuiltInEngineState.Restarting);

        Assert.Equal("The video engine couldn't start. Starting it again…", status.Message);
        Assert.Empty(harness.Launcher.Started);
        Assert.Empty(harness.Notices);
        Assert.Contains(harness.Logger.Messages, m => m.StartsWith("Warning: The video engine couldn't start.", StringComparison.Ordinal) && m.Contains("boom", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ChangingTheEngineChoiceClearsAFailure()
    {
        await using var harness = new EngineTestHarness();
        harness.Files.Failure = new EngineUnavailableException("The video engine files are damaged.") { Permanent = true };
        await harness.StartAsync();
        await harness.WaitForStateAsync(BuiltInEngineState.Failed);

        harness.Files.Failure = null;
        harness.Settings.Update(s => s.VideoEngine = VideoEngineKind.OwnObs);
        await harness.WaitForStateAsync(BuiltInEngineState.Off);
        harness.Settings.Update(s => s.VideoEngine = VideoEngineKind.BuiltIn);

        await harness.WaitForRunningEngineAsync(1);
        Assert.Equal(0, harness.Supervisor.Status.Restarts);
    }

    // --- Pausing, switching and shutting down ----------------------------------------------------------------------

    [Fact]
    public async Task PausingClosesTheEngineUntilTheHandleIsDisposed()
    {
        const string Reason = "Repairing the video engine…";
        await using var harness = new EngineTestHarness();
        await harness.StartRunningAsync();
        var engine1 = harness.Launcher.Latest!;

        var pause = await harness.Supervisor.PauseAsync(Reason, Ct);

        Assert.Equal(Status(BuiltInEngineState.Off, Reason), WithoutTime(harness.Supervisor.Status));
        Assert.Null(harness.Supervisor.Current);
        Assert.True(engine1.ShutdownRequested);
        Assert.False(engine1.Killed);
        Assert.True(engine1.Disposed);
        var ex = await Assert.ThrowsAsync<EngineUnavailableException>(() => harness.Supervisor.GetConnectionAsync(Ct));
        Assert.Equal(Reason, ex.Message);
        Assert.False(ex.Permanent);

        await pause.DisposeAsync();
        await harness.WaitForRunningEngineAsync(2);

        Assert.Equal(
            [
                Status(BuiltInEngineState.Starting, Starting),
                Running(),
                Status(BuiltInEngineState.Stopping, "Closing the video engine…"),
                Status(BuiltInEngineState.Off, Reason),
                Status(BuiltInEngineState.Starting, Starting),
                Running(),
            ],
            History(harness));
        Assert.Empty(harness.Notices);
    }

    [Fact]
    public async Task PausingAFailedEngineClearsTheFailureSoItStartsAfresh()
    {
        const string Reason = "Copying your scenes from OBS…";
        await using var harness = new EngineTestHarness();
        harness.Launcher.Enqueue(new FakeEnginePlan { ExitBeforeConnect = EngineExitCodes.LibobsLoadFailed });
        await harness.StartAsync();
        await harness.WaitForStateAsync(BuiltInEngineState.Failed);

        var pause = await harness.Supervisor.PauseAsync(Reason, Ct);

        // Acknowledged by the loop: no stale Failed for GetConnectionAsync to give up on.
        Assert.Equal(Status(BuiltInEngineState.Off, Reason), WithoutTime(harness.Supervisor.Status));
        await pause.DisposeAsync();
        var connection = await harness.Supervisor.GetConnectionAsync(Ct).WaitAsync(TimeSpan.FromSeconds(10), Ct);

        Assert.True(connection.IsOpen);
        Assert.Equal(2, harness.Launcher.Started.Count);
    }

    [Fact]
    public async Task PausingRightAfterAStartIsRequestedWaitsForThatEngineToClose()
    {
        const string Reason = "Copying your scenes from OBS…";
        await using var harness = new EngineTestHarness();
        harness.Settings.Update(s => s.VideoEngine = null);
        await harness.StartAsync();
        await harness.WaitForStateAsync(BuiltInEngineState.Off);

        // Switching on wakes the loop to start an engine; the pause must not slip in before the loop notices it.
        harness.Settings.Update(s => s.VideoEngine = VideoEngineKind.BuiltIn);
        var pause = await harness.Supervisor.PauseAsync(Reason, Ct);

        Assert.Null(harness.Supervisor.Current);
        Assert.Equal(Status(BuiltInEngineState.Off, Reason), WithoutTime(harness.Supervisor.Status));
        Assert.All(harness.Launcher.Started, e => Assert.True(e.Disposed));
        var startedWhilePaused = harness.Launcher.Started.Count;
        await pause.DisposeAsync();
        await harness.WaitForRunningEngineAsync(startedWhilePaused + 1);
    }

    [Theory]
    [InlineData(VideoEngineKind.OwnObs)]
    [InlineData(null)]
    public async Task SwitchingAwayFromTheBuiltInEngineClosesIt(VideoEngineKind? choice)
    {
        await using var harness = new EngineTestHarness();
        await harness.StartRunningAsync();
        var engine1 = harness.Launcher.Latest!;

        harness.Settings.Update(s => s.VideoEngine = choice);
        var off = await harness.WaitForStateAsync(BuiltInEngineState.Off);

        Assert.Null(off.Message);
        Assert.True(engine1.ShutdownRequested);
        Assert.True(engine1.Disposed);
        var ex = await Assert.ThrowsAsync<EngineUnavailableException>(() => harness.Supervisor.GetConnectionAsync(Ct));
        Assert.Equal("The built-in video engine is off.", ex.Message);

        harness.Settings.Update(s => s.VideoEngine = VideoEngineKind.BuiltIn);
        await harness.WaitForRunningEngineAsync(2);
        Assert.Empty(harness.Notices);
    }

    [Fact]
    public async Task WaitsForTheEngineDownloadAndSaysWhy()
    {
        const string DownloadFailed = "The video engine didn't download. Check your internet connection, then try again.";
        await using var harness = new EngineTestHarness();
        harness.Tools.EngineRuntimeDirectory = null;
        harness.Tools.Status = harness.Tools.Status with { EngineState = ToolsState.NotInstalled };
        await harness.StartAsync();

        await harness.WaitForStateAsync(BuiltInEngineState.Off, s => s.Message == NotDownloaded);
        var ex = await Assert.ThrowsAsync<EngineUnavailableException>(() => harness.Supervisor.GetConnectionAsync(Ct));
        Assert.Equal(NotDownloaded, ex.Message);
        Assert.False(ex.Permanent);

        harness.Tools.Status = harness.Tools.Status with { EngineState = ToolsState.Installing };
        harness.Tools.RaiseChanged();
        await harness.WaitForStateAsync(BuiltInEngineState.Off, s => s.Message == "Downloading the video engine…");

        harness.Tools.Status = harness.Tools.Status with { EngineState = ToolsState.Failed, EngineError = DownloadFailed };
        harness.Tools.RaiseChanged();
        await harness.WaitForStateAsync(BuiltInEngineState.Off, s => s.Message == DownloadFailed);

        harness.Tools.EngineRuntimeDirectory = @"C:\fake\obs-runtime";
        harness.Tools.Status = harness.Tools.Status with { EngineState = ToolsState.Ready, EngineError = null };
        harness.Tools.RaiseChanged();
        await harness.WaitForRunningEngineAsync(1);

        Assert.Equal(
            [
                Status(BuiltInEngineState.Off, NotDownloaded),
                Status(BuiltInEngineState.Off, "Downloading the video engine…"),
                Status(BuiltInEngineState.Off, DownloadFailed),
                Status(BuiltInEngineState.Starting, Starting),
                Running(),
            ],
            History(harness));
        Assert.Empty(harness.Notices);
    }

    [Fact]
    public async Task ShutsTheEngineDownCleanly()
    {
        await using var harness = new EngineTestHarness();
        await harness.StartRunningAsync();
        var engine = harness.Launcher.Latest!;

        await harness.Supervisor.ShutdownAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(BuiltInEngineStatus.Off, WithoutTime(harness.Supervisor.Status));
        Assert.Null(harness.Supervisor.Current);
        Assert.True(engine.ShutdownRequested);
        Assert.False(engine.Killed);
        Assert.True(engine.Disposed);
        Assert.Contains("Information: The video engine was closed.", harness.Logger.Messages);
        Assert.DoesNotContain(harness.Logger.Messages, m => m.Contains("didn't close cleanly", StringComparison.Ordinal));
        var ex = await Assert.ThrowsAsync<EngineUnavailableException>(() => harness.Supervisor.GetConnectionAsync(Ct));
        Assert.Equal("The built-in video engine is off.", ex.Message);
    }

    [Fact]
    public async Task EndsAnEngineThatDoesNotCloseByItself()
    {
        await using var harness = new EngineTestHarness();
        harness.Launcher.DefaultPlan = new FakeEnginePlan { Hang = true };
        await harness.StartRunningAsync();
        var engine = harness.Launcher.Latest!;

        await harness.Supervisor.ShutdownAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(BuiltInEngineState.Off, harness.Supervisor.Status.State);
        Assert.True(engine.ShutdownRequested);
        Assert.True(engine.Killed);
        Assert.True(engine.Disposed);
        Assert.Contains(harness.Logger.Messages, m => m.StartsWith("Warning: The video engine didn't close cleanly.", StringComparison.Ordinal));
    }

    // --- Notices ---------------------------------------------------------------------------------------------------

    [Fact]
    public async Task PassesOnTheEnginesNotices()
    {
        await using var harness = new EngineTestHarness();
        await harness.StartRunningAsync();
        var engine = harness.Launcher.Latest!;

        Assert.True(engine.SendEvent(EngineProtocol.NoticeEvent, new JsonObject { ["level"] = "error", ["message"] = "   " }));
        Assert.True(engine.SendEvent(EngineProtocol.NoticeEvent, new JsonObject { ["level"] = "info" }));
        Assert.True(engine.SendEvent(EngineProtocol.NoticeEvent, new JsonObject { ["level"] = "error", ["message"] = "Your camera stopped working." }));
        Assert.True(engine.SendEvent(EngineProtocol.NoticeEvent, new JsonObject { ["level"] = "info", ["message"] = "Your scenes were saved." }));
        Assert.True(engine.SendEvent(EngineProtocol.NoticeEvent, new JsonObject { ["message"] = "A source couldn't load." }));
        Assert.True(engine.SendEvent(EngineProtocol.NoticeEvent, new JsonObject { ["level"] = "warning", ["message"] = "Your microphone is muted." }));
        await WaitForNoticesAsync(harness, 4);

        string[] expected =
        [
            "Error: Your camera stopped working.",
            "Info: Your scenes were saved.",
            "Warning: A source couldn't load.",
            "Warning: Your microphone is muted.",
        ];
        Assert.Equal(expected, Describe(harness.Notices));
        Assert.Equal(expected, Describe(harness.Supervisor.RecentNotices));
        Assert.Contains("Error: Video engine: Your camera stopped working.", harness.Logger.Messages);
    }

    [Fact]
    public async Task KeepsOnlyTheLastTenNotices()
    {
        await using var harness = new EngineTestHarness();
        await harness.StartRunningAsync();
        var engine = harness.Launcher.Latest!;

        for (var i = 1; i <= 12; i++)
        {
            engine.SendEvent(EngineProtocol.NoticeEvent, new JsonObject { ["level"] = "info", ["message"] = $"Notice {i}" });
        }

        await WaitForNoticesAsync(harness, 12);

        Assert.Equal(Enumerable.Range(3, 10).Select(i => $"Notice {i}"), harness.Supervisor.RecentNotices.Select(n => n.Message));
    }

    [Fact]
    public async Task SaysWhenItLoadedABackupAndPassesOnStartupNotices()
    {
        await using var harness = new EngineTestHarness();
        harness.Launcher.DefaultPlan = new FakeEnginePlan { FromBackup = "scenes-20250102-030405.json", Notices = ["Camera not found: pick your camera."] };

        await harness.StartRunningAsync();
        await WaitForNoticesAsync(harness, 2);

        var when = new DateTime(2025, 1, 2, 3, 4, 5).ToString("g", CultureInfo.CurrentCulture);
        Assert.Equal(
            [
                $"Warning: Your scenes file couldn't be read, so Stream Studio loaded the backup from {when}.",
                "Warning: Camera not found: pick your camera.",
            ],
            Describe(harness.Notices));
    }

    [Fact]
    public async Task NamesABackupItCannotDate()
    {
        await using var harness = new EngineTestHarness();
        harness.Launcher.DefaultPlan = new FakeEnginePlan { FromBackup = "weird.json" };

        await harness.StartRunningAsync();
        await WaitForNoticesAsync(harness, 1);

        Assert.Equal(["Warning: Your scenes file couldn't be read, so Stream Studio loaded the backup from weird.json."], Describe(harness.Notices));
    }

    // --- Helpers ---------------------------------------------------------------------------------------------------

    private static BuiltInEngineStatus Status(BuiltInEngineState state, string? message) => new(state, message);

    private static BuiltInEngineStatus Running(int restarts = 0) =>
        new(BuiltInEngineState.Running, null) { ObsVersion = "32.2.2", VideoEncoder = "obs_x264", Restarts = restarts };

    private static BuiltInEngineStatus WithoutTime(BuiltInEngineStatus status) => status with { Since = null };

    private static BuiltInEngineStatus[] History(EngineTestHarness harness) => harness.StatusHistory.Select(WithoutTime).ToArray();

    private static string[] Describe(IEnumerable<EngineNotice> notices) => notices.Select(n => $"{n.Level}: {n.Message}").ToArray();

    private static Task WaitForNoticesAsync(EngineTestHarness harness, int count) =>
        harness.WaitUntilAsync(() => harness.Notices.Count >= count, $"{count} notice(s) (got: {string.Join(" | ", Describe(harness.Notices))})");

    private static StudioBusy PendingStarts(StudioActivity activity)
    {
        using var block = activity.BlockNewStarts();
        return block.PendingStarts;
    }

    /// <summary>Goes live on the engine, then waits until the supervisor has seen the stream start.</summary>
    private static async Task StartStreamAsync(EngineConnection connection)
    {
        await connection.Channel.RequestAsync("StartStream", cancellationToken: Ct);

        // Events and answers arrive in order: once this is answered, the StreamStateChanged event was handled.
        await connection.Channel.RequestAsync("GetStreamStatus", cancellationToken: Ct);
    }
}
