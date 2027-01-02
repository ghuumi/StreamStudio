using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using StreamStudio.Core.Processes;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Relay.Native;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tools;
using StreamStudio.Core.Logging;

namespace StreamStudio.Core.Relay;

internal sealed partial class RelayEngine : IRelayEngine, IHostedService, IDisposable
{
    private static readonly TimeSpan ProcessShutdownTimeout = TimeSpan.FromMilliseconds(750);
    private static readonly BackoffSchedule MediaMtxRestartBackoff = BackoffSchedule.FromSeconds(1, 2, 5, 10, 30);
    private readonly ISettingsService _settings;
    private readonly ISecretStore _secrets;
    private readonly IToolLocator _tools;
    private readonly ISecretRegistry _secretRegistry;
    private readonly ISecretMasker _masker;
    private readonly AppPaths _paths;
    private readonly TimeProvider _time;
    private readonly ILogger<RelayEngine> _logger;
    private readonly Lock _gate = new();
    private readonly HttpClient _http = new();
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
    private readonly JobObject _job = new();
    private readonly KeepAwakeRequest _keepAwake = new("Stream Studio is live");
    private readonly Dictionary<string, DestinationSupervisor> _supervisors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DestinationStatus> _destinationStartErrors = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _runCts;
    private Task? _pollTask;
    private IChildProcess? _mediaMtx;
    private MediaMtxConfigDocument? _config;
    private string? _publishKey;
    private readonly IProcessLauncher _processLauncher;
    private readonly HelperProcesses? _helpers;
    private readonly IMediaMtxApi _mediaMtxApi;
    private readonly VerticalPictureLink? _verticalLink;
    private readonly ISecureConnectionCheck? _secureCheck;
    private readonly ITrustedRootsFile? _trustedRoots;
    private readonly StreamRecording? _recording;
    private readonly IStudioActivityGate? _activityGate;
    private string? _apiPass;
    private string? _readerPass;
    private int _runGeneration;
    private bool _lanRunning;
    private int _lanPort;
    private LanLookup _lanLookup = LanLookup.None;
    private string? _lanNamesKey;
    private bool _lanLookedUp;
    private DateTimeOffset _lanLookedUpAt = DateTimeOffset.MinValue;
    private int _lanLookupBusy;
    private long _lanRetryAfterTicks;
    private bool _lanUsersPending;
    private LanIngestStatus _lanStatus = LanIngestStatus.Off;
    private int _mediaRestartFailures;
    private int _apiFailureCount;
    private bool _apiFailureLogged;
    private ITimer? _trailingStatusTimer;
    private bool _trailingStatusPending;
    private int _statusVersion;
    private EncoderPreference _cachedEncoderPreference;
    private EncoderInfo? _cachedEncoder;
    private string? _lastMediaMtxLine;
    private DateTimeOffset _lastRaised = DateTimeOffset.MinValue;

    public RelayEngine(ISettingsService settings, ISecretStore secrets, IToolLocator tools, ISecretRegistry secretRegistry, ISecretMasker masker, AppPaths paths, TimeProvider time,     ILogger<RelayEngine> logger, IProcessLauncher? processLauncher = null, IMediaMtxApi? mediaMtxApi = null, HelperProcesses? helpers = null, VerticalPictureLink? verticalLink = null, ISecureConnectionCheck? secureCheck = null, ITrustedRootsFile? trustedRoots = null, StreamRecording? recording = null, IStudioActivityGate? activityGate = null)
    {
        _settings = settings;
        _secrets = secrets;
        _tools = tools;
        _secretRegistry = secretRegistry;
        _masker = masker;
        _paths = paths;
        _time = time;
        _logger = logger;
        _processLauncher = processLauncher ?? new ProcessLauncher();
        _helpers = helpers;
        _mediaMtxApi = mediaMtxApi ?? new MediaMtxApi(_http);
        _verticalLink = verticalLink;
        _secureCheck = secureCheck;
        _trustedRoots = trustedRoots;
        _recording = recording;
        _activityGate = activityGate;
        _cachedEncoderPreference = settings.Current.Relay.Encoder;
        _settings.Changed += OnSettingsChanged;
        _secrets.Changed += OnSecretChanged;
        _tools.Changed += OnToolsChanged;
        Status = BuildOfflineStatus(RelayPhase.Stopped, null);
    }

    public RelayStatus Status { get; private set; }
    internal IReadOnlyDictionary<string, int?> DestinationProcessIds { get { lock (_gate) return _supervisors.ToDictionary(p => p.Key, p => p.Value.ProcessId, StringComparer.OrdinalIgnoreCase); } }
    public event EventHandler? StatusChanged;
    public event EventHandler? Changed;
    public DateTimeOffset? LiveSince => Status.LiveSince;
    public string ObsServerUrl => $"rtmp://127.0.0.1:{_settings.Current.Relay.IngestPort}";
    public string ObsStreamKey => "live?user=publisher&pass=" + EnsurePublishKey();
    public LanIngestStatus LanStatus => _lanStatus;

    /// <summary>How often a computer name for her other PC is looked up again (its address can change).</summary>
    internal static readonly TimeSpan LanLookupInterval = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan LanLookupTimeout = TimeSpan.FromSeconds(3);

    /// <summary>How long the running relay gets to accept a new list of PCs that may send to it.</summary>
    private static readonly TimeSpan LanUpdateTimeout = TimeSpan.FromSeconds(5);

    /// <summary>How long to wait before trying again when the relay didn't take a new list of PCs.</summary>
    internal static readonly TimeSpan LanRetryDelay = TimeSpan.FromSeconds(5);

    /// <summary>Looks up a computer name on the home network (Windows' own lookup; tests use a fake).</summary>
    internal Func<string, CancellationToken, Task<IPAddress[]>> ResolveName { get; init; } = Dns.GetHostAddressesAsync;

    /// <summary>This PC's address toward another one (tests use a fake).</summary>
    internal Func<IPAddress?, IPAddress?> LocalAddressToward { get; init; } = LanIngest.LocalAddressToward;

    /// <summary>Whether the relay's port is free on that address (tests use a fake, so they never listen beyond this PC).</summary>
    internal Func<IPAddress, int, bool> CanListen { get; init; } = CanBind;

    /// <summary>Reads the process's environment (tests pin the control API's port without changing the process's own).</summary>
    internal Func<string, string?> ReadEnvironment { get; init; } = Environment.GetEnvironmentVariable;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await StopCoreAsync(cancellationToken).ConfigureAwait(false);
            _mediaRestartFailures = 0;
            await StartMediaMtxCoreAsync(cancellationToken, waitForApi: true).ConfigureAwait(false);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    Task IHostedService.StartAsync(CancellationToken cancellationToken)
    {
        Task.Run(() => StartAsync(CancellationToken.None), CancellationToken.None).FireAndLog(_logger, "StartAsync");
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await StopCoreAsync(cancellationToken).ConfigureAwait(false);
            SetStatus(BuildOfflineStatus(RelayPhase.Stopped, null), force: true);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    async Task IHostedService.StopAsync(CancellationToken cancellationToken) => await StopAsync(cancellationToken).ConfigureAwait(false);

    private async Task StartMediaMtxCoreAsync(CancellationToken cancellationToken, bool waitForApi)
    {
        if (!_tools.IsReady)
        {
            EnsurePublishKey();
            SetStatus(BuildOfflineStatus(RelayPhase.Stopped, "Streaming tools aren't installed yet."), force: true);
            return;
        }

        _paths.EnsureCreated();
        _publishKey = EnsurePublishKey();
        var readerPass = RandomSecret("reader");
        _apiPass = RandomSecret("api");
        _secretRegistry.Register(_publishKey);
        _secretRegistry.Register(readerPass);
        _secretRegistry.Register(_apiPass);
        var settings = _settings.Current;
        var lan = LanIngest.IsWanted(settings);
        if (!CanListen(lan ? IPAddress.Any : IPAddress.Loopback, settings.Relay.IngestPort))
        {
            SetStatus(BuildOfflineStatus(RelayPhase.Error, $"Port {settings.Relay.IngestPort} is already used by another program (maybe the Docker relay or another streaming app). Close it, or choose port 1936 in Settings."), force: true);
            return;
        }

        var apiPort = ChooseApiPort(ReadEnvironment);
        var generation = Interlocked.Increment(ref _runGeneration);
        _readerPass = readerPass;
        _lanRunning = lan;
        _lanPort = settings.Relay.IngestPort;
        // Addresses she typed are let in from the start; computer names are looked up by the status loop, in the background.
        var names = lan ? LanIngest.OtherPcNames(settings) : [];
        _lanLookedUp = lan && LanIngest.AllAddresses(names);
        _lanLookup = _lanLookedUp ? await LanIngest.LookUpAsync(names, ResolveName, LanLookupTimeout, cancellationToken).ConfigureAwait(false) : LanLookup.None;
        _lanNamesKey = _lanLookedUp ? NamesKey(names) : null;
        _lanLookedUpAt = _time.GetUtcNow();
        _lanUsersPending = false;
        Volatile.Write(ref _lanRetryAfterTicks, 0);
        _config = MediaMtxConfig.Create(new MediaMtxIngestOptions(settings.Relay.IngestPort, lan, _lanLookup.Addresses), _paths.RuntimeDir, apiPort, new MediaMtxRuntimeSecrets(_publishKey, readerPass, _apiPass));
        SetStatus(BuildOfflineStatus(RelayPhase.Starting, null), force: true);
        try
        {
            var exe = _tools.MediaMtxPath;
            if (string.IsNullOrWhiteSpace(exe))
            {
                throw new Win32Exception("MediaMTX is missing.");
            }

            var process = _processLauncher.Start(exe, [_config.ConfigPath], _paths.RuntimeDir);
            _mediaMtx = process;
            Adopt(process, "streaming relay (MediaMTX)");

            _ = ReadProcessLinesAsync(process.StandardOutput, line => { _lastMediaMtxLine = _masker.Mask(line); _logger.LogInformation("MediaMTX: {Line}", _lastMediaMtxLine); }, CancellationToken.None);
            _ = ReadProcessLinesAsync(process.StandardError, line => { _lastMediaMtxLine = _masker.Mask(line); _logger.LogWarning("MediaMTX: {Line}", _lastMediaMtxLine); }, CancellationToken.None);
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _logger.LogError(ex, "MediaMTX could not start.");
            SetStatus(BuildOfflineStatus(RelayPhase.Error, "Windows blocked the streaming relay (MediaMTX) from starting. Your antivirus may have quarantined it — allow it, then click Repair in Settings > Tools."), force: true);
            return;
        }

        if (waitForApi && !await WaitForApiAsync(_config, _apiPass, cancellationToken).ConfigureAwait(false))
        {
            SetStatus(BuildOfflineStatus(RelayPhase.Error, "The local streaming relay didn't start. Try reinstalling the streaming tools." + (_lastMediaMtxLine is null ? string.Empty : " Detail: " + _lastMediaMtxLine)), force: true);
            return;
        }

        _runCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _lanStatus = lan ? LanIngest.Describe(names, _lanLookup, _lanLookedUp, _lanPort, LocalAddressToward) : LanIngestStatus.Off;
        SetStatus(BuildOfflineStatus(RelayPhase.WaitingForObs, null), force: true);
        _pollTask = Task.Run(() => PollLoopAsync(generation, _runCts.Token), CancellationToken.None);
        Task.Run(() => DetectVerticalEncoderAsync(CancellationToken.None), CancellationToken.None).FireAndLog(_logger, "DetectVerticalEncoderAsync");
    }

    private async Task StopCoreAsync(CancellationToken cancellationToken)
    {
        _runCts?.Cancel();
        if (_pollTask is not null)
        {
            await WaitNoThrowAsync(_pollTask).ConfigureAwait(false);
        }
        await StopAllDestinationsAsync(cancellationToken).ConfigureAwait(false);
        if (_recording is not null) await _recording.StopAsync().ConfigureAwait(false);
        await StopMediaMtxOnlyAsync(cancellationToken).ConfigureAwait(false);
        _keepAwake.SetActive(false);
    }
    public async Task ApplyNowAsync(string destinationId, CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Status.Phase != RelayPhase.Live || _config is null) return;
            DestinationSupervisor? old;
            lock (_gate) _supervisors.TryGetValue(destinationId, out old);
            if (old is not null)
            {
                await old.StopAsync(cancellationToken).ConfigureAwait(false);
                lock (_gate) _supervisors.Remove(destinationId);
            }

            lock (_gate) _destinationStartErrors.Remove(destinationId);
            var destination = _settings.Current.Destinations.FirstOrDefault(d => string.Equals(d.Id, destinationId, StringComparison.OrdinalIgnoreCase));
            if (destination is not null)
            {
                var snapshot = DestinationSettingsSnapshot.From(destination, _secrets.Get(SecretNames.DestinationKey(destination.Id)), _settings.Current.Relay);
                if (snapshot.Enabled)
                {
                    // Her change may be the one that makes TikTok's own picture work (or changes its size), so it's asked for again.
                    await RetryVerticalPictureAsync(cancellationToken).ConfigureAwait(false);
                    await StartDestinationAsync(snapshot, _config, cancellationToken).ConfigureAwait(false);
                }
            }

            await StopVerticalPictureIfUnusedAsync().ConfigureAwait(false);
            PublishStatus();
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }
    public async Task RegeneratePublishKeyAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Status.Phase == RelayPhase.Live) throw new InvalidOperationException("Stop streaming before changing the OBS stream key.");
            var key = RandomNumberGenerator.GetString("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789", 32);
            _secrets.Set(SecretNames.PublishKey, key);
            _publishKey = key;
            _secretRegistry.Register(key);
            await StopCoreAsync(cancellationToken).ConfigureAwait(false);
            await StartMediaMtxCoreAsync(cancellationToken, waitForApi: true).ConfigureAwait(false);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }
    public async Task<EncoderInfo> DetectVerticalEncoderAsync(CancellationToken cancellationToken = default)
    {
        if (_cachedEncoder is not null) return _cachedEncoder;
        var preference = _settings.Current.Relay.Encoder;
        var candidates = preference == EncoderPreference.Auto ? ["h264_nvenc", "h264_qsv", "h264_amf", "libx264"] : new[] { EncoderName(preference), "libx264" }.Distinct(StringComparer.Ordinal).ToArray();
        foreach (var candidate in candidates)
        {
            if (await ProbeEncoderAsync(candidate, cancellationToken).ConfigureAwait(false)) return Remember(preference, DescribeEncoder(candidate, preference != EncoderPreference.Auto && candidate == "libx264"));
        }
        return Remember(preference, DescribeEncoder("libx264", true));
    }

    // A detection that started before the preference changed must not leave its answer behind.
    private EncoderInfo Remember(EncoderPreference preference, EncoderInfo found)
    {
        if (preference == _settings.Current.Relay.Encoder) _cachedEncoder = found;
        return found;
    }

    public BandwidthEstimate EstimateBandwidth(AppSettings settings)
    {
        var copy = settings.Destinations.Count(d => d.Enabled && d.Mode == DestinationMode.Copy);
        var vertical = settings.Destinations.Count(d => d.Enabled && d.Mode != DestinationMode.Copy);
        var total = copy * (settings.Relay.ObsVideoBitrateKbps + settings.Relay.ObsAudioBitrateKbps) + vertical * (FfmpegArgs.VerticalBitrateKbps(settings.Relay) + settings.Relay.ObsAudioBitrateKbps);
        var recommended = (int)Math.Ceiling(total * 1.33 / 1000.0);
        var platforms = copy + vertical;
        var summary = platforms == 0 ? "No platforms are enabled yet." : $"About {Math.Ceiling(total / 1000.0):0} Mbps of upload for {platforms} platform{(platforms == 1 ? string.Empty : "s")}. Your internet upload should be at least {recommended} Mbps.";
        return new BandwidthEstimate(total, copy, vertical, summary);
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _secrets.Changed -= OnSecretChanged;
        _tools.Changed -= OnToolsChanged;
        _runCts?.Dispose();
        _http.Dispose();
        _job.Dispose();
        _keepAwake.Dispose();
    }

    private async Task PollLoopAsync(int generation, CancellationToken cancellationToken)
    {
        var wasLive = false;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var config = _config;
                var apiPass = _apiPass;
                if (config is null || apiPass is null || _mediaMtx is null || _mediaMtx.HasExited)
                {
                    await HandleMediaMtxFailureAsync("The local streaming relay stopped.", cancellationToken).ConfigureAwait(false);
                    break;
                }

                var ingest = await _mediaMtxApi.GetLiveAsync(config, apiPass, cancellationToken).ConfigureAwait(false);
                _apiFailureCount = 0;
                _apiFailureLogged = false;
                if (ingest is not null && !wasLive)
                {
                    wasLive = true;
                    _mediaRestartFailures = 0;
                    await StartLiveAsync(config, ingest, cancellationToken).ConfigureAwait(false);
                }
                else if (ingest is not null)
                {
                    UpdateIngest(ingest);
                }
                else if (wasLive)
                {
                    wasLive = false;
                    if (_recording is not null) await _recording.StopAsync().ConfigureAwait(false);
                    await StopAllDestinationsAsync(cancellationToken).ConfigureAwait(false);
                    _keepAwake.SetActive(false);
                    SetStatus(BuildOfflineStatus(RelayPhase.WaitingForObs, null), force: true);
                    Changed?.Invoke(this, EventArgs.Empty);
                }
                else if (LanIngest.IsWanted(_settings.Current) != _lanRunning || _settings.Current.Relay.IngestPort != _lanPort)
                {
                    // "Allow OBS on another PC" (or the video engine, or the port) changed: while nothing is arriving, the relay
                    // starts again listening the new way. This loop ends first, so nothing can go live in between.
                    RestartForLanChange(generation);
                    break;
                }
                else
                {
                    SetStatus(BuildOfflineStatus(RelayPhase.WaitingForObs, null), force: false);
                }

                LookUpOtherPcIfDue(generation);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _apiFailureCount++;
                if (!_apiFailureLogged)
                {
                    _apiFailureLogged = true;
                    _logger.LogWarning(ex, "Couldn't read relay status.");
                }
                if (_apiFailureCount >= 3)
                {
                    await HandleMediaMtxFailureAsync("The local streaming relay stopped responding.", cancellationToken).ConfigureAwait(false);
                    break;
                }
            }
            await Task.Delay(TimeSpan.FromSeconds(1), _time, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task HandleMediaMtxFailureAsync(string problem, CancellationToken cancellationToken)
    {
        await StopAllDestinationsAsync(CancellationToken.None).ConfigureAwait(false);
        _keepAwake.SetActive(false);
        await StopMediaMtxOnlyAsync(CancellationToken.None, cancelRun: false).ConfigureAwait(false);
        _mediaRestartFailures++;
        if (_mediaRestartFailures > 3)
        {
            SetStatus(BuildOfflineStatus(RelayPhase.Error, "The local streaming relay keeps stopping." + (_lastMediaMtxLine is null ? string.Empty : " Detail: " + _lastMediaMtxLine)), force: true);
            return;
        }

        var delay = MediaMtxRestartBackoff.Delay(_mediaRestartFailures);
        SetStatus(BuildOfflineStatus(RelayPhase.Starting, problem + $" Restarting in {delay.TotalSeconds:0} seconds."), force: true);
        try { await Task.Delay(delay, _time, cancellationToken).ConfigureAwait(false); } catch (OperationCanceledException) { return; }
        _ = Task.Run(async () =>
        {
            await _lifecycleGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                await StartMediaMtxCoreAsync(CancellationToken.None, waitForApi: true).ConfigureAwait(false);
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }, CancellationToken.None);
    }

    /// <summary>Starts the relay again, listening on the home network or on this PC only, unless something else restarted or stopped it first.</summary>
    private void RestartForLanChange(int generation) => _ = Task.Run(async () =>
    {
        await _lifecycleGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            if (generation != Volatile.Read(ref _runGeneration) || _mediaMtx is null) return;
            _logger.LogInformation("Restarting the streaming relay for the \"Allow OBS on another PC\" setting.");
            await StopCoreAsync(CancellationToken.None).ConfigureAwait(false);
            await StartMediaMtxCoreAsync(CancellationToken.None, waitForApi: true).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't restart the streaming relay for the \"Allow OBS on another PC\" setting.");
            SetStatus(BuildOfflineStatus(RelayPhase.Error, "The local streaming relay couldn't start again. Restart Stream Studio."), force: true);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }, CancellationToken.None);

    /// <summary>
    /// Looks up her other PC again when its name changed, and every <see cref="LanLookupInterval"/> anyway: a computer
    /// name's address can change, and so can this PC's own address, which Settings shows as the Server for OBS there.
    /// Runs in the background; one lookup at a time.
    /// </summary>
    private void LookUpOtherPcIfDue(int generation)
    {
        if (!_lanRunning || _time.GetUtcNow().UtcTicks < Volatile.Read(ref _lanRetryAfterTicks))
        {
            return;
        }

        var names = LanIngest.OtherPcNames(_settings.Current);
        var key = NamesKey(names);
        var changed = !string.Equals(key, _lanNamesKey, StringComparison.Ordinal);
        var stale = _time.GetUtcNow() - _lanLookedUpAt >= LanLookupInterval;
        if ((changed || stale) && Interlocked.CompareExchange(ref _lanLookupBusy, 1, 0) == 0)
        {
            Task.Run(() => LookUpOtherPcAsync(names, key, generation), CancellationToken.None).FireAndLog(_logger, "LookUpOtherPcAsync");
        }
    }

    private async Task LookUpOtherPcAsync(IReadOnlyList<string> names, string key, int generation)
    {
        try
        {
            var lookup = await LanIngest.LookUpAsync(names, ResolveName, LanLookupTimeout, CancellationToken.None).ConfigureAwait(false);
            await _lifecycleGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                if (generation != Volatile.Read(ref _runGeneration) || !_lanRunning || _config is not { } config || _mediaMtx is null || _publishKey is null || _readerPass is null || _apiPass is null)
                {
                    return;
                }

                if (_lanUsersPending || !lookup.SameAddresses(_lanLookup))
                {
                    // The file keeps the new list for MediaMTX's next start or reload, and the control API makes it apply
                    // it now: MediaMTX can miss a rewritten file. Only who may send changes, so a picture that's already
                    // arriving keeps going; a PC that's no longer on the list can't start again. Until MediaMTX takes a
                    // list, it may use either one, so the next try sends the list again even if the addresses went back.
                    _lanUsersPending = true;
                    var updated = MediaMtxConfig.Create(new MediaMtxIngestOptions(_lanPort, true, lookup.Addresses), _paths.RuntimeDir, config.ApiPort, new MediaMtxRuntimeSecrets(_publishKey, _readerPass, _apiPass));
                    _config = updated;
                    using var timeout = new CancellationTokenSource(LanUpdateTimeout, _time);
                    await _mediaMtxApi.SetUsersAsync(updated, _apiPass, timeout.Token).ConfigureAwait(false);
                    _lanUsersPending = false;
                    _logger.LogInformation("The streaming relay now lets in {Count} address(es) of the other PC.", lookup.Addresses.Count);
                }

                // Only now is the list in use, so only now does Settings show it.
                _lanLookup = lookup;
                _lanNamesKey = key;
                _lanLookedUp = true;
                _lanLookedUpAt = _time.GetUtcNow();
                _lanStatus = LanIngest.Describe(names, lookup, true, _lanPort, LocalAddressToward);
            }
            finally
            {
                _lifecycleGate.Release();
            }

            PublishStatus();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SocketException or HttpRequestException or OperationCanceledException)
        {
            // MediaMTX may still use the old list, so it isn't counted as applied: this tries again shortly.
            Volatile.Write(ref _lanRetryAfterTicks, (_time.GetUtcNow() + LanRetryDelay).UtcTicks);
            _logger.LogWarning(ex, "Couldn't update which PCs may send to the streaming relay.");
        }
        finally
        {
            Volatile.Write(ref _lanLookupBusy, 0);
        }
    }

    private static string NamesKey(IReadOnlyList<string> names) => string.Join('\n', names);
    private async Task StartLiveAsync(MediaMtxConfigDocument config, IngestInfo ingest, CancellationToken cancellationToken)
    {
        // A stream that arrives can't be refused, so an update sees it as a start until Live is published (the recording
        // reads its title first). Once an update has committed, the gate says no and the stream is taken anyway: the app is closing.
        IDisposable? start = null;
        _activityGate?.TryBeginStart(StudioBusy.Streaming, out start);
        try
        {
            if (_recording is not null) await _recording.StartAsync(config.ReaderUrl, cancellationToken).ConfigureAwait(false);
            _keepAwake.SetActive(true);
            var now = _time.GetUtcNow();
            SetStatus(new RelayStatus(RelayPhase.Live, now, ingest, BuildDestinationStatuses(), null, WarningsForIngest(ingest, _settings.Current)), force: true);
        }
        finally
        {
            start?.Dispose();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        await BeginVerticalPictureStreamAsync(cancellationToken).ConfigureAwait(false);
        foreach (var destination in _settings.Current.Destinations)
        {
            var snapshot = DestinationSettingsSnapshot.From(destination, _secrets.Get(SecretNames.DestinationKey(destination.Id)), _settings.Current.Relay);
            if (snapshot.Enabled && !string.IsNullOrWhiteSpace(snapshot.Key) && !string.IsNullOrWhiteSpace(snapshot.ServerUrl)) await StartDestinationAsync(snapshot, config, cancellationToken).ConfigureAwait(false);
        }

        await StopVerticalPictureIfUnusedAsync().ConfigureAwait(false);
        PublishStatus();
    }

    private async Task StartDestinationAsync(DestinationSettingsSnapshot snapshot, MediaMtxConfigDocument config, CancellationToken cancellationToken)
    {
        if (_tools.FfmpegPath is null) { RememberDestinationError(snapshot, "FFmpeg is not installed yet."); return; }
        var source = _settings.Current.Destinations.First(d => d.Id == snapshot.Id);
        var url = DestinationUrl.Build(snapshot.ServerUrl, snapshot.Key, source);
        if (!url.Success || url.Target is null) { RememberDestinationError(snapshot, url.Error ?? "Check the server address and stream key."); return; }
        FfmpegDestinationPlan plan;
        var usesPicture = false;
        if (snapshot.Mode == DestinationMode.Copy)
        {
            plan = FfmpegArgs.Build(config.ReaderUrl, source, url.Target, _settings.Current.Relay, FfmpegArgs.CopyEncoder, Status.Ingest);
        }
        else if (snapshot.Mode == DestinationMode.Vertical && !Volatile.Read(ref _pictureOff) && PlanVerticalPicture() is { } picture)
        {
            plan = FfmpegArgs.BuildVerticalCopy(config.VerticalReaderUrl, source, url.Target, picture.BitrateKbps);
            usesPicture = true;
        }
        else
        {
            // A re-encode takes an encoder, so TikTok's own picture stops first unless another destination forwards it.
            await StopVerticalPictureIfUnusedAsync().ConfigureAwait(false);
            var encoder = (await DetectVerticalEncoderAsync(cancellationToken).ConfigureAwait(false)).Encoder;
            plan = FfmpegArgs.Build(config.ReaderUrl, source, url.Target, _settings.Current.Relay, encoder, Status.Ingest);
        }

        var supervisor = new DestinationSupervisor(this, snapshot, plan, usesPicture, _tools.FfmpegPath, _time, _logger, _masker);
        lock (_gate) { _destinationStartErrors.Remove(snapshot.Id); _supervisors[snapshot.Id] = supervisor; }
        supervisor.Changed += (_, _) => PublishStatus();
        supervisor.Start();
    }



    private FfmpegDestinationPlan BuildCpuFallbackPlan(DestinationSettingsSnapshot snapshot, string targetUrl)
    {
        var current = _settings.Current.Destinations.First(d => d.Id == snapshot.Id);
        return FfmpegArgs.Build(_config!.ReaderUrl, current, targetUrl, _settings.Current.Relay, "libx264", Status.Ingest);
    }

    private void RememberDestinationError(DestinationSettingsSnapshot snapshot, string error)
    {
        lock (_gate)
        {
            _destinationStartErrors[snapshot.Id] = new DestinationStatus(snapshot.Id, snapshot.DisplayName, snapshot.Kind, snapshot.Mode, DestinationPhase.Stopped, null, null, null, 0, null, error, null, false, null);
        }
    }
    private void UpdateIngest(IngestInfo ingest)
    {
        PublishComputed(() =>
        {
            var warnings = WarningsForIngest(ingest, _settings.Current);
            var destinations = BuildDestinationStatuses();
            return s => s with { Ingest = ingest, Warnings = warnings, Destinations = destinations };
        });
    }

    private IReadOnlyList<string> WarningsForIngest(IngestInfo ingest, AppSettings settings)
    {
        var warnings = new List<string>();
        if (!string.IsNullOrWhiteSpace(ingest.VideoCodec) && !ingest.VideoCodec.Contains("H264", StringComparison.OrdinalIgnoreCase) && !ingest.VideoCodec.Contains("AVC", StringComparison.OrdinalIgnoreCase)) warnings.Add($"OBS is sending {ingest.VideoCodec} video. Twitch and TikTok need H.264 — in OBS choose x264 or NVIDIA NVENC H.264.");
        if (!string.IsNullOrWhiteSpace(ingest.AudioCodec) && !ingest.AudioCodec.Contains("MPEG-4 Audio", StringComparison.OrdinalIgnoreCase) && !ingest.AudioCodec.Contains("AAC", StringComparison.OrdinalIgnoreCase)) warnings.Add($"OBS is sending {ingest.AudioCodec} audio. Twitch and TikTok need AAC audio.");
        if (settings.Destinations.Any(d => d.Kind == DestinationKind.Twitch && d.Enabled && d.Mode != DestinationMode.Copy)) warnings.Add("Twitch should use Landscape / Copy so it stays the best-quality stream.");
        lock (_gate) warnings.AddRange(_supervisors.Values.SelectMany(s => s.Warnings));
        return warnings.Distinct(StringComparer.Ordinal).ToArray();
    }

    private RelayStatus BuildOfflineStatus(RelayPhase phase, string? problem) => new(phase, null, null, BuildDestinationStatuses(), problem, []);

    private IReadOnlyList<DestinationStatus> BuildDestinationStatuses()
    {
        var list = new List<DestinationStatus>();
        var settings = _settings.Current;
        var currentPhase = Status?.Phase ?? RelayPhase.Stopped;
        foreach (var destination in settings.Destinations)
        {
            DestinationSupervisor? supervisor;
            DestinationStatus? startError;
            lock (_gate)
            {
                _supervisors.TryGetValue(destination.Id, out supervisor);
                _destinationStartErrors.TryGetValue(destination.Id, out startError);
            }
            if (supervisor is not null)
            {
                list.Add(supervisor.Status with { PendingChanges = HasPendingChanges(destination, supervisor.Snapshot) });
                continue;
            }
            if (startError is not null)
            {
                list.Add(startError);
                continue;
            }
            var key = _secrets.Get(SecretNames.DestinationKey(destination.Id));
            var phase = !destination.Enabled ? DestinationPhase.Off : currentPhase == RelayPhase.Live ? DestinationPhase.Stopped : DestinationPhase.Waiting;
            var error = destination.Enabled && string.IsNullOrWhiteSpace(key) ? $"Add your {destination.DisplayName} stream key." : null;
            if (destination.Enabled && string.IsNullOrWhiteSpace(destination.ServerUrl)) error = $"Add your {destination.DisplayName} server address.";
            list.Add(new DestinationStatus(destination.Id, destination.DisplayName, destination.Kind, destination.Mode, phase, null, null, null, 0, null, error, null, false, null));
        }
        return list;
    }

    private bool HasPendingChanges(DestinationSettings current, DestinationSettingsSnapshot snapshot)
    {
        var latest = DestinationSettingsSnapshot.From(current, _secrets.Get(SecretNames.DestinationKey(current.Id)), _settings.Current.Relay);
        return !string.Equals(latest.Fingerprint, snapshot.Fingerprint, StringComparison.Ordinal);
    }

    private void PublishStatus()
    {
        PublishComputed(() =>
        {
            var ingest = Status.Ingest;
            var destinations = BuildDestinationStatuses();
            var warnings = ingest is null ? null : WarningsForIngest(ingest, _settings.Current);
            return s => s with { Destinations = destinations, Warnings = warnings ?? s.Warnings };
        });
    }

    private void SetStatus(RelayStatus status, bool force) => SetStatus(_ => status, force);

    /// <summary>
    /// Works out a change from the current picture, then applies it only if no other status change landed meanwhile,
    /// so a slow publish can't put an old destination list back after a stop. After a few tries the stale update is
    /// discarded, because whatever changed the status installed fresh data.
    /// </summary>
    private void PublishComputed(Func<Func<RelayStatus, RelayStatus>> compute)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            int version;
            lock (_gate) version = _statusVersion;

            var change = compute();
            if (SetStatus(change, force: false, version)) return;
        }
        // Still racing after the retries: drop the stale update rather than apply it over a newer status.
    }

    // Changes that keep part of the old status are applied under the lock, so a request, timer or event can't overwrite each other.
    private bool SetStatus(Func<RelayStatus, RelayStatus> change, bool force, int? expectedVersion = null)
    {
        var raiseNow = false;
        lock (_gate)
        {
            if (expectedVersion is { } expected && expected != _statusVersion) return false;
            _statusVersion++;
            Status = change(Status);
            var now = _time.GetUtcNow();
            if (force || now - _lastRaised >= TimeSpan.FromMilliseconds(250))
            {
                _lastRaised = now;
                _trailingStatusPending = false;
                raiseNow = true;
            }
            else
            {
                _trailingStatusPending = true;
                var due = TimeSpan.FromMilliseconds(250) - (now - _lastRaised);
                _trailingStatusTimer ??= _time.CreateTimer(static state => ((RelayEngine)state!).FireTrailingStatusChanged(), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                _trailingStatusTimer.Change(due, Timeout.InfiniteTimeSpan);
            }
        }

        if (raiseNow)
        {
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        return true;
    }

    private void FireTrailingStatusChanged()
    {
        var shouldRaise = false;
        lock (_gate)
        {
            if (_trailingStatusPending)
            {
                _trailingStatusPending = false;
                _lastRaised = _time.GetUtcNow();
                shouldRaise = true;
            }
        }

        if (shouldRaise)
        {
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    private async Task<IngestInfo?> GetIngestAsync(MediaMtxConfigDocument config, string apiPass, CancellationToken cancellationToken)
    {
        return await _mediaMtxApi.GetLiveAsync(config, apiPass, cancellationToken).ConfigureAwait(false);
    }
    private async Task<bool> WaitForApiAsync(MediaMtxConfigDocument config, string apiPass, CancellationToken cancellationToken)
    {
        var deadline = _time.GetUtcNow() + TimeSpan.FromSeconds(10);
        while (_time.GetUtcNow() < deadline && !cancellationToken.IsCancellationRequested)
        {
            try
            {
                _ = await _mediaMtxApi.GetLiveAsync(config, apiPass, cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (HttpRequestException) { }
            catch (InvalidOperationException) { }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { }
            await Task.Delay(TimeSpan.FromMilliseconds(200), _time, cancellationToken).ConfigureAwait(false);
        }
        return false;
    }

    private string EnsurePublishKey()
    {
        var key = _secrets.Get(SecretNames.PublishKey);
        if (!string.IsNullOrWhiteSpace(key))
        {
            _secretRegistry.Register(key);
            return key;
        }
        key = RandomNumberGenerator.GetString("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789", 32);
        _secrets.Set(SecretNames.PublishKey, key);
        _secretRegistry.Register(key);
        return key;
    }

    private async Task StopAllDestinationsAsync(CancellationToken cancellationToken)
    {
        DestinationSupervisor[] supervisors;
        lock (_gate)
        {
            supervisors = _supervisors.Values.ToArray();
            _supervisors.Clear();
        }
        await Task.WhenAll(supervisors.Select(s => s.StopAsync(cancellationToken))).ConfigureAwait(false);
        await StopVerticalPictureAsync().ConfigureAwait(false);
    }

    private async Task StopMediaMtxOnlyAsync(CancellationToken cancellationToken, bool cancelRun = true)
    {
        if (cancelRun)
        {
            _runCts?.Cancel();
        }
        var process = _mediaMtx;
        _mediaMtx = null;
        _lanRunning = false;
        _lanStatus = LanIngestStatus.Off;
        if (process is not null)
        {
            await StopProcessAsync(process, cancellationToken).ConfigureAwait(false);
            process.Dispose();
        }
    }

    /// <summary>
    /// The test picture an encoder must accept. Graphics-card encoders refuse tiny frames (an RTX card's NVENC says
    /// "Frame Dimension less than the minimum supported value" at 128x128), which made Auto fall back to the processor.
    /// </summary>
    internal const string EncoderProbeSource = "testsrc2=size=256x256:rate=5";

    private async Task<bool> ProbeEncoderAsync(string encoder, CancellationToken cancellationToken)
    {
        var ffmpeg = _tools.FfmpegPath;
        if (ffmpeg is null) return encoder == "libx264";
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(10));
        using var process = _processLauncher.Start(ffmpeg, ["-hide_banner", "-loglevel", "error", "-f", "lavfi", "-i", EncoderProbeSource, "-frames:v", "5", "-c:v", encoder, "-f", "null", "-"], _paths.RuntimeDir);
        Adopt(process, "encoder check (FFmpeg)");
        // Drain both pipes: an unread pipe fills after a few KB and would stall a chatty failing probe until the timeout.
        var drain = Task.WhenAll(
            ReadProcessLinesAsync(process.StandardOutput, static _ => { }, cts.Token),
            ReadProcessLinesAsync(process.StandardError, static _ => { }, cts.Token));
        try
        {
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            await drain.WaitAsync(cts.Token).ConfigureAwait(false);
            return process.ExitCode == 0;
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            return false;
        }
    }

    private static EncoderInfo DescribeEncoder(string encoder, bool fallback) => encoder switch
    {
        "h264_nvenc" => new EncoderInfo(encoder, "NVIDIA graphics card (NVENC)", true, null),
        "h264_qsv" => new EncoderInfo(encoder, "Intel graphics (Quick Sync)", true, null),
        "h264_amf" => new EncoderInfo(encoder, "AMD graphics card (AMF)", true, null),
        _ => new EncoderInfo("libx264", "CPU (x264)", false, fallback ? "Vertical video will use your CPU; if the stream stutters choose Light." : null),
    };

    private static string EncoderName(EncoderPreference preference) => preference switch
    {
        EncoderPreference.Nvenc => "h264_nvenc",
        EncoderPreference.Qsv => "h264_qsv",
        EncoderPreference.Amf => "h264_amf",
        _ => "libx264",
    };

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        var encoder = _settings.Current.Relay.Encoder;
        if (encoder != _cachedEncoderPreference)
        {
            _cachedEncoderPreference = encoder;
            _cachedEncoder = null;
            if (_tools.IsReady)
            {
                Task.Run(() => DetectVerticalEncoderAsync(CancellationToken.None), CancellationToken.None).FireAndLog(_logger, "DetectVerticalEncoderAsync");
            }
        }
        PublishStatus();
    }
    private void OnSecretChanged(object? sender, string name) => PublishStatus();
    private void OnToolsChanged(object? sender, EventArgs e)
    {
        if (_tools.IsReady)
        {
            _ = Task.Run(async () =>
            {
                await DetectVerticalEncoderAsync(CancellationToken.None).ConfigureAwait(false);
                if (Status.Phase == RelayPhase.Stopped)
                {
                    await StartAsync(CancellationToken.None).ConfigureAwait(false);
                }
            }, CancellationToken.None);
        }
    }

    private static async Task ReadProcessLinesAsync(StreamReader reader, Action<string> line, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var value = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (value is null) break;
                line(value);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
    }

    private static async Task StopProcessAsync(IChildProcess process, CancellationToken cancellationToken)
    {
        if (process.HasExited) return;
        try
        {
            await process.StandardInput.WriteLineAsync("q").ConfigureAwait(false);
            await process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException) { }
        catch (IOException) { }
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(ProcessShutdownTimeout);
        try { await process.WaitForExitAsync(cts.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { TryKill(process); }
    }

    private static void TryKill(IChildProcess process) => ProcessKill.TryKillTree(process, static ex => ex is InvalidOperationException or Win32Exception);

    /// <summary>Ties a helper the relay started to Stream Studio, so it can never outlive the app.</summary>
    private void Adopt(IChildProcess process, string role)
    {
        if (process.InnerProcess is not { } inner)
        {
            return;
        }

        if (_helpers is not null)
        {
            _helpers.Track(inner, role);
        }
        else
        {
            _job.Assign(inner);
        }
    }

    private static async Task WaitNoThrowAsync(Task task)
    {
        try { await task.ConfigureAwait(false); } catch (OperationCanceledException) { } catch (Exception) { }
    }

    private static bool CanBind(IPAddress address, int port)
    {
        try { var listener = new TcpListener(address, port); listener.Start(); listener.Stop(); return true; }
        catch (SocketException) { return false; }
    }

    internal const string TestApiPortVariable = "STREAMSTUDIO_TEST_RELAY_API_PORT";

    /// <summary>
    /// The port for MediaMTX's control API (127.0.0.1 only). Normally any free one; a test copy of the app (one with its
    /// own data root) can pin it with <see cref="TestApiPortVariable"/>, so tests stay inside their own port range.
    /// </summary>
    internal static int ChooseApiPort(Func<string, string?> environment)
    {
        if (!string.IsNullOrWhiteSpace(environment(AppPaths.DataRootVariable))
            && int.TryParse(environment(TestApiPortVariable), NumberStyles.None, CultureInfo.InvariantCulture, out var pinned)
            && pinned is >= 1024 and <= 65535
            && CanBind(IPAddress.Loopback, pinned))
        {
            return pinned;
        }

        return GetFreeLoopbackPort();
    }

    private static int GetFreeLoopbackPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string RandomSecret(string prefix) => prefix + RandomNumberGenerator.GetString("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789", 32);
}
























