using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using StreamStudio.Core.Engine;
using StreamStudio.Core.Obs.Requests;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Studio;
using StreamStudio.Engine.Contracts.Json;

namespace StreamStudio.Core.Obs;

internal sealed class ObsController : IObsController, IObsConnection, IAsyncDisposable
{
    private const string WaitingForObs = "Waiting for OBS…";
    private const string StartingEngine = "Starting the video engine…";

    /// <summary>How long one connect attempt waits for the built-in engine to finish starting.</summary>
    private static readonly TimeSpan EngineConnectWait = TimeSpan.FromSeconds(90);

    private readonly ISettingsService _settings;
    private readonly ISecretStore _secrets;
    private readonly IRelayEngine _relay;
    private readonly IOverlayInfo _overlay;
    private readonly ILogger<ObsController> _logger;
    private readonly ObsWebSocketOptions _options;
    private readonly IEngineSupervisor? _engine;
    private readonly IStudioActivityGate? _activityGate;
    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly SemaphoreSlim _subscriptionGate = new(1, 1);
    private readonly Lock _sync = new();
    private readonly List<EventLease> _leases = [];
    private IObsTransport? _client;
    private IObsTransport? _announcedClient;
    private ObsStatus _status = ObsStatus.Disconnected;
    private ObsCapabilities _capabilities = ObsCapabilities.None;
    private long _streamStateEvents;
    private long _streamSettledEvents;
    private PendingStart? _pendingStart;

    public ObsController(
        ISettingsService settings, ISecretStore secrets, IRelayEngine relay, IOverlayInfo overlay,
        ILogger<ObsController> logger, ObsWebSocketOptions? options = null, IEngineSupervisor? engine = null,
        IStudioActivityGate? activityGate = null)
    {
        _settings = settings;
        _secrets = secrets;
        _relay = relay;
        _overlay = overlay;
        _logger = logger;
        _options = options ?? new ObsWebSocketOptions();
        _engine = engine;
        _activityGate = activityGate;
        _status = Stamp(UsesBuiltInEngine ? ObsStatus.Disconnected with { Error = StartingEngine } : ObsStatus.Disconnected);
        _overlay.Changed += OnOverlayChanged;
        _settings.Changed += OnSettingsChanged;
        if (_engine is not null) _engine.StatusChanged += OnEngineStatusChanged;
    }

    public ObsStatus Status { get { lock (_sync) return _status; } }
    public bool HasBackup => _secrets.Has(SecretNames.ObsBackup);
    internal ObsConnectFailureKind? LastConnectFailure { get; private set; }
    public event EventHandler? StatusChanged;

    /// <summary>How long an accepted start counts as still starting when OBS says nothing more (see <see cref="PendingStart"/>).</summary>
    internal TimeSpan PendingStartLimit { get; init; } = PendingStart.DefaultLimit;

    /// <summary>True when the built-in engine is chosen (and available in this build), rather than her own OBS.</summary>
    internal bool UsesBuiltInEngine => _engine is not null && _settings.Current.UsesBuiltInEngine();

    /// <summary>Which way the current connection goes: true = built-in engine, false = her own OBS, null = not connected.</summary>
    internal bool? ConnectedThroughBuiltInEngine { get { lock (_sync) return _client is null ? null : _client.IsBuiltInEngine; } }

    public bool IsConnected => TryGetCurrentClient(out _);
    public ObsCapabilities Capabilities { get { lock (_sync) return _status.State == ObsConnectionState.Connected ? _capabilities : ObsCapabilities.None; } }
    public event EventHandler<ObsEvent>? EventReceived;
    public event EventHandler? Connected;
    public event EventHandler? Disconnected;

    /// <summary>The event categories OBS should send now: the low-volume default plus every active lease.</summary>
    internal int DesiredEventSubscriptions
    {
        get
        {
            lock (_sync)
            {
                var bits = ObsEventSubscriptions.Default;
                foreach (var lease in _leases) bits |= lease.Bits;
                return bits;
            }
        }
    }

    public async Task<JsonElement> RequestAsync(string requestType, JsonObject? requestData = null, CancellationToken cancellationToken = default)
    {
        var client = CurrentClientOrThrow();
        return await client.RequestAsync(requestType, requestData, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ObsBatchResult>> RequestBatchAsync(IReadOnlyList<ObsBatchRequest> requests, bool haltOnFailure = false, CancellationToken cancellationToken = default)
    {
        var client = CurrentClientOrThrow();
        return await client.RequestBatchAsync(requests, haltOnFailure, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ObsBatchResult>> RequestBatchInOneFrameAsync(IReadOnlyList<ObsBatchRequest> requests, bool haltOnFailure = false, CancellationToken cancellationToken = default)
    {
        var client = CurrentClientOrThrow();
        return await client.RequestBatchInOneFrameAsync(requests, haltOnFailure, cancellationToken).ConfigureAwait(false);
    }

    public IDisposable LeaseEvents(int eventSubscriptions)
    {
        var lease = new EventLease(this, eventSubscriptions);
        lock (_sync) _leases.Add(lease);
        _ = ApplyEventSubscriptionsAsync();
        return lease;
    }

    private void ReleaseLease(EventLease lease)
    {
        lock (_sync) { if (!_leases.Remove(lease)) return; }
        _ = ApplyEventSubscriptionsAsync();
    }

    private async Task ApplyEventSubscriptionsAsync()
    {
        await _subscriptionGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!TryGetCurrentClient(out var client)) return;
            var desired = DesiredEventSubscriptions;
            if (client.EventSubscriptions == desired) return;
            await client.ReidentifyAsync(desired).ConfigureAwait(false);
        }
        catch (Exception ex) { _logger.LogDebug(ex, "Couldn't change which OBS events Stream Studio listens to."); }
        finally { _subscriptionGate.Release(); }
    }

    private sealed class EventLease(ObsController owner, int bits) : IDisposable
    {
        private int _disposed;
        public int Bits { get; } = bits;
        public void Dispose() { if (Interlocked.Exchange(ref _disposed, 1) == 0) owner.ReleaseLease(this); }
    }

    public Task<ObsStatus> ConnectAsync(CancellationToken cancellationToken = default) => ConnectCoreAsync(true, cancellationToken);
    internal Task<ObsStatus> AutoConnectAsync(CancellationToken cancellationToken = default) => ConnectCoreAsync(false, cancellationToken);
    Task IObsConnection.ConnectQuietlyAsync(CancellationToken cancellationToken) => AutoConnectAsync(cancellationToken);

    public async Task<ObsStatus> TestConnectionAsync(string host, int port, string? password, CancellationToken cancellationToken = default)
    {
        await using var client = new ObsWebSocketClient(_logger, _options);
        try
        {
            await client.ConnectAsync(host, port, password, cancellationToken).ConfigureAwait(false);
            var version = await client.SendAsync(new GetVersion(), cancellationToken).ConfigureAwait(false);
            return new ObsStatus(ObsConnectionState.Connected, null, JsonRead.AsString(version, "obsVersion"), JsonRead.AsString(version, "obsWebSocketVersion"), false, null, null, null, null, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return FailedStatus(MapConnectionError(ex));
        }
    }

    public async Task DisconnectAsync()
    {
        await _connectGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await ReplaceClientAsync(null).ConfigureAwait(false);
            SetStatus(ObsStatus.Disconnected);
            ReleasePendingStart();
        }
        finally { _connectGate.Release(); }
    }

    /// <summary>
    /// Keeps an accepted stream start pending while the stream isn't in <see cref="ObsStatus.Streaming"/> yet. It's released as
    /// soon as the stream shows up or has ended (see <see cref="ReleasePendingStart"/>); if that already happened, now.
    /// </summary>
    private void HoldPendingStart(PendingStart hold, IObsTransport client, long? settledBefore = null)
    {
        PendingStart? previous;
        bool settled;
        lock (_sync)
        {
            previous = _pendingStart;
            settled = hold.IsReleased || _status.Streaming || !ReferenceEquals(_client, client)
                || (settledBefore is { } before && Interlocked.Read(ref _streamSettledEvents) != before);
            _pendingStart = settled ? null : hold;
        }

        if (!ReferenceEquals(previous, hold)) previous?.Dispose();
        if (settled) hold.Dispose();
    }

    private void ReleasePendingStart()
    {
        PendingStart? hold;
        lock (_sync)
        {
            hold = _pendingStart;
            _pendingStart = null;
        }

        hold?.Dispose();
    }

    public async Task StartStreamingAsync(CancellationToken cancellationToken = default)
    {
        IDisposable? start = null;
        if (_activityGate is not null && !_activityGate.TryBeginStart(StudioBusy.Streaming, out start))
            throw new InvalidOperationException("Stream Studio is closing for an update, so the stream cannot start right now.");
        IObsTransport? accepted = null;
        var settledBefore = Interlocked.Read(ref _streamSettledEvents);
        try
        {
            var client = CurrentClientOrThrow();
            var who = client.IsBuiltInEngine ? "The video engine" : "OBS";
            try
            {
                if (client.IsBuiltInEngine && !Status.Streaming)
                {
                    // One click goes live: the relay normally waits ready in the background, but a stopped or failed one
                    // gets another try first, and a broken one is reported in its own words instead of a failed connection.
                    if (_relay.Status.Phase is RelayPhase.Stopped or RelayPhase.Error) await _relay.StartAsync(cancellationToken).ConfigureAwait(false);
                    if (_relay.Status is { Phase: RelayPhase.Error } broken) throw new ObsException(broken.Problem ?? "Stream Studio's relay didn't start. Try again.");

                    // The relay's key can change while the engine runs (a new publish key), so hand it the current one first.
                    await client.SendAsync(RelayStreamService(), cancellationToken).ConfigureAwait(false);
                }

                await client.SendAsync(new StartStream(), cancellationToken).ConfigureAwait(false);
                accepted = client;
                await RefreshAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (ObsRequestException ex) { throw new ObsException($"{who} couldn't start streaming: {FriendlyComment(ex.Comment, client.IsBuiltInEngine)}", ex); }
            catch (TimeoutException ex) { throw new ObsException($"{who} didn't answer in time. Try again.", ex); }
        }
        finally
        {
            // OBS accepted the start, but its output can still be connecting to the server, which doesn't count as streaming
            // yet. The start stays pending until the output starts, stops or fails, or too long passes.
            if (accepted is not null && start is not null) HoldPendingStart(new PendingStart(start, PendingStartLimit), accepted, settledBefore);
            else start?.Dispose();
        }
    }

    public async Task StopStreamingAsync(CancellationToken cancellationToken = default)
    {
        var client = CurrentClientOrThrow();
        var who = client.IsBuiltInEngine ? "The video engine" : "OBS";
        try
        {
            await client.SendAsync(new StopStream(), cancellationToken).ConfigureAwait(false);
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ObsRequestException ex) { throw new ObsException($"{who} couldn't stop streaming: {FriendlyComment(ex.Comment, client.IsBuiltInEngine)}", ex); }
        catch (TimeoutException ex) { throw new ObsException($"{who} didn't answer in time. Try again.", ex); }
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        var client = CurrentClientOrThrow();
        var version = await client.SendAsync(new GetVersion(), cancellationToken).ConfigureAwait(false);
        var capabilities = ObsCapabilities.FromGetVersion(version);
        lock (_sync) { if (ReferenceEquals(_client, client)) _capabilities = capabilities; }
        long streamEventsBefore;
        lock (_sync) streamEventsBefore = _streamStateEvents;
        var streaming = await client.SendAsync(new GetStreamStatus(), cancellationToken).ConfigureAwait(false);
        // OBS's stream settings include her real stream key, so they're never read from OBS on another computer (the
        // connection there isn't secure). Whether that OBS sends to Stream Studio stays unknown.
        bool? streamSettingsMatch = null;
        if (!client.IsOnAnotherComputer)
        {
            var streamSettings = await client.SendAsync(new GetStreamServiceSettings(), cancellationToken).ConfigureAwait(false);
            var match = StreamSettingsMatch(streamSettings);
            // The built-in engine always streams to the relay; keep it pointed at the current address and key.
            if (!match && client.IsBuiltInEngine && !streaming) match = await TryPointEngineAtRelayAsync(client, cancellationToken).ConfigureAwait(false);
            streamSettingsMatch = match;
        }

        var video = await client.SendAsync(new GetVideoSettings(), cancellationToken).ConfigureAwait(false);
        var outputMode = await client.SendAsync(new GetProfileParameter("Output", "Mode"), cancellationToken).ConfigureAwait(false);
        var overlayInstalled = await IsOverlayInstalledAsync(client, cancellationToken).ConfigureAwait(false);
        // If OBS dropped the connection during these requests, the disconnect handler has already reported it; don't resurrect "Connected".
        UpdateStatusIfCurrent(client, current => current with
        {
            State = ObsConnectionState.Connected,
            Error = null,
            ObsVersion = JsonRead.AsString(version, "obsVersion"),
            WebSocketVersion = JsonRead.AsString(version, "obsWebSocketVersion"),
            // A StreamStateChanged event that arrived after GetStreamStatus was sent is newer than its answer (e.g. the output
            // becoming active just after StartStream), so keep the event's value.
            Streaming = _streamStateEvents == streamEventsBefore ? streaming : current.Streaming,
            CanvasWidth = JsonRead.Int(video, "baseWidth"),
            CanvasHeight = JsonRead.Int(video, "baseHeight"),
            StreamSettingsMatch = streamSettingsMatch,
            OverlayInstalled = overlayInstalled,
            SimpleOutputMode = string.Equals(outputMode, "Simple", StringComparison.OrdinalIgnoreCase),
        });
    }

    private async Task<bool> TryPointEngineAtRelayAsync(IObsTransport client, CancellationToken cancellationToken)
    {
        try
        {
            await client.SendAsync(RelayStreamService(), cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (ObsRequestException ex)
        {
            _logger.LogWarning("The video engine didn't take the relay's address: {Comment}", ex.Comment);
            return false;
        }
    }

    /// <summary>A SetStreamServiceSettings request that points the picture at Stream Studio's relay (on this PC, or at <paramref name="server"/>).</summary>
    private SetStreamServiceSettings RelayStreamService(string? server = null) =>
        new("rtmp_custom", new JsonObject { ["server"] = server ?? _relay.ObsServerUrl, ["key"] = _relay.ObsStreamKey, ["use_auth"] = false });

    /// <summary>Why the backup step is skipped for OBS on another computer.</summary>
    internal const string RemoteBackupSkipped = "OBS is on another PC. Its stream settings include your stream key, so Stream Studio doesn't copy them across your network. To go back later, choose your service again in OBS on that PC: Settings → Stream.";

    /// <summary>OBS on another computer can only send here when the relay listens on the home network.</summary>
    internal const string TurnOnLanFirst = "OBS is on another PC, so its picture has to cross your home network. Turn on “Allow OBS on another PC” in Settings, then try again.";

    /// <summary>Restoring would send her stream key to OBS on another computer without a secure connection.</summary>
    internal const string RemoteRestoreBlocked = "OBS is on another PC, and Stream Studio doesn't send your stream key across your network. In OBS on that PC, open Settings → Stream and choose your service again.";

    public async Task<ObsSetupResult> SetUpAsync(ObsSetupOptions options, IProgress<ObsSetupStep>? progress = null, CancellationToken cancellationToken = default)
    {
        var steps = new List<ObsSetupStep>
        {
            NewStep("check", "Check OBS"), NewStep("backup", "Back up your OBS stream settings"), NewStep("stream", "Point OBS at Stream Studio"),
            NewStep("overlay", "Add the overlay to your scene"), NewStep("audio", "Turn on overlay sound monitoring"), NewStep("output", "Use safe streaming quality"), NewStep("verify", "Check the setup"),
        };
        var manual = new List<string>();
        if (!TryGetCurrentClient(out var client))
        {
            steps[0] = steps[0] with { State = ObsSetupStepState.Failed, Detail = "Stream Studio isn't connected to OBS. Open OBS, then click Connect." };
            progress?.Report(steps[0]);
            for (var i = 1; i < steps.Count; i++) { steps[i] = steps[i] with { State = ObsSetupStepState.Skipped }; progress?.Report(steps[i]); }
            return new ObsSetupResult(false, steps, manual);
        }

        async Task<bool> Run(int index, Func<Task<bool>> action)
        {
            cancellationToken.ThrowIfCancellationRequested();
            steps[index] = steps[index] with { State = ObsSetupStepState.Running, Detail = null };
            progress?.Report(steps[index]);
            try
            {
                var ok = await action().ConfigureAwait(false);
                if (steps[index].State == ObsSetupStepState.Running)
                {
                    steps[index] = steps[index] with { State = ok ? ObsSetupStepState.Done : ObsSetupStepState.Failed };
                    progress?.Report(steps[index]);
                }
                if (!ok) SkipRemaining(index + 1);
                return ok;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "OBS setup step failed.");
                steps[index] = steps[index] with { State = ObsSetupStepState.Failed, Detail = "OBS couldn't finish this step. Check OBS and try again." };
                progress?.Report(steps[index]);
                SkipRemaining(index + 1);
                return false;
            }
        }

        if (!await Run(0, async () => { await RefreshAsync(cancellationToken).ConfigureAwait(false); if (Status.Streaming) { steps[0] = steps[0] with { Detail = "Stop streaming in OBS first, then try again." }; } return !Status.Streaming; }).ConfigureAwait(false)) return Result();

        // OBS on another computer: its stream settings (with her stream key) are never read across the network.
        var remote = client.IsOnAnotherComputer;
        if (remote) Skip(1, RemoteBackupSkipped);
        else if (!await Run(1, async () => { if (!HasBackup) { var current = await client.SendAsync(new GetStreamServiceSettings(), cancellationToken).ConfigureAwait(false); _secrets.Set(SecretNames.ObsBackup, JsonSerializer.Serialize(current, StudioJson.Wire)); } return true; }).ConfigureAwait(false)) return Result();

        if (options.SetStreamSettings)
        {
            if (!await Run(2, async () =>
            {
                if (!remote)
                {
                    await client.SendAsync(RelayStreamService(), cancellationToken).ConfigureAwait(false);
                    return true;
                }

                var lan = _relay.LanStatus;
                if (!lan.Listening) { steps[2] = steps[2] with { Detail = TurnOnLanFirst }; return false; }
                if (lan.ServerUrl is not { } server) { steps[2] = steps[2] with { Detail = lan.Message ?? LanIngest.NoAddressMessage }; return false; }
                await client.SendAsync(RelayStreamService(server), cancellationToken).ConfigureAwait(false);
                return true;
            }).ConfigureAwait(false)) return Result();
        }
        else Skip(2);

        if (options.AddOverlay)
        {
            if (!await Run(3, async () => { await EnsureOverlayAsync(client, options.OverlayInAllScenes, cancellationToken).ConfigureAwait(false); return true; }).ConfigureAwait(false)) return Result();
        }
        else Skip(3);

        if (options.EnableSoundMonitoring)
        {
            if (!await Run(4, async () => { await client.SendAsync(new SetInputAudioMonitorType(_settings.Current.Obs.OverlaySourceName, "OBS_MONITORING_TYPE_MONITOR_AND_OUTPUT"), cancellationToken).ConfigureAwait(false); return true; }).ConfigureAwait(false)) return Result();
        }
        else Skip(4);

        if (options.ApplyRecommendedOutput)
        {
            if (!await Run(5, async () =>
            {
                var outputMode = await client.SendAsync(new GetProfileParameter("Output", "Mode"), cancellationToken).ConfigureAwait(false);
                if (!string.Equals(outputMode, "Simple", StringComparison.OrdinalIgnoreCase))
                {
                    manual.Add("In OBS: Settings → Output → Streaming: set Rate Control to CBR, Bitrate to 6000 Kbps or less, and Keyframe Interval to 2 s.");
                    manual.Add("Keep Twitch's quality the best of all platforms: don't send a lower quality to Twitch than to the others.");
                    steps[5] = steps[5] with { State = ObsSetupStepState.Skipped, Detail = "OBS is using Advanced output mode, so change this by hand." };
                    progress?.Report(steps[5]);
                    return true;
                }
                var current = await client.SendAsync(new GetProfileParameter("SimpleOutput", "VBitrate"), cancellationToken).ConfigureAwait(false);
                var value = int.TryParse(current, out var parsed) && parsed > 0 ? Math.Min(parsed, 6000) : 6000;
                await client.SendAsync(new SetProfileParameter("SimpleOutput", "VBitrate", value.ToString(System.Globalization.CultureInfo.InvariantCulture)), cancellationToken).ConfigureAwait(false);
                await client.SendAsync(new SetProfileParameter("SimpleOutput", "ABitrate", "160"), cancellationToken).ConfigureAwait(false);
                return true;
            }).ConfigureAwait(false)) return Result();
        }
        else Skip(5);

        await Run(6, async () => { await RefreshAsync(cancellationToken).ConfigureAwait(false); if (options.SetStreamSettings && !remote && Status.StreamSettingsMatch != true) { steps[6] = steps[6] with { Detail = "OBS isn't pointed at Stream Studio yet." }; return false; } if (options.AddOverlay && Status.OverlayInstalled != true) { steps[6] = steps[6] with { Detail = "The overlay isn't in OBS yet." }; return false; } return true; }).ConfigureAwait(false);
        return Result();

        void Skip(int index, string? detail = null) { steps[index] = steps[index] with { State = ObsSetupStepState.Skipped, Detail = detail ?? steps[index].Detail }; progress?.Report(steps[index]); }
        void SkipRemaining(int start) { for (var i = start; i < steps.Count; i++) Skip(i); }
        ObsSetupResult Result() => new(!steps.Any(s => s.State == ObsSetupStepState.Failed), steps, manual);
    }

    public async Task<bool> RestoreBackupAsync(CancellationToken cancellationToken = default)
    {
        var backup = _secrets.Get(SecretNames.ObsBackup);
        if (string.IsNullOrWhiteSpace(backup) || !TryGetCurrentClient(out var client)) return false;
        // The backup holds her stream key; it's never sent to OBS on another computer (that connection isn't secure).
        if (client.IsOnAnotherComputer) throw new ObsException(RemoteRestoreBlocked);
        try
        {
            using var doc = JsonDocument.Parse(backup);
            var root = doc.RootElement;
            if (!root.TryGetProperty("streamServiceSettings", out var settings)) return false;
            await client.SendAsync(new SetStreamServiceSettings(JsonRead.AsString(root, "streamServiceType") ?? "rtmp_custom", JsonNode.Parse(settings.GetRawText())), cancellationToken).ConfigureAwait(false);
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (JsonException) { return false; }
        catch (KeyNotFoundException) { return false; }
        catch (ObsRequestException ex) { throw new ObsException($"OBS couldn't restore your old stream settings: {FriendlyComment(ex.Comment, builtInEngine: false)}", ex); }
    }

    private async Task<ObsStatus> ConnectCoreAsync(bool userInitiated, CancellationToken cancellationToken)
    {
        var status = await ConnectUnderGateAsync(userInitiated, cancellationToken).ConfigureAwait(false);
        if (status.State == ObsConnectionState.Connected) AnnounceConnected();
        return status;
    }

    // Raised outside the connect gate, once per client, so listeners can reload everything (and may send requests).
    private void AnnounceConnected()
    {
        lock (_sync)
        {
            if (_client is null || _status.State != ObsConnectionState.Connected || ReferenceEquals(_announcedClient, _client)) return;
            _announcedClient = _client;
        }

        _ = ApplyEventSubscriptionsAsync();
        RaiseSafely(Connected, nameof(Connected));
    }

    private void RaiseSafely(EventHandler? handler, string name) =>
        SafeEvents.RaiseEach(handler, this, ex => _logger.LogWarning(ex, "An OBS {Event} listener failed.", name));

    private async Task<ObsStatus> ConnectUnderGateAsync(bool userInitiated, CancellationToken cancellationToken)
    {
        await _connectGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        IObsTransport? newClient = null;
        try
        {
            LastConnectFailure = null;
            var builtIn = UsesBuiltInEngine;
            if (userInitiated) UpdateStatus(s => s with { State = ObsConnectionState.Connecting, Error = builtIn ? EngineWaitingMessage() : null });
            else if (Status.State is ObsConnectionState.Disconnected) SetStatus(ObsStatus.Disconnected with { Error = builtIn ? EngineWaitingMessage() : WaitingForObs });
            await ReplaceClientAsync(null).ConfigureAwait(false);
            if (builtIn)
            {
                newClient = await OpenEngineTransportAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                var settings = _settings.Current.Obs;
                var socket = new ObsWebSocketClient(_logger, _options) { EventSubscriptions = DesiredEventSubscriptions };
                newClient = socket;
                socket.EventReceived += OnObsEvent;
                socket.Disconnected += OnObsDisconnected;
                await socket.ConnectAsync(settings.Host, settings.Port, _secrets.Get(SecretNames.ObsPassword), cancellationToken).ConfigureAwait(false);
            }
            await SetClientAsync(newClient).ConfigureAwait(false);
            var connected = newClient;
            newClient = null;
            if (DroppedWhileConnecting(connected) || !UpdateStatusIfCurrent(connected, s => s with { State = ObsConnectionState.Connected, Error = null })) return Status;
            // A stream the video engine was put back on air after a restart may still be connecting: keep it pending until it shows up.
            if (connected is EngineObsTransport { Connection.ResumedStart: { } resumed }) HoldPendingStart(resumed, connected);
            try { await RefreshAsync(cancellationToken).ConfigureAwait(false); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (DroppedWhileConnecting(connected)) return Status;
                if (ex is WebSocketException or IOException)
                {
                    _logger.LogInformation("{Who} closed the connection while Stream Studio was reading its settings.", connected.IsBuiltInEngine ? "The video engine" : "OBS");
                    await ReplaceClientAsync(null).ConfigureAwait(false);
                    SetStatus(ObsStatus.Disconnected);
                    return Status;
                }
                _logger.LogWarning(ex, "{Who} connected but refresh failed.", connected.IsBuiltInEngine ? "The video engine" : "OBS");
                await ReplaceClientAsync(null).ConfigureAwait(false);
                var failed = FailedStatus(connected.IsBuiltInEngine
                    ? "The video engine started, but Stream Studio couldn't read its settings. Try again."
                    : "OBS connected, but Stream Studio couldn't read its settings. Try reconnecting.");
                SetStatus(failed);
                return failed;
            }

            if (connected is EngineObsTransport engine && engine.Connection.TryClaimDefaultSetup()) await SetUpNewEngineScenesAsync(engine, cancellationToken).ConfigureAwait(false);
            return Status;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await DisposeCandidateAsync(newClient).ConfigureAwait(false);
            if (ex is EngineUnavailableException unavailable)
            {
                // Not something to fix here: the engine is downloading, restarting or broken, and its message says so.
                LastConnectFailure = ObsConnectFailureKind.EngineUnavailable;
                // She switched to her own OBS while this waited: the engine's words no longer apply.
                if (!UsesBuiltInEngine) SetStatus(ObsStatus.Disconnected);
                else SetStatus(unavailable.Permanent ? FailedStatus(unavailable.Message) : ObsStatus.Disconnected with { Error = unavailable.Message });
                return Status;
            }

            var kind = ex is ObsConnectException oce ? oce.Kind : ObsConnectFailureKind.Other;
            LastConnectFailure = kind;
            var failed = FailedStatus(MapConnectionError(ex));
            if (!userInitiated && kind == ObsConnectFailureKind.Unreachable) SetStatus(ObsStatus.Disconnected with { Error = WaitingForObs });
            else SetStatus(failed);
            return Status;
        }
        finally { _connectGate.Release(); }
    }

    /// <summary>Waits (a while) for the built-in engine to be running, then listens to it.</summary>
    private async Task<IObsTransport> OpenEngineTransportAsync(CancellationToken cancellationToken)
    {
        EngineConnection connection;
        using (var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            wait.CancelAfter(EngineConnectWait);
            try { connection = await _engine!.GetConnectionAsync(wait.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new EngineUnavailableException("The video engine is taking a long time to start. Stream Studio keeps trying.");
            }
        }

        var transport = new EngineObsTransport(connection, _options.RequestTimeout);
        transport.EventReceived += OnObsEvent;
        transport.Disconnected += OnObsDisconnected;
        try
        {
            await transport.ReidentifyAsync(DesiredEventSubscriptions, cancellationToken).ConfigureAwait(false);
            return transport;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or ObsRequestException)
        {
            await DisposeCandidateAsync(transport).ConfigureAwait(false);
            throw new EngineUnavailableException("The video engine stopped answering. Stream Studio keeps trying.", ex);
        }
    }

    /// <summary>
    /// A brand-new built-in scene collection (nothing saved and nothing imported yet) gets the overlay in every scene,
    /// with its sounds playing in her headphones too, like "Set up OBS for me" does for her own OBS.
    /// </summary>
    private async Task SetUpNewEngineScenesAsync(EngineObsTransport client, CancellationToken cancellationToken)
    {
        try
        {
            await EnsureOverlayAsync(client, allScenes: true, cancellationToken).ConfigureAwait(false);
            await client.SendAsync(new SetInputAudioMonitorType(_settings.Current.Obs.OverlaySourceName, "OBS_MONITORING_TYPE_MONITOR_AND_OUTPUT"), cancellationToken).ConfigureAwait(false);
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Couldn't add the overlay to the video engine's new scenes.");
        }
    }

    private async Task SetClientAsync(IObsTransport client)
    {
        IObsTransport? old;
        lock (_sync) { old = _client; _client = client; }
        if (old is not null) await DisposeCandidateAsync(old).ConfigureAwait(false);
    }

    private async Task ReplaceClientAsync(IObsTransport? client)
    {
        IObsTransport? old;
        lock (_sync) { old = _client; _client = client; }
        if (old is not null) await DisposeCandidateAsync(old).ConfigureAwait(false);
    }

    private async Task DisposeCandidateAsync(IObsTransport? client)
    {
        if (client is null) return;
        client.EventReceived -= OnObsEvent;
        client.Disconnected -= OnObsDisconnected;
        await client.DisposeAsync().ConfigureAwait(false);
    }

    private IObsTransport CurrentClientOrThrow() => TryGetCurrentClient(out var client) ? client : throw new ObsException(UsesBuiltInEngine ? "The video engine isn't running yet." : "Stream Studio isn't connected to OBS.");
    private bool TryGetCurrentClient(out IObsTransport client)
    {
        lock (_sync) { client = _client!; return _status.State == ObsConnectionState.Connected && _client is not null; }
    }

    private void OnObsDisconnected(object? sender, EventArgs e)
    {
        lock (_sync) { if (!ReferenceEquals(sender, _client)) return; _client = null; }
        // The engine supervisor restarts a stopped engine by itself; say so instead of a bare "disconnected".
        SetStatus(UsesBuiltInEngine ? ObsStatus.Disconnected with { Error = EngineWaitingMessage() } : ObsStatus.Disconnected);
        ReleasePendingStart();
    }

    // The receive loop starts before the new client becomes current, so a drop in that gap is ignored by OnObsDisconnected; replay it here.
    private bool DroppedWhileConnecting(IObsTransport client)
    {
        if (client.IsClosed) OnObsDisconnected(client, EventArgs.Empty);
        lock (_sync) return !ReferenceEquals(_client, client);
    }

    private void OnObsEvent(object? sender, ObsEvent e)
    {
        lock (_sync) { if (!ReferenceEquals(sender, _client)) return; }
        if (e.EventType == "StreamStateChanged")
        {
            var streaming = JsonRead.IsTrue(e.EventData, "outputActive");
            // Still connecting (or reconnecting) isn't an outcome yet; started, stopped or failed is.
            var settled = streaming || JsonRead.AsString(e.EventData, "outputState") is not ("OBS_WEBSOCKET_OUTPUT_STARTING" or "OBS_WEBSOCKET_OUTPUT_RECONNECTING");
            if (settled) Interlocked.Increment(ref _streamSettledEvents);
            UpdateStatus(s => { _streamStateEvents++; return s with { Streaming = streaming }; });
            if (settled) ReleasePendingStart();
        }
        else if (e.EventType == "ExitStarted") _ = Task.Run(async () => { await ReplaceClientAsync(null).ConfigureAwait(false); SetStatus(ObsStatus.Disconnected); ReleasePendingStart(); });
        else if (e.EventType is "CurrentProfileChanged" or "CurrentSceneCollectionChanged" or "InputCreated" or "InputRemoved" or "InputNameChanged" or "InputSettingsChanged") _ = Task.Run(SafeRefreshAsync);

        var handler = EventReceived;
        if (handler is null) return;
        foreach (var listener in Delegate.EnumerateInvocationList(handler))
        {
            try { listener(this, e); }
            catch (Exception ex) { _logger.LogDebug(ex, "An OBS event listener failed for {EventType}.", e.EventType); }
        }
    }

    private void OnOverlayChanged(object? sender, EventArgs e) { if (Status.State == ObsConnectionState.Connected) _ = Task.Run(SafeRefreshAsync); }
    internal async Task SafeRefreshAsync() { try { if (Status.State == ObsConnectionState.Connected) await RefreshAsync().ConfigureAwait(false); } catch (Exception ex) { _logger.LogDebug(ex, "OBS refresh failed."); } }

    /// <summary>While the built-in engine isn't connected, its own words say why (downloading, restarting, failed).</summary>
    private void OnEngineStatusChanged(object? sender, EventArgs e)
    {
        if (!UsesBuiltInEngine) return;
        var engine = _engine!.Status;
        UpdateStatus(s => s.State switch
        {
            ObsConnectionState.Connected => s,
            ObsConnectionState.Connecting => s with { Error = EngineWaitingMessage(engine) },
            _ when engine.State == BuiltInEngineState.Failed => FailedStatus(engine.Message ?? "The video engine stopped working."),
            _ => ObsStatus.Disconnected with { Error = EngineWaitingMessage(engine) },
        });
    }

    /// <summary>Switching between the built-in engine and her own OBS changes what the status means, so start it afresh.</summary>
    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        var builtIn = UsesBuiltInEngine;
        UpdateStatus(s => s.BuiltInEngine == builtIn || s.State == ObsConnectionState.Connected
            ? s
            : ObsStatus.Disconnected with { Error = builtIn ? EngineWaitingMessage() : null });
    }

    private string EngineWaitingMessage() => EngineWaitingMessage(_engine?.Status);

    private static string EngineWaitingMessage(BuiltInEngineStatus? engine) =>
        engine is { State: not BuiltInEngineState.Running, Message: { Length: > 0 } message } ? message : StartingEngine;

    private void SetStatus(ObsStatus status) => UpdateStatus(_ => status);

    /// <summary>Marks a status with the engine choice it was made under (see <see cref="ObsStatus.BuiltInEngine"/>) and where OBS runs.</summary>
    private ObsStatus Stamp(ObsStatus status)
    {
        var builtIn = UsesBuiltInEngine;
        var onAnotherComputer = _client?.IsOnAnotherComputer ?? (!builtIn && !_options.IsLocalHost(_settings.Current.Obs.Host));
        return status.BuiltInEngine == builtIn && status.OnAnotherComputer == onAnotherComputer
            ? status
            : status with { BuiltInEngine = builtIn, OnAnotherComputer = onAnotherComputer };
    }

    private void UpdateStatus(Func<ObsStatus, ObsStatus> update)
    {
        EventHandler? changed;
        bool lostConnection;
        bool streaming;
        lock (_sync)
        {
            var next = Stamp(update(_status));
            streaming = next.Streaming;
            if (Equals(_status, next)) return;
            lostConnection = _status.State == ObsConnectionState.Connected && next.State != ObsConnectionState.Connected;
            _status = next;
            if (lostConnection) { _capabilities = ObsCapabilities.None; _announcedClient = null; }
            changed = StatusChanged;
        }
        changed?.Invoke(this, EventArgs.Empty);
        if (lostConnection) RaiseSafely(Disconnected, nameof(Disconnected));
        // After the status is out, so an update that reads the activity then sees the stream.
        if (streaming) ReleasePendingStart();
    }

    private bool UpdateStatusIfCurrent(IObsTransport client, Func<ObsStatus, ObsStatus> update)
    {
        EventHandler? changed;
        bool lostConnection;
        bool streaming;
        lock (_sync)
        {
            if (!ReferenceEquals(_client, client)) return false;
            var next = Stamp(update(_status));
            streaming = next.Streaming;
            if (Equals(_status, next)) return true;
            lostConnection = _status.State == ObsConnectionState.Connected && next.State != ObsConnectionState.Connected;
            _status = next;
            if (lostConnection) { _capabilities = ObsCapabilities.None; _announcedClient = null; }
            changed = StatusChanged;
        }
        changed?.Invoke(this, EventArgs.Empty);
        if (lostConnection) RaiseSafely(Disconnected, nameof(Disconnected));
        if (streaming) ReleasePendingStart();
        return true;
    }

    private async Task<bool> IsOverlayInstalledAsync(IObsTransport client, CancellationToken cancellationToken)
    {
        var inputs = await client.SendAsync(new GetInputList(), cancellationToken).ConfigureAwait(false);
        if (!inputs.TryGetProperty("inputs", out var inputArray) || inputArray.ValueKind != JsonValueKind.Array) return false;
        var name = _settings.Current.Obs.OverlaySourceName;
        foreach (var input in inputArray.EnumerateArray())
        {
            if (string.Equals(JsonRead.AsString(input, "inputName"), name, StringComparison.Ordinal) && string.Equals(JsonRead.AsString(input, "inputKind"), "browser_source", StringComparison.Ordinal))
            {
                var settings = await client.SendAsync(new GetInputSettings(name), cancellationToken).ConfigureAwait(false);
                return settings.TryGetProperty("inputSettings", out var inputSettings) && string.Equals(NormalizeUrl(JsonRead.AsString(inputSettings, "url")), NormalizeUrl(_overlay.OverlayUrl), StringComparison.Ordinal);
            }
        }
        return false;
    }

    private async Task EnsureOverlayAsync(IObsTransport client, bool allScenes, CancellationToken cancellationToken)
    {
        var name = _settings.Current.Obs.OverlaySourceName;
        var video = await client.SendAsync(new GetVideoSettings(), cancellationToken).ConfigureAwait(false);
        var sceneList = await client.SendAsync(new GetSceneList(), cancellationToken).ConfigureAwait(false);
        if (!sceneList.TryGetProperty("scenes", out var sceneArray) || sceneArray.ValueKind != JsonValueKind.Array || sceneArray.GetArrayLength() == 0) throw new InvalidOperationException("OBS did not return any scenes.");
        // In Studio Mode with no program scene, OBS sends null; Text keeps that null, so the first scene is used instead.
        var currentScene = JsonRead.Text(sceneList, "currentProgramSceneName") ?? JsonRead.AsString(sceneArray[0], "sceneName") ?? throw new InvalidOperationException("OBS did not return a scene name.");
        var scenes = allScenes ? sceneArray.EnumerateArray().Select(s => JsonRead.AsString(s, "sceneName")).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!).ToArray() : [currentScene];
        var inputSettings = new JsonObject { ["url"] = _overlay.OverlayUrl, ["width"] = JsonRead.Int(video, "baseWidth") ?? 1920, ["height"] = JsonRead.Int(video, "baseHeight") ?? 1080, ["reroute_audio"] = true, ["shutdown"] = false, ["restart_when_active"] = false };
        var inputs = await client.SendAsync(new GetInputList(), cancellationToken).ConfigureAwait(false);
        var exists = inputs.TryGetProperty("inputs", out var inputsArray) && inputsArray.ValueKind == JsonValueKind.Array && inputsArray.EnumerateArray().Any(i => string.Equals(JsonRead.AsString(i, "inputName"), name, StringComparison.Ordinal));
        if (!exists) await client.SendAsync(new CreateInput(currentScene, name, "browser_source", inputSettings, true), cancellationToken).ConfigureAwait(false);
        else await client.SendAsync(new SetInputSettings(name, inputSettings, true), cancellationToken).ConfigureAwait(false);

        foreach (var scene in scenes)
        {
            var itemId = await GetOrCreateSceneItemAsync(client, scene, name, cancellationToken).ConfigureAwait(false);
            var items = await client.SendAsync(new GetSceneItemList(scene), cancellationToken).ConfigureAwait(false);
            var top = items.TryGetProperty("sceneItems", out var itemArray) && itemArray.ValueKind == JsonValueKind.Array ? Math.Max(0, itemArray.GetArrayLength() - 1) : 0;
            await client.SendAsync(new SetSceneItemIndex(scene, itemId, top), cancellationToken).ConfigureAwait(false);
            await client.SendAsync(new SetSceneItemLocked(scene, itemId, true), cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<int> GetOrCreateSceneItemAsync(IObsTransport client, string scene, string source, CancellationToken cancellationToken)
    {
        try { return await client.SendAsync(new GetSceneItemId(scene, source), cancellationToken).ConfigureAwait(false) ?? 0; }
        catch (ObsRequestException ex) when (ex.Code == 600) { return await client.SendAsync(new CreateSceneItem(scene, source, true), cancellationToken).ConfigureAwait(false) ?? 0; }
    }

    private bool StreamSettingsMatch(JsonElement response)
    {
        if (!string.Equals(JsonRead.AsString(response, "streamServiceType"), "rtmp_custom", StringComparison.Ordinal)) return false;
        if (!response.TryGetProperty("streamServiceSettings", out var settings)) return false;
        return ServersEqual(JsonRead.AsString(settings, "server"), _relay.ObsServerUrl) && ConstantTimeEquals(JsonRead.AsString(settings, "key"), _relay.ObsStreamKey);
    }

    private static ObsSetupStep NewStep(string id, string title) => new(id, title, ObsSetupStepState.Pending, null);
    private static bool ConstantTimeEquals(string? left, string? right) => left is not null && right is not null && CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(left), System.Text.Encoding.UTF8.GetBytes(right));
    private static bool ServersEqual(string? left, string? right) => left is not null && right is not null && NormalizeHostUrl(left) == NormalizeHostUrl(right);
    private static string NormalizeHostUrl(string value) { value = value.Trim().TrimEnd('/'); if (Uri.TryCreate(value, UriKind.Absolute, out var uri)) { var builder = new UriBuilder(uri) { Host = uri.Host is "localhost" or "127.0.0.1" ? "localhost" : uri.Host.ToLowerInvariant() }; return builder.Uri.ToString().TrimEnd('/'); } return value; }
    private static string NormalizeUrl(string? value) => value?.Trim().TrimEnd('/') ?? string.Empty;
    private static string MapConnectionError(Exception ex) => ex is ObsConnectException oce ? oce.Kind switch { ObsConnectFailureKind.PasswordRequired => "OBS needs a WebSocket password. Copy it from OBS: Tools → WebSocket Server Settings → Show Connect Info.", ObsConnectFailureKind.WrongPassword => "Wrong OBS WebSocket password. In OBS: Tools → WebSocket Server Settings → Show Connect Info, then copy the password.", ObsConnectFailureKind.RpcMismatch => "This OBS is too old for Stream Studio. Please update to OBS 28 or newer.", _ => "OBS isn't running, or its WebSocket server is off. In OBS: Tools → WebSocket Server Settings → Enable WebSocket server." } : "OBS isn't running, or its WebSocket server is off. In OBS: Tools → WebSocket Server Settings → Enable WebSocket server.";
    private static ObsStatus FailedStatus(string error) => ObsStatus.Disconnected with { State = ObsConnectionState.Failed, Error = error };
    private static string FriendlyComment(string? comment, bool builtInEngine) => string.IsNullOrWhiteSpace(comment) ? builtInEngine ? "try again." : "try again in OBS." : comment;

    /// <summary>A GetProfileParameter answer: her value, or OBS's default when she never changed it (parameterValue is null then).</summary>
    public async ValueTask DisposeAsync()
    {
        _overlay.Changed -= OnOverlayChanged;
        _settings.Changed -= OnSettingsChanged;
        if (_engine is not null) _engine.StatusChanged -= OnEngineStatusChanged;
        await ReplaceClientAsync(null).ConfigureAwait(false);
        ReleasePendingStart();
        _connectGate.Dispose();
    }
}

internal sealed class ObsAutoConnectService(ObsController controller, ISettingsService settings, ISecretStore secrets, ObsWebSocketOptions options, ILogger<ObsAutoConnectService> logger, IEngineSupervisor? engine = null) : BackgroundService
{
    private volatile bool _authBlocked;
    private TaskCompletionSource _wake = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        settings.Changed += OnSettingsChanged;
        secrets.Changed += OnSecretChanged;
        if (engine is not null) engine.Connected += OnEngineConnected;
        var nextRefresh = DateTimeOffset.MinValue;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var wake = Volatile.Read(ref _wake).Task;
                // The built-in engine is part of Stream Studio, so it's always connected to (her OBS only when she asks for it).
                var builtIn = controller.UsesBuiltInEngine;
                if (controller.Status.State == ObsConnectionState.Connected)
                {
                    if (controller.ConnectedThroughBuiltInEngine is { } through && through != builtIn)
                    {
                        // She switched between the built-in engine and her own OBS: let go of the old one, then connect to the new one.
                        await controller.DisconnectAsync().ConfigureAwait(false);
                        nextRefresh = DateTimeOffset.MinValue;
                        continue;
                    }

                    if (DateTimeOffset.UtcNow >= nextRefresh) { await controller.SafeRefreshAsync().ConfigureAwait(false); nextRefresh = DateTimeOffset.UtcNow.Add(options.ConnectedRefreshInterval); }
                }
                else if (builtIn || (settings.Current.Obs.AutoConnect && !_authBlocked))
                {
                    try
                    {
                        await controller.AutoConnectAsync(stoppingToken).ConfigureAwait(false);
                        if (!builtIn) _authBlocked = controller.LastConnectFailure is ObsConnectFailureKind.WrongPassword or ObsConnectFailureKind.PasswordRequired or ObsConnectFailureKind.RpcMismatch;
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
                    catch (Exception ex) { logger.LogDebug(ex, "OBS auto-connect failed."); }
                    nextRefresh = DateTimeOffset.UtcNow.Add(options.ConnectedRefreshInterval);
                }

                await Task.WhenAny(wake, Task.Delay(options.AutoConnectRetryDelay, stoppingToken)).ConfigureAwait(false);
                stoppingToken.ThrowIfCancellationRequested();
                if (wake.IsCompleted) ResetWake(wake);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally
        {
            settings.Changed -= OnSettingsChanged;
            secrets.Changed -= OnSecretChanged;
            if (engine is not null) engine.Connected -= OnEngineConnected;
        }
    }

    private void Wake() => Volatile.Read(ref _wake).TrySetResult();

    private void ResetWake(Task completed)
    {
        var current = Volatile.Read(ref _wake);
        if (current.Task == completed) Interlocked.CompareExchange(ref _wake, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously), current);
    }
    private void OnSettingsChanged(object? sender, EventArgs e) { _authBlocked = false; Wake(); }
    private void OnSecretChanged(object? sender, string name) { if (name == SecretNames.ObsPassword) { _authBlocked = false; Wake(); } }
    private void OnEngineConnected(object? sender, EngineConnection e) => Wake();
}
