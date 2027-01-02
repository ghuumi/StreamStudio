#pragma warning disable CS0067
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Engine;
using StreamStudio.Core.Tests.Storage;
using StreamStudio.Engine.Contracts.Ipc;

namespace StreamStudio.Core.Tests.Obs;

public sealed class ObsControllerTests
{
    [Fact]
    public void AuthHashMatchesKnownVector()
    {
        var expected = Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("secret" + "salt"))) + "challenge")));
        Assert.Equal(expected, ObsWebSocketClient.ComputeAuthentication("secret", "salt", "challenge"));
    }

    [Fact]
    public async Task ConnectRefreshesStatusAndMatchesRelaySettings()
    {
        await using var server = await FakeObsServer.StartAsync();
        var controller = CreateController(server.Port);
        var status = await controller.ConnectAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ObsConnectionState.Connected, status.State);
        Assert.True(status.StreamSettingsMatch);
        Assert.False(status.Streaming);
        Assert.Equal(1920, status.CanvasWidth);
    }

    [Theory]
    [InlineData("rtmp://localhost:1935/", "stream-123?expire=1700000000&sign=fakefakefake", "rtmp_custom", true)]
    [InlineData("rtmp://127.0.0.1:1935", "stream-123?expire=1700000000&sign=fakefakefake", "rtmp_custom", true)]
    [InlineData("rtmp://127.0.0.1:1935", "wrong", "rtmp_custom", false)]
    [InlineData("rtmp://127.0.0.1:1935", "stream-123?expire=1700000000&sign=fakefakefake", "other", false)]
    public async Task StreamSettingsMatchRules(string serverUrl, string key, string serviceType, bool expected)
    {
        await using var server = await FakeObsServer.StartAsync(initialServer: serverUrl, initialKey: key, serviceType: serviceType);
        var controller = CreateController(server.Port);
        var status = await controller.ConnectAsync(TestContext.Current.CancellationToken);
        Assert.Equal(expected, status.StreamSettingsMatch);
    }

    [Theory]
    [InlineData(false, "browser_source", "http://127.0.0.1:17645/overlay?token=fake", false)]
    [InlineData(true, "image_source", "http://127.0.0.1:17645/overlay?token=fake", false)]
    [InlineData(true, "browser_source", "http://old.example/overlay", false)]
    [InlineData(true, "browser_source", "http://127.0.0.1:17645/overlay?token=fake", true)]
    public async Task OverlayInstalledRules(bool exists, string kind, string url, bool expected)
    {
        await using var server = await FakeObsServer.StartAsync(overlay: exists, overlayKind: kind, overlayUrl: url);
        var controller = CreateController(server.Port);
        var status = await controller.ConnectAsync(TestContext.Current.CancellationToken);
        Assert.Equal(expected, status.OverlayInstalled);
    }

    [Fact]
    public async Task WrongPasswordReturnsFriendlyFailure()
    {
        await using var server = await FakeObsServer.StartAsync(authPassword: "right");
        var secrets = new FakeSecrets();
        secrets.Set(SecretNames.ObsPassword, "wrong");
        var controller = CreateController(server.Port, secrets: secrets);
        var status = await controller.ConnectAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ObsConnectionState.Failed, status.State);
        Assert.StartsWith("Wrong OBS WebSocket password", status.Error);
    }

    [Fact]
    public async Task TestConnectionDoesNotTouchMainConnection()
    {
        await using var server = await FakeObsServer.StartAsync();
        var controller = CreateController(server.Port);
        var status = await controller.TestConnectionAsync("127.0.0.1", server.Port, null, TestContext.Current.CancellationToken);
        Assert.Equal(ObsConnectionState.Connected, status.State);
        Assert.Equal(ObsConnectionState.Disconnected, controller.Status.State);
    }

    [Fact]
    public async Task SetupBacksUpOnceAndConfiguresObs()
    {
        await using var server = await FakeObsServer.StartAsync();
        var secrets = new FakeSecrets();
        var controller = CreateController(server.Port, secrets: secrets);
        await controller.ConnectAsync(TestContext.Current.CancellationToken);
        var result = await controller.SetUpAsync(new ObsSetupOptions(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.Success);
        Assert.True(secrets.Has(SecretNames.ObsBackup));
        var backup = secrets.Get(SecretNames.ObsBackup);
        await controller.SetUpAsync(new ObsSetupOptions(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(backup, secrets.Get(SecretNames.ObsBackup));
        Assert.Contains(server.Requests, r => r == "SetStreamServiceSettings");
        Assert.Contains(server.Requests, r => r == "SetInputAudioMonitorType");
    }

    [Fact]
    public async Task SetupPutsTheOverlayInTheFirstSceneWhenObsHasNoProgramScene()
    {
        // In Studio Mode, OBS can answer that there's no program scene (null).
        await using var server = await FakeObsServer.StartAsync(configure: s =>
        {
            s.AddScene("BRB");
            s.StudioMode = true;
            s.ProgramScene = null;
        });
        var controller = CreateController(server.Port);
        await controller.ConnectAsync(TestContext.Current.CancellationToken);

        var result = await controller.SetUpAsync(new ObsSetupOptions(), cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Contains(server.Scenes.Single(s => s.Name == "Scene").Items, item => item.SourceName == FakeObsServer.OverlayName);
        Assert.DoesNotContain(server.Scenes.Single(s => s.Name == "BRB").Items, item => item.SourceName == FakeObsServer.OverlayName);
    }

    [Fact]
    public async Task SetupRefusesWhileStreaming()
    {
        await using var server = await FakeObsServer.StartAsync(streaming: true);
        var controller = CreateController(server.Port);
        await controller.ConnectAsync(TestContext.Current.CancellationToken);
        var result = await controller.SetUpAsync(new ObsSetupOptions(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(result.Success);
        Assert.Contains(result.Steps, s => s.Id == "check" && s.State == ObsSetupStepState.Failed);
    }

    [Fact]
    public async Task StartStopThrowWhenDisconnected()
    {
        var controller = CreateController(9);
        await Assert.ThrowsAsync<ObsException>(() => controller.StartStreamingAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObsException>(() => controller.StopStreamingAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SetupWhenNotConnectedReturnsFailedResult()
    {
        var controller = CreateController(9);
        var result = await controller.SetUpAsync(new ObsSetupOptions(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(result.Success);
        Assert.Equal(ObsSetupStepState.Failed, result.Steps[0].State);
        Assert.Equal("Stream Studio isn't connected to OBS. Open OBS, then click Connect.", result.Steps[0].Detail);
        Assert.All(result.Steps.Skip(1), step => Assert.Equal(ObsSetupStepState.Skipped, step.State));
    }

    [Fact]
    public async Task AutoConnectKeepsAuthenticationFailuresVisible()
    {
        await using var server = await FakeObsServer.StartAsync(authPassword: "right");
        var secrets = new FakeSecrets();
        secrets.Set(SecretNames.ObsPassword, "wrong");
        var controller = CreateController(server.Port, secrets: secrets);
        var status = await controller.AutoConnectAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ObsConnectionState.Failed, status.State);
        Assert.Equal(ObsConnectFailureKind.WrongPassword, controller.LastConnectFailure);
    }

    [Fact]
    public async Task AutoConnectQuietOnlyForUnreachableObs()
    {
        var controller = CreateController(9, options: new ObsWebSocketOptions { ConnectTimeout = TimeSpan.FromMilliseconds(50) });
        var seen = new List<ObsConnectionState>();
        controller.StatusChanged += (_, _) => seen.Add(controller.Status.State);
        var status = await controller.AutoConnectAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ObsConnectionState.Disconnected, status.State);
        Assert.Equal("Waiting for OBS…", status.Error);
        Assert.DoesNotContain(ObsConnectionState.Connecting, seen);
        Assert.DoesNotContain(ObsConnectionState.Failed, seen);
    }

    [Fact]
    public async Task RestoreBackupHandlesHappyPathMalformedAndMissing()
    {
        await using var server = await FakeObsServer.StartAsync();
        var secrets = new FakeSecrets();
        var controller = CreateController(server.Port, secrets);
        Assert.False(await controller.RestoreBackupAsync(TestContext.Current.CancellationToken));
        await controller.ConnectAsync(TestContext.Current.CancellationToken);
        secrets.Set(SecretNames.ObsBackup, "{bad");
        Assert.False(await controller.RestoreBackupAsync(TestContext.Current.CancellationToken));
        secrets.Set(SecretNames.ObsBackup, """{}""");
        Assert.False(await controller.RestoreBackupAsync(TestContext.Current.CancellationToken));
        secrets.Set(SecretNames.ObsBackup, "{ \"streamServiceType\": \"rtmp_custom\", \"streamServiceSettings\": { \"server\": \"rtmp://old.example/app\", \"key\": \"old-key\" } }");
        Assert.True(await controller.RestoreBackupAsync(TestContext.Current.CancellationToken));
        Assert.Contains("SetStreamServiceSettings", server.Requests);
    }

    [Fact]
    public async Task StartStopStreamingSuccessPathRefreshesStatus()
    {
        await using var server = await FakeObsServer.StartAsync();
        var controller = CreateController(server.Port);
        await controller.ConnectAsync(TestContext.Current.CancellationToken);
        await controller.StartStreamingAsync(TestContext.Current.CancellationToken);
        Assert.True(controller.Status.Streaming);
        await controller.StopStreamingAsync(TestContext.Current.CancellationToken);
        Assert.False(controller.Status.Streaming);
    }

    [Fact]
    public async Task A_closed_activity_gate_prevents_an_in_app_stream_start()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var services = new ServiceCollection().BuildServiceProvider();
        var activity = new StudioActivity(services);
        var block = activity.BlockNewStarts();
        block.Commit();
        block.Dispose();
        var controller = CreateController(server.Port, activityGate: activity);
        await controller.ConnectAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => controller.StartStreamingAsync(TestContext.Current.CancellationToken));

        Assert.DoesNotContain(server.Requests, request => request == "StartStream");
    }

    [Fact]
    public async Task An_accepted_stream_start_stays_pending_until_the_output_has_started()
    {
        await using var obs = await FakeObsServer.StartAsync(obsVersion: "32.2.2");
        using var services = new ServiceCollection().BuildServiceProvider();
        var activity = new StudioActivity(services);
        await using var harness = new EngineTestHarness();
        harness.Launcher.Obs = obs;
        harness.Launcher.DefaultPlan = StillConnecting;
        await harness.StartAsync();
        await using var controller = NewEngineController(harness, activity, TimeSpan.FromSeconds(30));
        await controller.ConnectAsync(TestContext.Current.CancellationToken);

        await controller.StartStreamingAsync(TestContext.Current.CancellationToken);

        Assert.False(controller.Status.Streaming);
        Assert.Equal(StudioBusy.Streaming, PendingStarts(activity));

        Assert.True(harness.Launcher.Latest!.SendEvent("StreamStateChanged", new JsonObject { ["outputActive"] = true, ["outputState"] = "OBS_WEBSOCKET_OUTPUT_STARTED" }));
        await harness.WaitUntilAsync(() => PendingStarts(activity) == StudioBusy.Nothing, "the started stream to stop being pending");
        Assert.True(controller.Status.Streaming);
    }

    [Fact]
    public async Task An_accepted_stream_start_stops_being_pending_when_nothing_more_is_heard()
    {
        await using var obs = await FakeObsServer.StartAsync(obsVersion: "32.2.2");
        using var services = new ServiceCollection().BuildServiceProvider();
        var activity = new StudioActivity(services);
        await using var harness = new EngineTestHarness();
        harness.Launcher.Obs = obs;
        harness.Launcher.DefaultPlan = StillConnecting;
        await harness.StartAsync();
        await using var controller = NewEngineController(harness, activity, TimeSpan.FromSeconds(1));
        await controller.ConnectAsync(TestContext.Current.CancellationToken);

        await controller.StartStreamingAsync(TestContext.Current.CancellationToken);

        Assert.Equal(StudioBusy.Streaming, PendingStarts(activity));
        await harness.WaitUntilAsync(() => PendingStarts(activity) == StudioBusy.Nothing, "the start to stop being pending after the time limit");
    }

    [Fact]
    public async Task AdvancedOutputModeIsSkippedWithManualSteps()
    {
        await using var server = await FakeObsServer.StartAsync(advancedOutput: true);
        var controller = CreateController(server.Port);
        await controller.ConnectAsync(TestContext.Current.CancellationToken);
        var result = await controller.SetUpAsync(new ObsSetupOptions(), cancellationToken: TestContext.Current.CancellationToken);
        var output = Assert.Single(result.Steps, s => s.Id == "output");
        Assert.Equal(ObsSetupStepState.Skipped, output.State);
        Assert.Equal("OBS is using Advanced output mode, so change this by hand.", output.Detail);
        Assert.NotEmpty(result.ManualSteps);
    }

    [Fact]
    public async Task EveryDisconnectedListenerRunsEvenWhenOneThrowsAndTheStatusIsAnnouncedFirst()
    {
        await using var server = await FakeObsServer.StartAsync();
        var settings = new InMemorySettings(new AppSettings { Obs = new ObsSettings { Host = "127.0.0.1", Port = server.Port } });
        var log = new CaptureLogger<ObsController>();
        var controller = new ObsController(settings, new FakeSecrets(), new FakeRelay(), new FakeOverlay(), log, new ObsWebSocketOptions { ConnectTimeout = ObsTestFactory.ConnectTimeout });
        await controller.ConnectAsync(TestContext.Current.CancellationToken);
        var order = new System.Collections.Concurrent.ConcurrentQueue<string>();
        controller.StatusChanged += (_, _) => order.Enqueue("status " + controller.Status.State);
        controller.Disconnected += (sender, _) =>
        {
            Assert.Same(controller, sender);
            throw new InvalidOperationException("The page broke.");
        };
        controller.Disconnected += (_, _) => order.Enqueue("disconnected");

        await controller.DisconnectAsync();

        var seen = order.ToArray();
        Assert.Single(seen, entry => entry == "disconnected");
        Assert.True(Array.IndexOf(seen, "status Disconnected") < Array.IndexOf(seen, "disconnected"), string.Join(", ", seen));
        Assert.Contains(log.Messages, m => m.StartsWith("Warning: An OBS Disconnected listener failed.", StringComparison.Ordinal) && m.Contains("The page broke.", StringComparison.Ordinal));
    }

    /// <summary>An engine that accepts going live but whose output is still connecting to the server: it isn't streaming yet, and says nothing more.</summary>
    private static readonly FakeEnginePlan StillConnecting = new()
    {
        Extra = (type, _) => type == "StartStream" ? (true, EngineStatus.Success, null, null) : null,
    };

    private static ObsController NewEngineController(EngineTestHarness harness, StudioActivity activity, TimeSpan pendingStartLimit) =>
        new(harness.Settings, new TestSecrets(), harness.Relay, new TestOverlay(), NullLogger<ObsController>.Instance,
            new ObsWebSocketOptions { RequestTimeout = TimeSpan.FromSeconds(5) }, harness.Supervisor, activity)
        {
            PendingStartLimit = pendingStartLimit,
        };

    private static StudioBusy PendingStarts(StudioActivity activity)
    {
        using var block = activity.BlockNewStarts();
        return block.PendingStarts;
    }

    private static ObsController CreateController(
        int port,
        FakeSecrets? secrets = null,
        ObsWebSocketOptions? options = null,
        IStudioActivityGate? activityGate = null)
    {
        var settings = new InMemorySettings(new AppSettings { Obs = new ObsSettings { Host = "127.0.0.1", Port = port } });
        return new ObsController(settings, secrets ?? new FakeSecrets(), new FakeRelay(), new FakeOverlay(), NullLogger<ObsController>.Instance, options ?? new ObsWebSocketOptions { ConnectTimeout = ObsTestFactory.ConnectTimeout }, activityGate: activityGate);
    }

    private sealed class FakeSecrets : ISecretStore { private readonly Dictionary<string, string> _values = []; public string? LoadWarning => null; public event EventHandler<string>? Changed; public string? Get(string name) => _values.GetValueOrDefault(name); public bool Has(string name) => _values.ContainsKey(name); public void Set(string name, string? value) { if (string.IsNullOrEmpty(value)) _values.Remove(name); else _values[name] = value; Changed?.Invoke(this, name); } }
    private sealed class FakeRelay : IRelayEngine { public RelayStatus Status => RelayStatus.Initial; public DateTimeOffset? LiveSince => null; public event EventHandler? StatusChanged; public event EventHandler? Changed; public string ObsServerUrl => "rtmp://127.0.0.1:1935"; public string ObsStreamKey => "stream-123?expire=1700000000&sign=fakefakefake"; public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask; public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask; public Task ApplyNowAsync(string destinationId, CancellationToken cancellationToken = default) => Task.CompletedTask; public Task RegeneratePublishKeyAsync(CancellationToken cancellationToken = default) => Task.CompletedTask; public BandwidthEstimate EstimateBandwidth(AppSettings settings) => new(0, 0, 0, ""); public Task<EncoderInfo> DetectVerticalEncoderAsync(CancellationToken cancellationToken = default) => Task.FromResult(new EncoderInfo("libx264", "CPU (x264)", false, null)); }
    private sealed class FakeOverlay : IOverlayInfo { public string OverlayUrl => "http://127.0.0.1:17645/overlay?token=fake"; public int Port => 17645; public bool PortChanged => false; public int ObsClientCount => 0; public int BrowserClientCount => 0; public event EventHandler? Changed; public void ResetOverlayLink() { } }
}

