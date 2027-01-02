using System.Text.Json;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Obs.Requests;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.Recording;

/// <param name="Elapsed">How long the video is so far (pauses aren't counted).</param>
/// <param name="VoiceTrack">The video has a second, voice-only sound track (her microphones).</param>
/// <param name="Marks">Moments she marked, as times in the video.</param>
public sealed record OfflineRecordingStatus(
    StreamRecordingPhase Phase = StreamRecordingPhase.Idle,
    string? FilePath = null,
    string? Problem = null,
    bool Paused = false,
    TimeSpan Elapsed = default,
    bool VoiceTrack = false,
    IReadOnlyList<TimeSpan>? Marks = null)
{
    public IReadOnlyList<TimeSpan> MarkList => Marks ?? [];

    public bool Active => Phase is StreamRecordingPhase.Starting or StreamRecordingPhase.Recording or StreamRecordingPhase.Finishing;
}

/// <summary>Records the built-in engine's picture and sound to a local video, without going live.</summary>
public interface IOfflineRecording : INotifyChanged
{
    OfflineRecordingStatus Status { get; }
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);

    /// <summary>Starts a recording, or stops the one in progress.</summary>
    Task ToggleAsync(CancellationToken cancellationToken = default);

    /// <summary>Pauses or resumes; nothing is recorded while paused.</summary>
    Task SetPausedAsync(bool paused, CancellationToken cancellationToken = default);

    /// <summary>Marks this moment for editing later. Returns its time in the video, or null when not recording.</summary>
    Task<TimeSpan?> MarkAsync(CancellationToken cancellationToken = default);
}

/// <summary>Which mixer sources are her voice: every microphone, so a guest's mic is on the voice track too.</summary>
public static class OfflineRecordingVoices
{
    public static IReadOnlyList<string> Names(ObsAudioState? audio) =>
        audio is null ? [] : audio.Channels.Where(c => c.IsMicrophone || c.IsMainMic).Select(c => c.Name).Distinct(StringComparer.Ordinal).ToArray();
}

internal sealed class OfflineRecording : IOfflineRecording, IDisposable
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    // A recording whose length stands still this long while it should be growing is worth a line in the log.
    private static readonly TimeSpan StallAfter = TimeSpan.FromSeconds(10);
    private readonly IObsConnection _connection;
    private readonly IObsController _obs;
    private readonly IRelayEngine _relay;
    private readonly IObsAudio? _audio;
    private readonly AppPaths _paths;
    private readonly ILogger<OfflineRecording> _logger;
    private readonly TimeProvider _time;
    private readonly IStudioActivityGate? _activityGate;
    private readonly ITimer _ticker;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Lock _statusGate = new();
    private OfflineRecordingStatus _status = new();
    private int _ticking;
    private TimeSpan _lastLength;
    private long _lastGrowth;
    private int _stalled; // 1 while a stall has been logged; ends with a log line however the recording leaves Recording

    public OfflineRecording(
        IObsConnection connection, IObsController obs, IRelayEngine relay, AppPaths paths,
        ILogger<OfflineRecording> logger, IObsAudio? audio = null, TimeProvider? time = null,
        IStudioActivityGate? activityGate = null)
    {
        _connection = connection;
        _obs = obs;
        _relay = relay;
        _audio = audio;
        _paths = paths;
        _logger = logger;
        _time = time ?? TimeProvider.System;
        _activityGate = activityGate;
        _ticker = _time.CreateTimer(_ => _ = TickAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _connection.EventReceived += OnEvent;
        _connection.Disconnected += OnDisconnected;
        _connection.Connected += OnConnected;
    }

    public OfflineRecordingStatus Status { get { lock (_statusGate) return _status; } }
    public event EventHandler? Changed;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        IDisposable? start = null;
        if (_activityGate is not null && !_activityGate.TryBeginStart(StudioBusy.Recording, out start))
            throw new InvalidOperationException("Stream Studio is closing for an update, so the recording cannot start right now.");
        using var startLease = start;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Status.Active)
                throw new InvalidOperationException("A recording is already in progress.");
            if (!_connection.IsConnected || !_obs.Status.BuiltInEngine)
                throw new InvalidOperationException("Start the built-in video engine before recording.");
            if (_obs.Status.Streaming || _relay.Status.Phase == RelayPhase.Live)
                throw new InvalidOperationException("Stop streaming before starting an offline recording.");

            Directory.CreateDirectory(_paths.StreamRecordingsDir);
            var file = Path.Combine(_paths.StreamRecordingsDir, $"Video-{DateTime.Now:yyyy-MM-dd-HHmmss}-{Guid.NewGuid():N}.mp4");
            Set(new(StreamRecordingPhase.Starting, file));
            _lastLength = TimeSpan.Zero;
            _lastGrowth = _time.GetTimestamp();
            Volatile.Write(ref _stalled, 0);
            var answer = await _connection.SendAsync(new EngineStartRecording(file, OfflineRecordingVoices.Names(_audio?.State)), cancellationToken).ConfigureAwait(false);
            var voiceTrack = answer.ValueKind == JsonValueKind.Object && answer.TryGetProperty("voiceTrack", out var voice) && voice.ValueKind == JsonValueKind.True;
            Update(s => s with { VoiceTrack = voiceTrack });
            SaveDetails();
            _ticker.Change(TickInterval, TickInterval);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ObsException or ObsRequestException or TimeoutException)
        {
            _logger.LogWarning(ex, "Could not start offline recording");
            await ReconcileAsync(ex is InvalidOperationException ? ex.Message : "The recording could not start. Check the video engine and free space, then try again.").ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Status.Phase is not (StreamRecordingPhase.Starting or StreamRecordingPhase.Recording or StreamRecordingPhase.Failed))
                throw new InvalidOperationException("There is no recording to stop.");
            Update(s => s with { Phase = StreamRecordingPhase.Finishing });
            await _connection.SendAsync(new EngineStopRecording(), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObsException or ObsRequestException or TimeoutException)
        {
            _logger.LogWarning(ex, "Could not stop offline recording");
            await ReconcileAsync("The recording could not be stopped. Check the video engine; footage already saved is kept.").ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public Task ToggleAsync(CancellationToken cancellationToken = default) =>
        Status.Phase is StreamRecordingPhase.Starting or StreamRecordingPhase.Recording ? StopAsync(cancellationToken)
        : Status.Phase == StreamRecordingPhase.Finishing ? Task.CompletedTask
        : StartAsync(cancellationToken);

    public async Task SetPausedAsync(bool paused, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Status.Phase != StreamRecordingPhase.Recording || Status.Paused == paused) return;
            var answer = await _connection.SendAsync(new EnginePauseRecording(paused), cancellationToken).ConfigureAwait(false);
            Apply(answer);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObsException or ObsRequestException or TimeoutException)
        {
            _logger.LogWarning(ex, "Could not pause or resume offline recording");
            Update(s => s with { Problem = paused ? "The recording couldn't pause. It's still recording." : "The recording couldn't resume. Try again." });
        }
        finally { _gate.Release(); }
    }

    public async Task<TimeSpan?> MarkAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Status.Phase != StreamRecordingPhase.Recording) return null;
            var answer = await _connection.SendAsync(new GetRecordStatus(), cancellationToken).ConfigureAwait(false);
            Apply(answer);
            var at = Status.Elapsed;
            Update(s => s with { Marks = s.MarkList.Append(at).Order().ToArray() });
            SaveDetails();
            return at;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObsException or ObsRequestException or TimeoutException)
        {
            _logger.LogWarning(ex, "Could not mark the recording");
            return null;
        }
        finally { _gate.Release(); }
    }

    private async Task TickAsync()
    {
        if (Status.Phase != StreamRecordingPhase.Recording || !_connection.IsConnected || Interlocked.Exchange(ref _ticking, 1) != 0) return;
        try { Apply(await _connection.SendAsync(new GetRecordStatus()).ConfigureAwait(false)); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObsException or ObsRequestException or TimeoutException)
        {
            _logger.LogDebug(ex, "Could not read the recording's length");
        }
        finally
        {
            WatchLength();
            Volatile.Write(ref _ticking, 0);
        }
    }

    /// <summary>Logs once when the length stops growing while recording, and once when it grows again. Nothing changes on screen.</summary>
    private void WatchLength()
    {
        var status = Status;
        var now = _time.GetTimestamp();
        if (status.Phase != StreamRecordingPhase.Recording || status.Paused)
        {
            if (Interlocked.Exchange(ref _stalled, 0) == 1) _logger.LogInformation("The recording's length stopped being watched while it was paused or stopped ({Length:0.0} s)", _lastLength.TotalSeconds);
            _lastLength = status.Elapsed;
            _lastGrowth = now;
            return;
        }

        if (status.Elapsed > _lastLength)
        {
            if (Interlocked.Exchange(ref _stalled, 0) == 1) _logger.LogInformation("The recording's length is growing again ({Length:0.0} s)", status.Elapsed.TotalSeconds);
            _lastLength = status.Elapsed;
            _lastGrowth = now;
        }
        else if (Volatile.Read(ref _stalled) == 0 && _time.GetElapsedTime(_lastGrowth, now) >= StallAfter)
        {
            // Checked under the gate, so a stop in between can't leave a stall that nothing closes.
            bool stillRecording;
            lock (_statusGate)
            {
                stillRecording = _status.Phase == StreamRecordingPhase.Recording && !_status.Paused;
                if (stillRecording) Volatile.Write(ref _stalled, 1);
            }

            if (stillRecording) _logger.LogWarning("The recording's length hasn't grown for {Seconds:0} s (stuck at {Length:0.0} s)", _time.GetElapsedTime(_lastGrowth, now).TotalSeconds, _lastLength.TotalSeconds);
        }
    }

    /// <summary>Takes the length and paused state from the engine's answer, when it's about this recording.</summary>
    private void Apply(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Object) return;
        var hasPath = answer.TryGetProperty("outputPath", out var path) && path.ValueKind == JsonValueKind.String;
        var answeredPath = hasPath ? path.GetString() : null;
        Update(status =>
        {
            if (hasPath && answeredPath != status.FilePath) return status;
            if (answer.TryGetProperty("outputDuration", out var duration) && duration.TryGetDouble(out var ms) && double.IsFinite(ms) && ms >= 0)
                status = status with { Elapsed = TimeSpan.FromMilliseconds(ms) };
            if (answer.TryGetProperty("outputPaused", out var paused) && paused.ValueKind is JsonValueKind.True or JsonValueKind.False)
                status = status with { Paused = paused.ValueKind == JsonValueKind.True };
            return status;
        });
    }

    private void SaveDetails()
    {
        if (Status.FilePath is not { } file) return;
        try { new RecordingDetails(Status.VoiceTrack, Status.MarkList.Select(m => Math.Round(m.TotalSeconds, 3)).ToArray()).Write(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not save the recording's marks");
        }
    }

    private void OnEvent(object? sender, ObsEvent e)
    {
        if (e.EventType != "RecordStateChanged") return;
        var data = e.EventData;
        if (!_obs.Status.BuiltInEngine || !data.TryGetProperty("outputPath", out var eventPath)) return;
        var path = eventPath.GetString();
        if (!data.TryGetProperty("outputActive", out var active)) return;
        if (active.ValueKind == JsonValueKind.True)
        {
            var paused = data.TryGetProperty("outputPaused", out var p) && p.ValueKind == JsonValueKind.True;
            Update(s => s.FilePath is null || s.FilePath != path ? s
                : s with { Phase = s.Phase == StreamRecordingPhase.Finishing ? StreamRecordingPhase.Finishing : StreamRecordingPhase.Recording, Paused = paused, Problem = null });
        }
        else if (active.ValueKind == JsonValueKind.False)
        {
            var success = data.TryGetProperty("success", out var result) && result.ValueKind == JsonValueKind.True;
            var mine = false;
            Update(s =>
            {
                mine = s.FilePath is not null && s.FilePath == path;
                return !mine ? s : s with
                {
                    Phase = success ? StreamRecordingPhase.Idle : StreamRecordingPhase.Failed,
                    Paused = false,
                    Problem = success ? null : "Recording stopped unexpectedly. Check free space; footage already saved is kept.",
                };
            });
            if (mine) _ticker.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnDisconnected(object? sender, EventArgs e)
    {
        Update(s => s.Active ? s with { Phase = StreamRecordingPhase.Failed, Problem = "The video engine disconnected. Footage already saved is kept." } : s);
    }

    private void OnConnected(object? sender, EventArgs e)
    {
        if (Status.Phase == StreamRecordingPhase.Failed && Status.FilePath is not null && _obs.Status.BuiltInEngine)
            _ = ReconcileAsync("The video engine disconnected. Check your saved footage.");
    }

    private async Task ReconcileAsync(string problem)
    {
        try
        {
            if (_connection.IsConnected && _obs.Status.BuiltInEngine)
            {
                var response = await _connection.SendAsync(new GetRecordStatus()).ConfigureAwait(false);
                if (response.TryGetProperty("outputActive", out var active) && active.ValueKind == JsonValueKind.True
                    && response.TryGetProperty("outputPath", out var path) && path.ValueKind == JsonValueKind.String
                    && path.GetString() == Status.FilePath)
                {
                    Update(s => s with { Phase = StreamRecordingPhase.Recording, Problem = problem });
                    Apply(response);
                    _ticker.Change(TickInterval, TickInterval);
                    return;
                }
            }
        }
        catch (Exception ex) when (ex is ObsException or ObsRequestException or TimeoutException or IOException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Could not check offline recording status");
        }

        _ticker.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        Update(s => s with { Phase = StreamRecordingPhase.Failed, Paused = false, Problem = problem });
    }

    private void Set(OfflineRecordingStatus status) => Update(_ => status);

    /// <summary>
    /// Every change goes through here: engine events arrive on the receive thread and request answers resume on the
    /// thread pool, so a change read, built and written in separate steps could undo another one.
    /// </summary>
    private void Update(Func<OfflineRecordingStatus, OfflineRecordingStatus> change)
    {
        var stallEnded = false;
        double length;
        lock (_statusGate)
        {
            var next = change(_status);
            if (_status == next) return;
            _status = next;
            length = _lastLength.TotalSeconds;
            stallEnded = next.Phase != StreamRecordingPhase.Recording && Interlocked.Exchange(ref _stalled, 0) == 1;
        }

        if (stallEnded) _logger.LogInformation("The recording's length stopped being watched because the recording ended ({Length:0.0} s)", length);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _connection.EventReceived -= OnEvent;
        _connection.Disconnected -= OnDisconnected;
        _connection.Connected -= OnConnected;
        _ticker.Dispose();
        _gate.Dispose();
    }
}
