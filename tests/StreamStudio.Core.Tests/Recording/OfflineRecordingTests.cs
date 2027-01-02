#pragma warning disable CS0067
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tests.Engine;
using StreamStudio.Core.Tests.Obs;

namespace StreamStudio.Core.Tests.Recording;

public sealed class OfflineRecordingTests
{
    [Fact]
    public async Task A_closed_activity_gate_prevents_an_in_app_recording_start()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-offline-" + Guid.NewGuid().ToString("N"));
        using var services = new ServiceCollection().BuildServiceProvider();
        var activity = new StudioActivity(services);
        var block = activity.BlockNewStarts();
        block.Commit();
        block.Dispose();
        var connection = new FakeConnection();
        using var recording = new OfflineRecording(
            connection,
            new FakeController(),
            new TestRelay(),
            AppPaths.ForRoot(root),
            NullLogger<OfflineRecording>.Instance,
            activityGate: activity);
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => recording.StartAsync());
            Assert.Empty(connection.Requests);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Records_to_a_local_file_and_waits_for_completion_before_claiming_it_is_saved()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-offline-" + Guid.NewGuid().ToString("N"));
        var connection = new FakeConnection();
        using var recording = new OfflineRecording(connection, new FakeController(), new TestRelay(), AppPaths.ForRoot(root), NullLogger<OfflineRecording>.Instance);
        try
        {
            await recording.StartAsync();
            Assert.Equal(StreamRecordingPhase.Starting, recording.Status.Phase);
            Assert.Equal("EngineStartRecording", connection.Requests.Single().Type);
            var file = recording.Status.FilePath!;
            Assert.StartsWith(AppPaths.ForRoot(root).StreamRecordingsDir, file);
            connection.Emit(file, true, true);
            Assert.Equal(StreamRecordingPhase.Recording, recording.Status.Phase);
            await recording.StopAsync();
            Assert.Equal(StreamRecordingPhase.Finishing, recording.Status.Phase);
            Assert.Equal("EngineStopRecording", connection.Requests.Last().Type);
            connection.Emit(file, false, true);
            Assert.Equal(StreamRecordingPhase.Idle, recording.Status.Phase);
            Assert.Equal(file, recording.Status.FilePath);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Recording_asks_the_engine_with_the_same_requests()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-offline-" + Guid.NewGuid().ToString("N"));
        var connection = new FakeConnection();
        var audio = new FakeAudio([Channel("Mic", ObsSourceKind.Microphone, main: true), Channel("Guest mic", ObsSourceKind.Microphone)]);
        using var recording = new OfflineRecording(connection, new FakeController(), new TestRelay(), AppPaths.ForRoot(root), NullLogger<OfflineRecording>.Instance, audio, new FakeTimeProvider());
        try
        {
            connection.Answer = (_, _) => new { };
            await recording.StartAsync();
            var file = recording.Status.FilePath!;
            connection.Emit(file, true, true);
            await recording.SetPausedAsync(true);
            await recording.MarkAsync();
            await recording.StopAsync();

            Assert.Equal(
                [
                    $$"""EngineStartRecording {"path":{{JsonSerializer.Serialize(file)}},"voiceSources":["Mic","Guest mic"]}""",
                    """EnginePauseRecording {"paused":true}""",
                    "GetRecordStatus {}",
                    "EngineStopRecording {}",
                ],
                connection.Requests.Select(r => $"{r.Type} {r.Data?.ToJsonString() ?? "{}"}"));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Refuses_when_live_and_ignores_events_for_other_recordings()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-offline-" + Guid.NewGuid().ToString("N"));
        var connection = new FakeConnection();
        var relay = new TestRelay { Status = RelayStatus.Initial with { Phase = RelayPhase.Live } };
        using var recording = new OfflineRecording(connection, new FakeController(), relay, AppPaths.ForRoot(root), NullLogger<OfflineRecording>.Instance);
        await recording.StartAsync();
        Assert.Equal(StreamRecordingPhase.Failed, recording.Status.Phase);
        Assert.DoesNotContain(connection.Requests, r => r.Type == "EngineStartRecording");
        relay.Status = RelayStatus.Initial;
        await recording.StartAsync();
        connection.Emit("different.mp4", true, true);
        Assert.Equal(StreamRecordingPhase.Starting, recording.Status.Phase);
        connection.Emit(recording.Status.FilePath!, false, false);
        Assert.Equal(StreamRecordingPhase.Failed, recording.Status.Phase);
        Assert.NotNull(recording.Status.Problem);
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    [Fact]
    public async Task Sends_her_microphones_as_the_voice_track_and_keeps_marks_and_pauses_beside_the_video()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-offline-" + Guid.NewGuid().ToString("N"));
        var connection = new FakeConnection();
        var audio = new FakeAudio([Channel("Mic", ObsSourceKind.Microphone, main: true), Channel("Guest mic", ObsSourceKind.Microphone), Channel("Desktop Audio", ObsSourceKind.DesktopAudio)]);
        using var recording = new OfflineRecording(connection, new FakeController(), new TestRelay(), AppPaths.ForRoot(root), NullLogger<OfflineRecording>.Instance, audio);
        try
        {
            connection.Answer = (type, _) => type switch
            {
                "EngineStartRecording" => new { voiceTrack = true },
                "GetRecordStatus" => new { outputPath = recording.Status.FilePath, outputDuration = 83_250, outputPaused = false },
                "EnginePauseRecording" => new { outputPath = recording.Status.FilePath, outputDuration = 90_000, outputPaused = true },
                _ => (object)new { },
            };
            await recording.StartAsync();
            var voices = connection.Requests.Single(r => r.Type == "EngineStartRecording").Data!["voiceSources"]!.AsArray().Select(v => v!.GetValue<string>());
            Assert.Equal(["Mic", "Guest mic"], voices);
            Assert.True(recording.Status.VoiceTrack);
            var file = recording.Status.FilePath!;
            Assert.Null(await recording.MarkAsync());

            connection.Emit(file, true, true);
            Assert.Equal(TimeSpan.FromSeconds(83.25), await recording.MarkAsync());
            await recording.SetPausedAsync(true);
            Assert.True(recording.Status.Paused);
            Assert.Equal(TimeSpan.FromSeconds(90), recording.Status.Elapsed);

            var details = RecordingDetails.Read(file);
            Assert.True(details.VoiceTrack);
            Assert.Equal([83.25], details.Marks);

            await recording.ToggleAsync();
            Assert.Equal("EngineStopRecording", connection.Requests.Last().Type);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task A_length_that_stops_growing_is_logged_once_and_again_when_it_grows()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-offline-" + Guid.NewGuid().ToString("N"));
        var connection = new FakeConnection();
        var time = new FakeTimeProvider();
        var log = new CaptureLogger<OfflineRecording>();
        using var recording = new OfflineRecording(connection, new FakeController(), new TestRelay(), AppPaths.ForRoot(root), log, null, time);
        try
        {
            var milliseconds = 4_000;
            connection.Answer = (type, _) => type == "GetRecordStatus"
                ? new { outputPath = recording.Status.FilePath, outputDuration = milliseconds, outputPaused = false }
                : new { };
            await recording.StartAsync();
            connection.Emit(recording.Status.FilePath!, true, true);

            for (var i = 0; i < 9; i++) time.Advance(TimeSpan.FromSeconds(1));
            Assert.DoesNotContain(log.Messages, m => m.StartsWith("Warning", StringComparison.Ordinal));

            for (var i = 0; i < 8; i++) time.Advance(TimeSpan.FromSeconds(1));
            Assert.Single(log.Messages, m => m.StartsWith("Warning", StringComparison.Ordinal));

            milliseconds = 25_000;
            time.Advance(TimeSpan.FromSeconds(1));
            Assert.Single(log.Messages, m => m.Contains("growing again", StringComparison.Ordinal));
            Assert.Single(log.Messages, m => m.StartsWith("Warning", StringComparison.Ordinal));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task A_logged_stall_that_ends_by_pausing_is_closed_in_the_log_and_a_new_recording_starts_clean()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-offline-" + Guid.NewGuid().ToString("N"));
        var connection = new FakeConnection();
        var time = new FakeTimeProvider();
        var log = new CaptureLogger<OfflineRecording>();
        using var recording = new OfflineRecording(connection, new FakeController(), new TestRelay(), AppPaths.ForRoot(root), log, null, time);
        try
        {
            var paused = false;
            connection.Answer = (type, _) => type == "GetRecordStatus"
                ? new { outputPath = recording.Status.FilePath, outputDuration = 4_000, outputPaused = paused }
                : new { };
            await recording.StartAsync();
            connection.Emit(recording.Status.FilePath!, true, true);
            for (var i = 0; i < 17; i++) time.Advance(TimeSpan.FromSeconds(1));
            Assert.Single(log.Messages, m => m.StartsWith("Warning", StringComparison.Ordinal));
            paused = true;
            time.Advance(TimeSpan.FromSeconds(1));
            Assert.Single(log.Messages, m => m.Contains("stopped being watched", StringComparison.Ordinal));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task A_logged_stall_that_ends_because_the_recording_stopped_is_closed_in_the_log_once()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-offline-" + Guid.NewGuid().ToString("N"));
        var connection = new FakeConnection();
        var time = new FakeTimeProvider();
        var log = new CaptureLogger<OfflineRecording>();
        using var recording = new OfflineRecording(connection, new FakeController(), new TestRelay(), AppPaths.ForRoot(root), log, null, time);
        try
        {
            connection.Answer = (type, _) => type == "GetRecordStatus"
                ? new { outputPath = recording.Status.FilePath, outputDuration = 4_000, outputPaused = false }
                : new { };
            await recording.StartAsync();
            var file = recording.Status.FilePath!;
            connection.Emit(file, true, true);
            for (var i = 0; i < 17; i++) time.Advance(TimeSpan.FromSeconds(1));
            Assert.Single(log.Messages, m => m.StartsWith("Warning", StringComparison.Ordinal));

            connection.Emit(file, false, false);
            time.Advance(TimeSpan.FromSeconds(1));

            Assert.Single(log.Messages, m => m.Contains("stopped being watched", StringComparison.Ordinal));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task An_answer_and_an_engine_event_arriving_together_never_undo_each_other()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-offline-" + Guid.NewGuid().ToString("N"));
        try
        {
            for (var round = 0; round < 1500; round++)
            {
                var connection = new FakeConnection();
                var answer = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
                connection.Late = (type, _) => type == "EngineStartRecording" ? answer.Task : null;
                using var recording = new OfflineRecording(connection, new FakeController(), new TestRelay(), AppPaths.ForRoot(root), NullLogger<OfflineRecording>.Instance);
                var start = recording.StartAsync();
                var file = recording.Status.FilePath!;
                using var go = new ManualResetEventSlim();
                var reply = Task.Factory.StartNew(() => { go.Wait(); answer.SetResult(JsonSerializer.SerializeToElement(new { voiceTrack = true })); }, TaskCreationOptions.LongRunning);
                var evt = Task.Factory.StartNew(() => { go.Wait(); connection.Emit(file, true, true); }, TaskCreationOptions.LongRunning);
                go.Set();
                await Task.WhenAll(reply, evt, start);
                var status = recording.Status;
                Assert.True(status.Phase == StreamRecordingPhase.Recording && status.VoiceTrack, $"Round {round}: {status}");
            }
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static ObsAudioChannel Channel(string name, ObsSourceKind kind, bool main = false) =>
        new(name, kind, 0, false, ObsAudioMath.MonitorNone, main, false, true, null, null);

    private sealed class FakeAudio(IReadOnlyList<ObsAudioChannel> channels) : IObsAudio
    {
        public ObsAudioState State { get; } = new(true, false, channels);
        public event EventHandler? StateChanged;
        public IReadOnlyDictionary<string, ObsAudioLevel> Levels => new Dictionary<string, ObsAudioLevel>();
        public event EventHandler? LevelsChanged;
        public IDisposable WatchLevels() => throw new NotSupportedException();
        public Task SetVolumeDbAsync(string inputName, double volumeDb, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SetMutedAsync(string inputName, bool muted, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SetMonitoringAsync(string inputName, bool hearInHeadphones, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SetMonitorTypeAsync(string inputName, string monitorType, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SetNoiseSuppressionAsync(string inputName, bool enabled, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SetNoiseGateAsync(string inputName, bool enabled, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool?> ToggleMicMuteAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeConnection : IObsConnection
    {
        public readonly List<(string Type, JsonObject? Data)> Requests = [];
        public Func<string, JsonObject?, object> Answer { get; set; } = (_, _) => new { outputActive = false };
        public Func<string, JsonObject?, Task<JsonElement>?>? Late { get; set; }
        public bool IsConnected => true;
        public ObsCapabilities Capabilities => ObsCapabilities.None;
        public event EventHandler<ObsEvent>? EventReceived;
        public event EventHandler? Connected;
        public event EventHandler? Disconnected;
        public Task<JsonElement> RequestAsync(string requestType, JsonObject? requestData = null, CancellationToken cancellationToken = default)
        {
            lock (Requests) Requests.Add((requestType, requestData));
            if (Late?.Invoke(requestType, requestData) is { } late) return late;
            return Task.FromResult(JsonSerializer.SerializeToElement(Answer(requestType, requestData)));
        }
        public Task<IReadOnlyList<ObsBatchResult>> RequestBatchAsync(IReadOnlyList<ObsBatchRequest> requests, bool haltOnFailure = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IDisposable LeaseEvents(int eventSubscriptions) => throw new NotSupportedException();
        public Task ConnectQuietlyAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Emit(string path, bool active, bool success) => EventReceived?.Invoke(this,
            new ObsEvent("RecordStateChanged", JsonSerializer.SerializeToElement(new { outputPath = path, outputActive = active, success })));
    }

    private sealed class FakeController : IObsController
    {
        public ObsStatus Status => ObsStatus.Disconnected with { State = ObsConnectionState.Connected, BuiltInEngine = true };
        public bool HasBackup => false;
        public event EventHandler? StatusChanged;
        public Task<ObsStatus> ConnectAsync(CancellationToken cancellationToken = default) => Task.FromResult(Status);
        public Task<ObsStatus> TestConnectionAsync(string host, int port, string? password, CancellationToken cancellationToken = default) => Task.FromResult(Status);
        public Task DisconnectAsync() => Task.CompletedTask;
        public Task StartStreamingAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopStreamingAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<ObsSetupResult> SetUpAsync(ObsSetupOptions options, IProgress<ObsSetupStep>? progress = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> RestoreBackupAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
