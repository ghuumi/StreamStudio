using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using StreamStudio.Core.Processes;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tools;

namespace StreamStudio.Core.Recording;

internal sealed class StreamRecording : IStreamRecording
{
    private readonly ISettingsService _settings;
    private readonly IToolLocator _tools;
    private readonly AppPaths _paths;
    private readonly ISecretMasker _masker;
    private readonly ILogger<StreamRecording> _logger;
    private readonly HelperProcesses? _helpers;
    private readonly IProcessLauncher _launcher;
    private readonly IToolRunner _runner;
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private readonly SemaphoreSlim _clip = new(1, 1);
    private readonly RecordingStorage _storage;
    private readonly ObservableState<StreamRecordingStatus> _status;
    private readonly IStreamRecordingTitle? _title;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<string, long> _completedMediaPositions = new(StringComparer.OrdinalIgnoreCase);
    private IChildProcess? _capture;
    private Task? _monitor;
    private volatile bool _stopping;
    private long _capturePositionMicroseconds;
    private string? _streamTitle;
    private DateTimeOffset _lastSpaceCheck;

    // What earlier clips found in the current recording, so the next clip only reads what was recorded since.
    private FragmentIndex? _clipIndex;

    public StreamRecording(
        ISettingsService settings, IToolLocator tools, AppPaths paths, ISecretMasker masker,
        ILogger<StreamRecording> logger, HelperProcesses? helpers = null, IProcessLauncher? launcher = null,
        IStreamRecordingTitle? title = null, TimeProvider? time = null)
    {
        _settings = settings;
        _tools = tools;
        _paths = paths;
        _masker = masker;
        _logger = logger;
        _helpers = helpers;
        _launcher = launcher ?? new ProcessLauncher();
        _runner = new ToolRunner(helpers, _launcher);
        _storage = new(logger);
        _status = new ObservableState<StreamRecordingStatus>(new StreamRecordingStatus(), this);
        _title = title;
        _time = time ?? TimeProvider.System;
    }

    public StreamRecordingStatus Status => _status.Current;
    public string Folder => _paths.StreamRecordingsDir;

    public event EventHandler? Changed
    {
        add => _status.Changed += value;
        remove => _status.Changed -= value;
    }

    internal async Task StartAsync(string readerUrl, CancellationToken ct)
    {
        await _lifecycle.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await StopCoreAsync().ConfigureAwait(false);
            _clipIndex = null;
            Update(s => s with
            {
                Phase = StreamRecordingPhase.Idle,
                FilePath = null,
                LastClipPath = null,
                Problem = null,
                StorageWarning = null,
                StorageProblem = null,
            });
            if (!_settings.Current.StreamRecording.AutoRecord)
            {
                return;
            }

            var cleanup = _storage.Cleanup(Folder, Status.FilePath, _settings.Current.StreamRecording, _time.GetUtcNow());
            Update(s => s with { StorageProblem = cleanup.Problem });
            RefreshStorageWarning();
            if (_tools.FfmpegPath is not { } ffmpeg)
                throw new InvalidOperationException("Streaming tools are not ready.");
            Directory.CreateDirectory(Folder);
            var startedAt = _time.GetLocalNow();
            _streamTitle = _title is null ? null : await _title.ReadAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            var file = RecordingNames.AvailableFile(Folder, RecordingNames.StreamFileName(startedAt, _streamTitle));
            _stopping = false;
            Interlocked.Exchange(ref _capturePositionMicroseconds, 0);
            Update(s => s with { Phase = StreamRecordingPhase.Starting, FilePath = file, Problem = null });
            _capture = _launcher.Start(ffmpeg, CaptureArguments(readerUrl, file), _paths.RuntimeDir);
            if (_capture.InnerProcess is { } process) _helpers?.Track(process, "Stream recording");
            _monitor = MonitorAsync(_capture);
        }
        catch (Exception ex) when (IsFileOrProcessProblem(ex))
        {
            _logger.LogWarning("Could not start recording: {Detail}", _masker.Mask(ex.Message));
            Update(s => s with { Phase = StreamRecordingPhase.Failed, Problem = "Your stream could not be recorded. Check that your Videos folder has room and that streaming tools are installed." });
        }
        finally { _lifecycle.Release(); }
    }

    internal async Task StopAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try { await StopCoreAsync().ConfigureAwait(false); }
        finally { _lifecycle.Release(); }
    }

    private async Task StopCoreAsync()
    {
        if (_capture is not { } capture) return;
        _stopping = true;
        if (!capture.HasExited)
        {
            Update(s => s with { Phase = StreamRecordingPhase.Finishing });
            try
            {
                await capture.StandardInput.WriteLineAsync("q").ConfigureAwait(false);
                await capture.StandardInput.FlushAsync().ConfigureAwait(false);
                await capture.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException)
            {
                _logger.LogWarning("Recording did not finish normally: {Detail}", _masker.Mask(ex.Message));
                if (!capture.HasExited) capture.Kill(entireProcessTree: true);
                Update(s => s with { Problem = "Recording ended before its last few moments could be saved. Earlier footage is still in your Videos folder." });
            }
        }

        if (_monitor is not null) await _monitor.ConfigureAwait(false);
        capture.Dispose();
        _capture = null;
        _monitor = null;
    }

    private async Task MonitorAsync(IChildProcess capture)
    {
        var errors = ReadErrorsAsync(capture.StandardError);
        var progress = Task.Run(async () =>
        {
            while (await capture.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                if (line.StartsWith("out_time_us=", StringComparison.Ordinal)
                    && long.TryParse(line.AsSpan(12), out var time) && time > 0)
                {
                    Interlocked.Exchange(ref _capturePositionMicroseconds, time);
                    if (!_stopping)
                    {
                        Update(s => s.Phase == StreamRecordingPhase.Recording ? s : s with { Phase = StreamRecordingPhase.Recording });
                        if (DateTimeOffset.UtcNow - _lastSpaceCheck >= TimeSpan.FromSeconds(30))
                            RefreshStorageWarning();
                    }
                }
            }
        });
        await capture.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        await Task.WhenAll(errors, progress).ConfigureAwait(false);
        if (Status.FilePath is { } completedPath)
            _completedMediaPositions[completedPath] = Interlocked.Read(ref _capturePositionMicroseconds);
        if (_stopping && capture.ExitCode == 0 && Status.FilePath is { } completed)
        {
            var markerProblem = _storage.MarkCompleted(Folder, completed);
            if (markerProblem is not null)
                Update(s => s with { StorageProblem = markerProblem });
        }
        if (!_stopping && capture.ExitCode != 0)
        {
            _logger.LogWarning("Stream recording stopped with code {Code}", capture.ExitCode);
            Update(s => s with { Phase = StreamRecordingPhase.Failed, Problem = "Recording stopped unexpectedly. Your stream is still running. Check free space in your Videos folder; the footage already saved is kept." });
        }
        else Update(s => s with { Phase = StreamRecordingPhase.Idle });
    }

    public async Task<StreamClipResult> ClipAsync(CancellationToken cancellationToken = default)
    {
        if (!await _clip.WaitAsync(0, cancellationToken).ConfigureAwait(false))
            return new(null, "A clip is already being saved. Wait for it to finish before making another.");
        string? temporary = null;
        string? output = null;
        try
        {
            RecordingSession session;
            await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var status = Status;
                if (status.Phase != StreamRecordingPhase.Recording || status.FilePath is null)
                    return new(null, "Start a stream with recording turned on before making a clip.");
                var clipSettings = _settings.Current.StreamRecording;
                var secondsBefore = clipSettings.ClipSecondsBefore;
                var secondsAfter = clipSettings.ClipSecondsAfter;
                if (!StreamRecordingSettings.IsValidClipWindow(secondsBefore, secondsAfter))
                {
                    secondsBefore = StreamRecordingSettings.DefaultClipSecondsBefore;
                    secondsAfter = StreamRecordingSettings.DefaultClipSecondsAfter;
                }
                session = new(
                    status.FilePath,
                    _streamTitle,
                    TimeSpan.FromSeconds(secondsBefore),
                    TimeSpan.FromSeconds(secondsAfter),
                    MediaPosition(Interlocked.Read(ref _capturePositionMicroseconds)),
                    _clipIndex ??= new FragmentIndex());
            }
            finally { _lifecycle.Release(); }

            if (_tools.FfmpegPath is not { } ffmpeg || _tools.FfprobePath is not { } ffprobe)
                throw new InvalidOperationException("Streaming tools are not ready.");
            Update(s => s with { MakingClip = true, Problem = null });
            await WaitForPostRollAsync(session.FilePath, session.PostRoll, cancellationToken).ConfigureAwait(false);
            long byteLimit;
            TimeSpan availableEnd;
            await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var endMicroseconds = _completedMediaPositions.TryGetValue(session.FilePath, out var completed)
                    ? completed
                    : string.Equals(Status.FilePath, session.FilePath, StringComparison.OrdinalIgnoreCase)
                        ? Interlocked.Read(ref _capturePositionMicroseconds)
                        : 0;
                availableEnd = MediaPosition(endMicroseconds);
                byteLimit = new FileInfo(session.FilePath).Length;
            }
            finally { _lifecycle.Release(); }
            var availablePostRoll = TimeSpan.FromTicks(Math.Clamp(
                availableEnd.Ticks - session.Trigger.Ticks,
                0,
                session.PostRoll.Ticks));
            var snapshotLength = session.PreRoll + availablePostRoll;
            temporary = Path.Combine(_paths.RuntimeDir, "clip-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporary);
            var snapshot = Path.Combine(temporary, "tail.mp4");
            await Task.Run(() => FragmentedMp4.SnapshotTailAsync(
                session.FilePath, snapshot, snapshotLength, cancellationToken, byteLimit, session.Index), cancellationToken).ConfigureAwait(false);
            var normalized = Path.Combine(temporary, "timed.mp4");
            await RunAsync(ffmpeg, ["-hide_banner", "-loglevel", "error", "-i", snapshot, "-map", "0:v:0", "-map", "0:a?",
                "-c", "copy", "-avoid_negative_ts", "make_zero", normalized], cancellationToken).ConfigureAwait(false);
            var json = await RunAsync(ffprobe, ["-v", "error", "-select_streams", "v:0", "-show_entries", "stream=start_time,duration", "-of", "json", normalized], cancellationToken).ConfigureAwait(false);
            using var document = JsonDocument.Parse(json);
            var streams = document.RootElement.GetProperty("streams");
            if (streams.GetArrayLength() == 0) throw new InvalidDataException("The clip has no video track.");
            var video = streams[0];
            if (!double.TryParse(video.GetProperty("duration").GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var duration)
                || !double.TryParse(video.GetProperty("start_time").GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var videoStart)
                || !double.IsFinite(duration) || duration <= 0 || !double.IsFinite(videoStart) || videoStart < 0)
                throw new InvalidDataException("The clip has no valid video timing.");
            // Audio can start before the first displayed video frame (B-frame decoder delay). Trim the video timeline.
            var start = videoStart + Math.Max(0, duration - snapshotLength.TotalSeconds);
            var clips = _paths.StreamClipsDir;
            Directory.CreateDirectory(clips);
            var finished = RecordingNames.AvailableFile(clips, RecordingNames.ClipFileName(_time.GetLocalNow(), session.Title));
            output = finished + ".partial";
            // Limit each FFmpeg pool while the game and live encoder keep running. Precise trimming needs a new encode.
            await RunAsync(ffmpeg, ["-hide_banner", "-loglevel", "error", "-threads", "2", "-filter_threads", "2",
                "-ss", start.ToString("0.######", CultureInfo.InvariantCulture), "-i", normalized,
                "-t", Math.Min(duration, snapshotLength.TotalSeconds).ToString(CultureInfo.InvariantCulture), "-map", "0:v:0", "-map", "0:a?",
                "-c:v", "libx264", "-threads", "2", "-preset", "veryfast", "-crf", "20", "-pix_fmt", "yuv420p",
                "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart", "-f", "mp4", output], cancellationToken).ConfigureAwait(false);
            File.Move(output, finished);
            Update(s => s with { LastClipPath = finished });
            return new(finished, null);
        }
        catch (OperationCanceledException)
        {
            if (output is not null) DeleteTemporaryFile(output);
            Update(s => s with { Problem = "Clip saving was cancelled. Your full recording is kept." });
            throw;
        }
        catch (Exception ex) when (IsFileOrProcessProblem(ex) || ex is JsonException or FormatException or KeyNotFoundException)
        {
            if (output is not null) DeleteTemporaryFile(output);
            _logger.LogWarning("Could not save a stream clip: {Detail}", _masker.Mask(ex.Message));
            const string problem = "The clip could not be saved. Wait a few seconds and try again, and check free space in your Videos folder. Your full recording is kept.";
            Update(s => s with { Problem = problem });
            return new(null, problem);
        }
        finally
        {
            if (temporary is not null)
            {
                DeleteTemporaryFile(Path.Combine(temporary, "tail.mp4"));
                DeleteTemporaryFile(Path.Combine(temporary, "timed.mp4"));
                if (!SafeFile.TryDeleteFolder(temporary, recursive: false, out var problem))
                    _logger.LogWarning("Could not remove clip working folder: {Detail}", _masker.Mask(problem.Message));
            }
            Update(s => s with { MakingClip = false });
            _clip.Release();
        }
    }

    private readonly record struct RecordingSession(
        string FilePath,
        string? Title,
        TimeSpan PreRoll,
        TimeSpan PostRoll,
        TimeSpan Trigger,
        FragmentIndex Index);

    private async Task WaitForPostRollAsync(string filePath, TimeSpan postRoll, CancellationToken ct)
    {
        if (postRoll <= TimeSpan.Zero) return;

        var recordingEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged(object? sender, EventArgs args)
        {
            if (Status.Phase != StreamRecordingPhase.Recording
                || !string.Equals(Status.FilePath, filePath, StringComparison.OrdinalIgnoreCase))
                recordingEnded.TrySetResult();
        }

        Changed += OnChanged;
        try
        {
            if (Status.Phase != StreamRecordingPhase.Recording
                || !string.Equals(Status.FilePath, filePath, StringComparison.OrdinalIgnoreCase))
                return;

            var waited = Task.Delay(postRoll, _time, ct);
            var finished = await Task.WhenAny(waited, recordingEnded.Task).ConfigureAwait(false);
            if (ReferenceEquals(finished, waited)) await waited.ConfigureAwait(false);
        }
        finally { Changed -= OnChanged; }
    }

    private async Task<string> RunAsync(string program, IEnumerable<string> arguments, CancellationToken ct)
    {
        var run = new ToolRun(program, arguments) { Folder = _paths.RuntimeDir, TrackAs = "Clip saving", OnCancel = ToolCancel.WaitForOutput };
        var result = await _runner.RunAsync(run, ct).ConfigureAwait(false);
        if (result.ExitCode != 0)
            throw new InvalidDataException($"Clip tool exited with {result.ExitCode}: {_masker.Mask(result.Errors)}");
        return result.Output;
    }

    public IReadOnlyList<StreamRecordingFile> Files()
    {
        var folders = new[] { Folder, _paths.StreamClipsDir };
        return folders.Where(Directory.Exists).SelectMany(p => Directory.EnumerateFiles(p, "*.mp4"))
            .Select(p => new FileInfo(p))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => new StreamRecordingFile(f.FullName, f.Name, f.LastWriteTime, f.Length,
                string.Equals(f.DirectoryName, folders[1], StringComparison.OrdinalIgnoreCase))).ToArray();
    }

    internal static IReadOnlyList<string> CaptureArguments(string source, string output) =>
        ["-hide_banner", "-loglevel", "warning", "-progress", "pipe:1", "-i", source, "-map", "0:v:0", "-map", "0:a?",
         "-c", "copy", "-movflags", "+frag_keyframe+empty_moov+default_base_moof", "-frag_duration", "250000", "-flush_packets", "1", "-f", "mp4", output];

    private async Task ReadErrorsAsync(StreamReader reader)
    {
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
            _logger.LogWarning("Recording: {Detail}", _masker.Mask(line));
    }

    private void DeleteTemporaryFile(string path)
    {
        if (!SafeFile.TryDelete(path, out var problem))
            _logger.LogWarning("Could not remove unfinished clip file: {Detail}", _masker.Mask(problem.Message));
    }

    private void RefreshStorageWarning()
    {
        _lastSpaceCheck = _time.GetUtcNow();
        var warning = _storage.CheckFreeSpace(Folder);
        Update(s => s.StorageWarning == warning ? s : s with { StorageWarning = warning });
    }

    private void Update(Func<StreamRecordingStatus, StreamRecordingStatus> change) => _status.Update(change);

    private static bool IsFileOrProcessProblem(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception;

    private static TimeSpan MediaPosition(long microseconds) =>
        TimeSpan.FromTicks(Math.Min(microseconds, TimeSpan.MaxValue.Ticks / 10) * 10);
}
