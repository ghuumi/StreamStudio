using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tools;

namespace StreamStudio.IntegrationTests.Recording;

public sealed class StreamRecordingIntegrationTests
{
    [Theory(Timeout = 180000)]
    [InlineData(17.3)]
    [InlineData(373.7)]
    public async Task Clips_the_actual_preceding_five_minutes_with_sound_and_preserves_the_original(double seconds)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("STREAMSTUDIO_INTEGRATION") == "1", "Enable real media tests with STREAMSTUDIO_INTEGRATION=1.");
        var ffmpeg = Required("STREAMSTUDIO_TEST_FFMPEG");
        var ffprobe = Required("STREAMSTUDIO_TEST_FFPROBE");
        var root = Path.Combine(AppContext.BaseDirectory, "test-runs", "recording-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var paths = AppPaths.ForRoot(root);
        var fixture = Path.Combine(root, "source.mp4");
        var ct = TestContext.Current.CancellationToken;
        StreamRecording? recording = null;
        try
        {
            await RunAsync(ffmpeg, ["-hide_banner", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc2=size=160x90:rate=10",
                "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000", "-t", seconds.ToString(CultureInfo.InvariantCulture),
                "-c:v", "libx264", "-preset", "ultrafast", "-g", "20", "-bf", "2", "-c:a", "aac",
                "-movflags", "+frag_keyframe+empty_moov+default_base_moof", "-frag_duration", "250000", fixture], root, ct);
            var bytes = await File.ReadAllBytesAsync(fixture, ct);
            var settings = new SettingsService(paths, NullLogger<SettingsService>.Instance);
            settings.Update(s =>
            {
                s.StreamRecording.ClipSecondsBefore = 300;
                s.StreamRecording.ClipSecondsAfter = 0;
            });
            var launcher = new SnapshotCaptureLauncher(fixture);
            recording = new StreamRecording(settings, new Tools(ffmpeg, ffprobe), paths, new SecretMasker(),
                NullLogger<StreamRecording>.Instance, launcher: launcher);
            await recording.StartAsync(fixture, ct);
            await WaitRecordingAsync(recording, ct);

            // Leave a half-written box at the end, as can happen at the exact instant of a live voice command.
            await using (var append = new FileStream(recording.Status.FilePath!, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                await append.WriteAsync(new byte[] { 0, 0, 0, 64, 109, 100, 97, 116, 1, 2 }, ct);
            var originalLength = new FileInfo(recording.Status.FilePath!).Length;
            var makingClip = recording.ClipAsync(ct);
            var concurrent = await recording.ClipAsync(ct);
            Assert.False(concurrent.Success);
            Assert.Contains("already", concurrent.Problem);
            var clip = await makingClip;
            Assert.True(clip.Success, clip.Problem);
            var encodeArguments = Assert.Single(launcher.Commands, args => args.Contains("-ss"));
            var inputIndex = Array.IndexOf(encodeArguments, "-i");
            var threadIndexes = encodeArguments.Select((arg, index) => (arg, index))
                .Where(item => item.arg == "-threads").Select(item => item.index).ToArray();
            Assert.Equal(2, threadIndexes.Length);
            Assert.True(threadIndexes[0] < inputIndex, "Decoder thread limit must precede the input.");
            Assert.Equal("2", encodeArguments[threadIndexes[0] + 1]);
            var filterThreadIndex = Array.IndexOf(encodeArguments, "-filter_threads");
            Assert.True(filterThreadIndex >= 0, "Filter thread limit is missing.");
            Assert.Equal("2", encodeArguments[filterThreadIndex + 1]);
            Assert.True(threadIndexes[1] > inputIndex, "Encoder thread limit must follow the input.");
            Assert.Equal("2", encodeArguments[threadIndexes[1] + 1]);
            Assert.False(recording.Status.MakingClip);
            Assert.Equal(StreamRecordingPhase.Recording, recording.Status.Phase);
            Assert.Equal(originalLength, new FileInfo(recording.Status.FilePath!).Length);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(fixture, ct));

            using var probe = JsonDocument.Parse(await RunAsync(ffprobe, ["-v", "error", "-show_entries",
                "format=duration:stream=codec_name,width,height,duration", "-of", "json", clip.FilePath!], root, ct));
            var duration = double.Parse(probe.RootElement.GetProperty("format").GetProperty("duration").GetString()!, CultureInfo.InvariantCulture);
            Assert.InRange(duration, Math.Min(seconds, 300) - .15, Math.Min(seconds, 300) + .15);
            var streams = probe.RootElement.GetProperty("streams").EnumerateArray().ToArray();
            Assert.Contains(streams, s => s.GetProperty("codec_name").GetString() == "h264" && s.GetProperty("width").GetInt32() == 160 && s.GetProperty("height").GetInt32() == 90);
            Assert.Contains(streams, s => s.GetProperty("codec_name").GetString() == "aac");
            Assert.Equal(2, recording.Files().Count);
            Assert.Single(recording.Files(), f => f.IsClip);
            Assert.Empty(Directory.EnumerateDirectories(paths.RuntimeDir, "clip-*"));

            var tail = Path.Combine(root, "tail.mp4");
            await FragmentedMp4.SnapshotTailAsync(fixture, tail, TimeSpan.FromMinutes(5), ct);
            if (seconds > 300) Assert.True(new FileInfo(tail).Length < bytes.Length * .9, "Clipping copied the whole stream instead of its recent tail.");
            using var cancel = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var cancelled = recording.ClipAsync(cancel.Token);
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await cancelled);
            Assert.False(recording.Status.MakingClip);
            Assert.Equal(2, recording.Files().Count);
            Assert.Empty(Directory.EnumerateDirectories(paths.RuntimeDir, "clip-*"));
            Assert.Empty(Directory.EnumerateFiles(Path.Combine(recording.Folder, "Clips"), "*.partial"));
            await recording.StopAsync();
            Assert.Equal(StreamRecordingPhase.Idle, recording.Status.Phase);
        }
        finally
        {
            if (recording is not null) await recording.StopAsync();
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact(Timeout = 30000)]
    public async Task Real_capture_copies_a_stream_without_changing_its_picture_and_finishes_a_local_file()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("STREAMSTUDIO_INTEGRATION") == "1", "Enable real media tests with STREAMSTUDIO_INTEGRATION=1.");
        var ffmpeg = Required("STREAMSTUDIO_TEST_FFMPEG");
        var ffprobe = Required("STREAMSTUDIO_TEST_FFPROBE");
        var root = Path.Combine(AppContext.BaseDirectory, "test-runs", "capture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var paths = AppPaths.ForRoot(root);
        var ct = TestContext.Current.CancellationToken;
        var source = Path.Combine(root, "source.mp4");
        StreamRecording? recording = null;
        try
        {
            await RunAsync(ffmpeg, ["-hide_banner", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc2=size=160x90:rate=10",
                "-t", "3", "-c:v", "libx264", "-preset", "ultrafast", source], root, ct);
            var settings = new SettingsService(paths, NullLogger<SettingsService>.Instance);
            recording = new StreamRecording(settings, new Tools(ffmpeg, ffprobe), paths, new SecretMasker(), NullLogger<StreamRecording>.Instance);
            var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            recording.Changed += (_, _) => { if (recording.Status.Phase == StreamRecordingPhase.Idle && recording.Status.FilePath is not null) finished.TrySetResult(); };
            await recording.StartAsync(source, ct);
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
            Assert.Null(recording.Status.Problem);
            using var probe = JsonDocument.Parse(await RunAsync(ffprobe, ["-v", "error", "-show_entries", "format=duration:stream=codec_name,width,height", "-of", "json", recording.Status.FilePath!], root, ct));
            Assert.Equal("h264", probe.RootElement.GetProperty("streams")[0].GetProperty("codec_name").GetString());
            Assert.Equal(160, probe.RootElement.GetProperty("streams")[0].GetProperty("width").GetInt32());
            Assert.InRange(double.Parse(probe.RootElement.GetProperty("format").GetProperty("duration").GetString()!, CultureInfo.InvariantCulture), 2.99, 3.01);
        }
        finally
        {
            if (recording is not null) await recording.StopAsync();
            Directory.Delete(root, true);
        }
    }

    private static async Task WaitRecordingAsync(IStreamRecording recording, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        while (recording.Status.Phase != StreamRecordingPhase.Recording) await Task.Delay(20, timeout.Token);
    }

    [Fact(Timeout = 60000)]
    public async Task Finds_the_pauses_in_her_voice_track_and_ignores_the_game_sound()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("STREAMSTUDIO_INTEGRATION") == "1", "Enable real media tests with STREAMSTUDIO_INTEGRATION=1.");
        var ffmpeg = Required("STREAMSTUDIO_TEST_FFMPEG");
        var ffprobe = Required("STREAMSTUDIO_TEST_FFPROBE");
        var root = Path.Combine(AppContext.BaseDirectory, "test-runs", "commentary-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var ct = TestContext.Current.CancellationToken;
        try
        {
            // Game sound never stops; she talks for 3 s, then is quiet for 3 s, three times.
            var video = Path.Combine(root, "Video-test.mp4");
            await RunAsync(ffmpeg, ["-hide_banner", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc2=size=160x90:rate=10",
                "-f", "lavfi", "-i", "sine=frequency=220:sample_rate=48000",
                "-f", "lavfi", "-i", "aevalsrc=if(lt(mod(t\\,6)\\,3)\\,0.5*sin(2*PI*440*t)\\,0):s=48000",
                "-t", "18", "-map", "0:v", "-map", "1:a", "-map", "2:a", "-c:v", "libx264", "-preset", "ultrafast", "-c:a", "aac", video], root, ct);
            new RecordingDetails(true, [7.5]).Write(video);
            var planner = new CommentaryEditPlanner(new Tools(ffmpeg, ffprobe), AppPaths.ForRoot(root), NullLogger<CommentaryEditPlanner>.Instance);

            var plan = await planner.PlanAsync(video, new CommentaryEditOptions(CutPauses: true, MinPauseSeconds: 1, SplitAtMarks: true), ct);

            Assert.Null(plan.Problem);
            Assert.Null(plan.Note);
            var segments = Assert.IsAssignableFrom<IReadOnlyList<EditSegment>>(plan.Segments);
            Assert.Equal(4, segments.Count);
            Assert.InRange(segments[0].Start, 0, 0.05);
            Assert.InRange(segments[0].End, 3.1, 3.4);
            Assert.InRange(segments[1].Start, 5.7, 6.0);
            Assert.Equal(7.5, segments[1].End, 3);
            Assert.Equal(7.5, segments[2].Start, 3);
            Assert.InRange(segments[3].Start, 11.7, 12.0);
            Assert.InRange(plan.RemovedSeconds, 7, 8.5);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static string Required(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        Assert.SkipUnless(value is not null && File.Exists(value), $"Set {variable} to a media tool.");
        return value!;
    }

    private static async Task<string> RunAsync(string program, IEnumerable<string> arguments, string directory, CancellationToken ct)
    {
        using var process = new ProcessLauncher().Start(program, arguments, directory);
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(ct); }
        finally { if (!process.HasExited) process.Kill(true); }
        Assert.True(process.ExitCode == 0, await errors);
        return await output;
    }

    private sealed class Tools(string ffmpeg, string ffprobe) : IToolLocator
    {
        public string? MediaMtxPath => null;
        public string? FfmpegPath => ffmpeg;
        public string? FfprobePath => ffprobe;
        public bool IsReady => true;
        public event EventHandler? Changed { add { } remove { } }
    }

    // Hold a known real recording open as if its publisher were still live; clip tools remain real FFmpeg processes.
    private sealed class SnapshotCaptureLauncher(string fixture) : IProcessLauncher
    {
        public List<string[]> Commands { get; } = [];

        public IChildProcess Start(string fileName, IEnumerable<string> arguments, string workingDirectory)
        {
            var args = arguments.ToArray();
            Commands.Add(args);
            if (!args.Contains("-progress")) return new ProcessLauncher().Start(fileName, args, workingDirectory);
            File.Copy(fixture, args[^1]);
            return new HeldCapture();
        }
    }
    private sealed class HeldCapture : IChildProcess
    {
        private readonly TaskCompletionSource _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Id => 0;
        public int ExitCode => 0;
        public bool HasExited => _exit.Task.IsCompleted;
        public StreamReader StandardOutput { get; } = new(new MemoryStream(Encoding.UTF8.GetBytes("out_time_us=1000000\n")));
        public StreamReader StandardError { get; } = new(new MemoryStream());
        public StreamWriter StandardInput { get; }
        public Process? InnerProcess => null;
        public HeldCapture() => StandardInput = new QuitWriter(_exit);
        public Task WaitForExitAsync(CancellationToken cancellationToken) => _exit.Task.WaitAsync(cancellationToken);
        public void Kill(bool entireProcessTree) => _exit.TrySetResult();
        public void Dispose() { StandardOutput.Dispose(); StandardError.Dispose(); StandardInput.Dispose(); }
    }
    private sealed class QuitWriter(TaskCompletionSource exit) : StreamWriter(new MemoryStream())
    {
        public override Task WriteLineAsync(string? value) { exit.TrySetResult(); return Task.CompletedTask; }
    }
}
