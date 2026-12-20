using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tools;

namespace StreamStudio.Core.Tests.Recording;

public sealed class StreamRecordingTests
{
    [Theory]
    [InlineData("CLIP THAT", .9f, true)]
    [InlineData(" clip that ", .7f, true)]
    [InlineData("clip that", .69f, false)]
    [InlineData("please clip that", .9f, false)]
    [InlineData(null, .9f, false)]
    [InlineData("clip that", float.NaN, false)]
    public void Only_the_requested_phrase_with_confident_recognition_triggers_a_clip(string? text, float confidence, bool expected)
        => Assert.Equal(expected, ClipPhrase.Matches(text, confidence));

    [Fact]
    public void The_voice_phrase_can_be_changed_and_compares_whole_normalized_words()
    {
        Assert.True(ClipPhrase.Matches("  SAVE   THIS MOMENT ", "save this moment", .9f));
        Assert.True(ClipPhrase.Matches("save this moment", " save   this moment ", .7f));
        Assert.False(ClipPhrase.Matches("clip that", "save this moment", .9f));
        Assert.False(ClipPhrase.Matches("please save this moment", "save this moment", .9f));
        Assert.False(ClipPhrase.Matches("save this moment", "", .9f));
    }

    [Fact]
    public async Task Turning_recording_off_never_starts_a_capture_and_clipping_explains_why_it_cannot_run()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-stream-record-off-" + Guid.NewGuid().ToString("N"));
        var paths = AppPaths.ForRoot(root);
        var settings = new SettingsService(paths, NullLogger<SettingsService>.Instance);
        settings.Update(s => s.StreamRecording.AutoRecord = false);
        var recorder = new StreamRecording(settings, new MissingTools(), paths, new SecretMasker(), NullLogger<StreamRecording>.Instance, launcher: new NoProcesses());
        try
        {
            await recorder.StartAsync("rtmp://127.0.0.1/live?pass=not-real", CancellationToken.None);
            Assert.Equal(StreamRecordingPhase.Idle, recorder.Status.Phase);
            Assert.False(Directory.Exists(recorder.Folder));
            var clip = await recorder.ClipAsync();
            Assert.False(clip.Success);
            Assert.Contains("recording turned on", clip.Problem);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Missing_capture_tools_surface_a_recording_failure_instead_of_claiming_to_record()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-stream-record-fail-" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = AppPaths.ForRoot(root);
            var settings = new SettingsService(paths, NullLogger<SettingsService>.Instance);
            var recorder = new StreamRecording(settings, new MissingTools(), paths, new SecretMasker(), NullLogger<StreamRecording>.Instance, launcher: new NoProcesses());
            await recorder.StartAsync("rtmp://127.0.0.1/live?pass=not-real", CancellationToken.None);
            Assert.Equal(StreamRecordingPhase.Failed, recorder.Status.Phase);
            Assert.NotNull(recorder.Status.Problem);
            Assert.Null(recorder.Status.FilePath);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task The_status_is_announced_once_per_real_change_and_a_listener_that_throws_reaches_the_caller()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-stream-record-raise-" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = AppPaths.ForRoot(root);
            var settings = new SettingsService(paths, NullLogger<SettingsService>.Instance);
            var recorder = new StreamRecording(settings, new MissingTools(), paths, new SecretMasker(), NullLogger<StreamRecording>.Instance, launcher: new NoProcesses());
            var seen = new List<StreamRecordingStatus>();
            recorder.Changed += (sender, _) =>
            {
                Assert.Same(recorder, sender);
                seen.Add(recorder.Status);
            };

            await recorder.StartAsync("rtmp://127.0.0.1/live?pass=not-real", CancellationToken.None);

            Assert.Equal(StreamRecordingPhase.Failed, seen[^1].Phase);
            Assert.All(seen.Zip(seen.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));

            var failing = new StreamRecording(settings, new MissingTools(), paths, new SecretMasker(), NullLogger<StreamRecording>.Instance, launcher: new NoProcesses());
            failing.Changed += (_, _) => throw new InvalidOperationException("The page broke.");
            var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => failing.StartAsync("rtmp://127.0.0.1/live?pass=not-real", CancellationToken.None));
            Assert.Equal("The page broke.", thrown.Message);
            Assert.Equal(StreamRecordingPhase.Failed, failing.Status.Phase);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task A_stream_recording_uses_the_Twitch_title_instead_of_a_random_id()
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-stream-record-title-" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = AppPaths.ForRoot(root);
            var settings = new SettingsService(paths, NullLogger<SettingsService>.Instance);
            var title = new FixedTitle("Raid night: cozy / run 🎮");
            var launcher = new CompletedCaptureLauncher();
            var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 5, 15, 36, 51, TimeSpan.Zero));
            var recorder = new StreamRecording(settings, new ReadyTools(), paths, new SecretMasker(),
                NullLogger<StreamRecording>.Instance, launcher: launcher, title: title, time: time);

            await recorder.StartAsync("rtmp://127.0.0.1/live?pass=not-real", CancellationToken.None);
            var expected = Path.Combine(paths.StreamRecordingsDir,
                "Stream-2026-12-05-153651-Raid night cozy run 🎮.mp4");
            Assert.Equal(expected, recorder.Status.FilePath);
            Assert.Equal(expected, launcher.Output);
            Assert.Equal(1, title.Calls);
            await recorder.StopAsync();
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task A_clip_keeps_its_recordings_title_when_the_stream_restarts_while_tools_are_running()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "test-runs", "stream-clip-title-" + Guid.NewGuid().ToString("N"));
        var title = new MutableTitle("First stream");
        var launcher = new ClipTitleLauncher(Recording(40).Bytes);
        StreamRecording? recorder = null;
        Task<StreamClipResult>? clipping = null;
        try
        {
            var paths = AppPaths.ForRoot(root);
            var settings = new SettingsService(paths, NullLogger<SettingsService>.Instance);
            settings.Update(s => s.StreamRecording.ClipSecondsAfter = 0);
            var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 5, 15, 36, 51, TimeSpan.Zero));
            recorder = new StreamRecording(settings, new ReadyTools(), paths, new SecretMasker(),
                NullLogger<StreamRecording>.Instance, launcher: launcher, title: title, time: time);

            await recorder.StartAsync("rtmp://127.0.0.1/first", CancellationToken.None);
            await WaitForPhaseAsync(recorder, StreamRecordingPhase.Recording);
            clipping = recorder.ClipAsync();
            await launcher.NormalizationStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

            title.Value = "Second stream";
            await recorder.StartAsync("rtmp://127.0.0.1/second", CancellationToken.None);
            launcher.ReleaseNormalization();

            var clip = await clipping;

            Assert.True(clip.Success, clip.Problem);
            Assert.Equal("Clip-2026-12-05-153651-First stream.mp4", Path.GetFileName(clip.FilePath));
        }
        finally
        {
            launcher.ReleaseNormalization();
            if (recorder is not null) await recorder.StopAsync();
            if (clipping is { IsCompleted: false })
            {
                try { await clipping; }
                catch { }
            }
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task A_clip_waits_for_the_time_after_the_trigger_before_it_cuts_the_requested_window()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "test-runs", "stream-clip-window-" + Guid.NewGuid().ToString("N"));
        var launcher = new ClipTitleLauncher(Recording(40).Bytes, "120");
        StreamRecording? recorder = null;
        Task<StreamClipResult>? clipping = null;
        try
        {
            var paths = AppPaths.ForRoot(root);
            var settings = new SettingsService(paths, NullLogger<SettingsService>.Instance);
            settings.Update(s =>
            {
                s.StreamRecording.ClipSecondsBefore = 5;
                s.StreamRecording.ClipSecondsAfter = 60;
            });
            var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 5, 15, 36, 51, TimeSpan.Zero));
            recorder = new StreamRecording(settings, new ReadyTools(), paths, new SecretMasker(),
                NullLogger<StreamRecording>.Instance, launcher: launcher, time: time);

            await recorder.StartAsync("rtmp://127.0.0.1/live", CancellationToken.None);
            await WaitForPhaseAsync(recorder, StreamRecordingPhase.Recording);
            clipping = recorder.ClipAsync();
            await WaitForAsync(() => recorder.Status.MakingClip);
            await Task.Yield();
            await launcher.PublishProgressAsync(TimeSpan.FromSeconds(61));

            Assert.False(launcher.NormalizationStarted.Task.IsCompleted);
            time.Advance(TimeSpan.FromSeconds(59));
            await Task.Yield();
            Assert.False(launcher.NormalizationStarted.Task.IsCompleted);

            time.Advance(TimeSpan.FromSeconds(1));
            await launcher.NormalizationStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            launcher.ReleaseNormalization();
            var clip = await clipping;

            Assert.True(clip.Success, clip.Problem);
            Assert.NotNull(launcher.EncodeArguments);
            var encode = launcher.EncodeArguments!;
            Assert.Equal("65", encode[Array.IndexOf(encode, "-t") + 1]);
        }
        finally
        {
            launcher.ReleaseNormalization();
            if (recorder is not null) await recorder.StopAsync();
            if (clipping is { IsCompleted: false })
            {
                try { await clipping; }
                catch { }
            }
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData(60, 90)]
    [InlineData(0, 30)]
    public async Task Stopping_before_the_after_time_keeps_only_the_configured_window(int before, int expectedLength)
    {
        var root = Path.Combine(AppContext.BaseDirectory, "test-runs", "stream-clip-stop-" + Guid.NewGuid().ToString("N"));
        var launcher = new ClipTitleLauncher(
            Recording(40).Bytes,
            "120",
            TimeSpan.FromSeconds(600),
            TimeSpan.FromSeconds(630));
        StreamRecording? recorder = null;
        Task<StreamClipResult>? clipping = null;
        try
        {
            var paths = AppPaths.ForRoot(root);
            var settings = new SettingsService(paths, NullLogger<SettingsService>.Instance);
            settings.Update(s =>
            {
                s.StreamRecording.ClipSecondsBefore = before;
                s.StreamRecording.ClipSecondsAfter = 60;
            });
            var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 5, 15, 36, 51, TimeSpan.Zero));
            recorder = new StreamRecording(settings, new ReadyTools(), paths, new SecretMasker(),
                NullLogger<StreamRecording>.Instance, launcher: launcher, time: time);

            await recorder.StartAsync("rtmp://127.0.0.1/live", CancellationToken.None);
            await WaitForPhaseAsync(recorder, StreamRecordingPhase.Recording);
            clipping = recorder.ClipAsync();
            await WaitForAsync(() => recorder.Status.MakingClip);

            await recorder.StopAsync();
            await launcher.NormalizationStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            launcher.ReleaseNormalization();
            var clip = await clipping;

            Assert.True(clip.Success, clip.Problem);
            Assert.Equal(StreamRecordingPhase.Idle, recorder.Status.Phase);
            Assert.NotNull(launcher.EncodeArguments);
            var encode = launcher.EncodeArguments!;
            Assert.Equal(expectedLength.ToString(), encode[Array.IndexOf(encode, "-t") + 1]);
        }
        finally
        {
            launcher.ReleaseNormalization();
            if (recorder is not null) await recorder.StopAsync();
            if (clipping is { IsCompleted: false })
            {
                try { await clipping; }
                catch { }
            }
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task A_clip_waits_for_the_recording_to_flush_before_freezing_its_tail()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "test-runs", "stream-clip-flush-" + Guid.NewGuid().ToString("N"));
        var recording = Recording(40);
        var lastOffset = (int)recording.Fragments[^1].Offset;
        var launcher = new ClipTitleLauncher(recording.Bytes[..lastOffset], delayedStop: true);
        StreamRecording? recorder = null;
        Task<StreamClipResult>? clipping = null;
        Task? stopping = null;
        try
        {
            var paths = AppPaths.ForRoot(root);
            var settings = new SettingsService(paths, NullLogger<SettingsService>.Instance);
            recorder = new StreamRecording(settings, new ReadyTools(), paths, new SecretMasker(),
                NullLogger<StreamRecording>.Instance, launcher: launcher, time: new FakeTimeProvider());
            await recorder.StartAsync("rtmp://127.0.0.1/live", CancellationToken.None);
            await WaitForPhaseAsync(recorder, StreamRecordingPhase.Recording);
            clipping = recorder.ClipAsync();
            await WaitForAsync(() => recorder.Status.MakingClip);
            stopping = recorder.StopAsync();
            await launcher.Capture!.StopRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Task.WhenAny(launcher.NormalizationStarted.Task, Task.Delay(200));
            Assert.False(launcher.NormalizationStarted.Task.IsCompleted);

            await using (var file = new FileStream(recorder.Status.FilePath!, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                await file.WriteAsync(recording.Bytes.AsMemory(lastOffset));
            launcher.Capture.Finish();
            await stopping;
            await launcher.NormalizationStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(recording.Expected(Enumerable.Range(0, 40)), launcher.NormalizedInput);
            launcher.ReleaseNormalization();
            Assert.True((await clipping).Success);
        }
        finally
        {
            launcher.Capture?.Finish();
            launcher.ReleaseNormalization();
            if (stopping is not null) await stopping;
            if (recorder is not null) await recorder.StopAsync();
            if (clipping is not null) await clipping;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData("tkhd")]
    [InlineData("mdhd")]
    public async Task Empty_track_headers_are_reported_as_invalid_recordings(string emptyHeader)
    {
        var root = Path.Combine(Path.GetTempPath(), "ss-stream-metadata-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var track = new byte[16];
            BinaryPrimitives.WriteUInt32BigEndian(track.AsSpan(12), 1);
            var media = new byte[16];
            BinaryPrimitives.WriteUInt32BigEndian(media.AsSpan(12), 10);
            var handler = new byte[12];
            "vide"u8.CopyTo(handler.AsSpan(8));
            var movie = MovieBox("moov", MovieBox("trak",
                MovieBox("tkhd", emptyHeader == "tkhd" ? [] : track),
                MovieBox("mdia", MovieBox("hdlr", handler), MovieBox("mdhd", emptyHeader == "mdhd" ? [] : media))));
            var file = Path.Combine(root, "invalid.mp4");
            await File.WriteAllBytesAsync(file, movie);
            await Assert.ThrowsAsync<InvalidDataException>(() => FragmentedMp4.SnapshotTailAsync(file,
                Path.Combine(root, "clip.mp4"), TimeSpan.FromMinutes(5), CancellationToken.None));
            Assert.False(File.Exists(Path.Combine(root, "clip.mp4")));
        }
        finally { Directory.Delete(root, true); }
    }

    private static byte[] MovieBox(string name, params byte[][] parts)
    {
        var box = new byte[8 + parts.Sum(p => p.Length)];
        BinaryPrimitives.WriteUInt32BigEndian(box, (uint)box.Length);
        Encoding.ASCII.GetBytes(name).CopyTo(box, 4);
        var offset = 8;
        foreach (var part in parts)
        {
            part.CopyTo(box, offset);
            offset += part.Length;
        }
        return box;
    }

    [Fact]
    public async Task A_clip_starts_at_the_last_keyframe_before_its_length_and_skips_fragments_without_video()
    {
        // 250 ms fragments with a keyframe every 2 seconds; fragment 30 only has sound.
        var recording = Recording(40, video: i => i != 30);
        using var scratch = new Scratch();
        var source = await scratch.WriteAsync(recording.Bytes);
        var clip = await SnapshotAsync(source, limit: null, index: null);

        // The newest fragment is at 9.75 s, so the 5-second clip starts at the keyframe at 4 s (fragment 16).
        Assert.Equal(recording.Expected(Enumerable.Range(16, 24).Where(i => i != 30)), clip);
    }

    [Fact]
    public async Task Later_clips_only_read_what_was_recorded_since_and_keep_only_the_last_few_minutes()
    {
        var recording = Recording(40);
        using var scratch = new Scratch();
        var source = await scratch.WriteAsync(recording.Bytes);
        var index = new FragmentIndex();
        var limits = recording.Fragments.Skip(1).SelectMany(f => new[] { f.Offset + 20, f.End - 10, f.End });
        foreach (var limit in limits)
        {
            var reused = await SnapshotAsync(source, limit, index);
            Assert.Equal(await SnapshotAsync(source, limit, index: null), reused);
        }

        Assert.Equal(recording.Bytes.Length, index.ScannedTo);
        Assert.Equal(24, index.Fragments.Count);
    }

    [Fact]
    public async Task A_clip_after_the_recording_times_jump_back_reads_the_whole_recording_again()
    {
        var recording = Recording(48, time: i => (ulong)(i < 40 ? i : i - 40) * 250);
        using var scratch = new Scratch();
        var source = await scratch.WriteAsync(recording.Bytes);
        var index = new FragmentIndex();
        await SnapshotAsync(source, recording.Fragments[39].End, index);
        Assert.Equal(24, index.Fragments.Count);

        var clip = await SnapshotAsync(source, limit: null, index);

        // No keyframe is 5 seconds before the newest fragment's time any more, so everything is kept, as without an index.
        Assert.Equal(recording.Expected(Enumerable.Range(0, 48)), clip);
        Assert.Equal(48, index.Fragments.Count);
    }

    private sealed record SyntheticRecording(byte[] Bytes, int HeaderLength, IReadOnlyList<(long Offset, long End)> Fragments)
    {
        public byte[] Expected(IEnumerable<int> fragments) =>
            [.. Bytes.AsSpan(0, HeaderLength), .. fragments.SelectMany(i => Bytes[(int)Fragments[i].Offset..(int)Fragments[i].End])];
    }

    private static SyntheticRecording Recording(int count, Func<int, ulong>? time = null, Func<int, bool>? video = null)
    {
        var headers = MovieBox("ftyp", "isom"u8.ToArray(), new byte[4])
            .Concat(MovieBox("moov", Track(2, "soun", 48000), Track(1, "vide", 1000))).ToArray();
        var bytes = new List<byte>(headers);
        bytes.AddRange(MovieBox("free", new byte[24]));
        var fragments = new List<(long, long)>();
        for (var i = 0; i < count; i++)
        {
            var start = bytes.Count;
            var sound = TrackFragment(2, (ulong)i * 12000, keyframe: true);
            bytes.AddRange(video?.Invoke(i) == false
                ? MovieBox("moof", MovieBox("mfhd", new byte[8]), sound)
                : MovieBox("moof", MovieBox("mfhd", new byte[8]), sound, TrackFragment(1, time?.Invoke(i) ?? (ulong)i * 250, keyframe: i % 8 == 0)));
            bytes.AddRange(MovieBox("mdat", Enumerable.Repeat((byte)i, 100 + i).ToArray()));
            fragments.Add((start, bytes.Count));
        }

        return new SyntheticRecording([.. bytes], headers.Length, fragments);
    }

    private static byte[] Track(uint id, string handler, uint timescale)
    {
        var header = new byte[20];
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(12), id);
        var media = new byte[20];
        BinaryPrimitives.WriteUInt32BigEndian(media.AsSpan(12), timescale);
        var kind = new byte[12];
        Encoding.ASCII.GetBytes(handler).CopyTo(kind, 8);
        return MovieBox("trak", MovieBox("tkhd", header), MovieBox("mdia", MovieBox("hdlr", kind), MovieBox("mdhd", media)));
    }

    private static byte[] TrackFragment(uint id, ulong time, bool keyframe)
    {
        var header = new byte[8];
        BinaryPrimitives.WriteUInt32BigEndian(header, 0x020000);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), id);
        var decodeTime = new byte[12];
        decodeTime[0] = 1;
        BinaryPrimitives.WriteUInt64BigEndian(decodeTime.AsSpan(4), time);
        var run = new byte[16];
        BinaryPrimitives.WriteUInt32BigEndian(run, 0x000005);
        BinaryPrimitives.WriteUInt32BigEndian(run.AsSpan(4), 1);
        BinaryPrimitives.WriteUInt32BigEndian(run.AsSpan(12), keyframe ? 0x02000000u : 0x01010000u);
        return MovieBox("traf", MovieBox("tfhd", header), MovieBox("tfdt", decodeTime), MovieBox("trun", run));
    }

    private static async Task<byte[]> SnapshotAsync(string source, long? limit, FragmentIndex? index)
    {
        var clip = Path.Combine(Path.GetDirectoryName(source)!, "clip-" + Guid.NewGuid().ToString("N") + ".mp4");
        try
        {
            await FragmentedMp4.SnapshotTailAsync(source, clip, TimeSpan.FromSeconds(5), CancellationToken.None, limit, index);
            return await File.ReadAllBytesAsync(clip);
        }
        finally { File.Delete(clip); }
    }

    private sealed class Scratch : IDisposable
    {
        public string Root { get; } = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ss-stream-clip-" + Guid.NewGuid().ToString("N"))).FullName;

        public async Task<string> WriteAsync(byte[] bytes)
        {
            var path = Path.Combine(Root, "recording.mp4");
            await File.WriteAllBytesAsync(path, bytes);
            return path;
        }

        public void Dispose() => Directory.Delete(Root, true);
    }

    private sealed class MissingTools : IToolLocator
    {
        public string? MediaMtxPath => null;
        public string? FfmpegPath => null;
        public string? FfprobePath => null;
        public bool IsReady => false;
        public event EventHandler? Changed { add { } remove { } }
    }

    private sealed class ReadyTools : IToolLocator
    {
        public string? MediaMtxPath => null;
        public string? FfmpegPath => "ffmpeg";
        public string? FfprobePath => "ffprobe";
        public bool IsReady => true;
        public event EventHandler? Changed { add { } remove { } }
    }

    private sealed class FixedTitle(string? title) : IStreamRecordingTitle
    {
        public int Calls { get; private set; }

        public Task<string?> ReadAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(title);
        }
    }

    private sealed class MutableTitle(string? value) : IStreamRecordingTitle
    {
        public string? Value { get; set; } = value;

        public Task<string?> ReadAsync(CancellationToken cancellationToken = default) => Task.FromResult(Value);
    }

    private sealed class ClipTitleLauncher(
        byte[] recording,
        string clipDuration = "1",
        TimeSpan? initialMediaPosition = null,
        TimeSpan? mediaPositionOnQuit = null,
        bool delayedStop = false) : IProcessLauncher
    {
        private readonly TaskCompletionSource _normalization = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource NormalizationStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string[]? EncodeArguments { get; private set; }
        public byte[]? NormalizedInput { get; private set; }
        public HeldCapture? Capture { get; private set; }

        public IChildProcess Start(string fileName, IEnumerable<string> arguments, string workingDirectory)
        {
            var args = arguments.ToArray();
            if (args.Contains("-progress"))
            {
                File.WriteAllBytes(args[^1], recording);
                return Capture = new HeldCapture(
                    initialMediaPosition ?? TimeSpan.FromSeconds(1),
                    mediaPositionOnQuit,
                    delayedStop);
            }

            if (args.Contains("-avoid_negative_ts"))
            {
                NormalizedInput = File.ReadAllBytes(args[Array.IndexOf(args, "-i") + 1]);
                File.WriteAllBytes(args[^1], [1]);
                NormalizationStarted.TrySetResult();
                return new ScriptedClipProcess(string.Empty, _normalization.Task);
            }

            if (fileName == "ffprobe")
                return new ScriptedClipProcess($$"""{"streams":[{"start_time":"0","duration":"{{clipDuration}}"}]}""");

            if (args.Contains("-ss")) EncodeArguments = args;
            File.WriteAllBytes(args[^1], [1]);
            return new ScriptedClipProcess();
        }

        public void ReleaseNormalization() => _normalization.TrySetResult();
        public Task PublishProgressAsync(TimeSpan position) =>
            (Capture ?? throw new InvalidOperationException("Recording has not started.")).PublishProgressAsync(position);
    }

    private sealed class HeldCapture : IChildProcess
    {
        private readonly TaskCompletionSource _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ProgressOutput _progress = new();
        public TaskCompletionSource StopRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Id => 1;
        public int ExitCode => 0;
        public bool HasExited => _exit.Task.IsCompleted;
        public StreamReader StandardOutput { get; }
        public StreamReader StandardError { get; } = new(new MemoryStream());
        public StreamWriter StandardInput { get; }
        public Process? InnerProcess => null;
        private readonly TimeSpan? _mediaPositionOnQuit;
        private readonly bool _delayedStop;
        public HeldCapture(TimeSpan initialPosition, TimeSpan? mediaPositionOnQuit = null, bool delayedStop = false)
        {
            _mediaPositionOnQuit = mediaPositionOnQuit;
            _delayedStop = delayedStop;
            StandardOutput = new StreamReader(_progress);
            StandardInput = new QuitWriter(this);
            PublishProgress(initialPosition);
        }
        private void PublishProgress(TimeSpan position)
        {
            var line = Encoding.UTF8.GetBytes($"out_time_us={(long)position.TotalMicroseconds}\n");
            _progress.Publish(line);
        }
        public Task PublishProgressAsync(TimeSpan position)
        {
            var line = Encoding.UTF8.GetBytes($"out_time_us={(long)position.TotalMicroseconds}\n");
            return _progress.PublishAsync(line);
        }
        public void Finish()
        {
            _exit.TrySetResult();
            _progress.Dispose();
        }
        private void Quit()
        {
            if (_mediaPositionOnQuit is { } position) PublishProgress(position);
            StopRequested.TrySetResult();
            if (!_delayedStop) Finish();
        }
        public Task WaitForExitAsync(CancellationToken cancellationToken) => _exit.Task.WaitAsync(cancellationToken);
        public void Kill(bool entireProcessTree) => Finish();
        public void Dispose()
        {
            _progress.Dispose();
            StandardOutput.Dispose();
            StandardError.Dispose();
            StandardInput.Dispose();
        }

        private sealed class QuitWriter(HeldCapture capture) : StreamWriter(new MemoryStream())
        {
            public override Task WriteLineAsync(string? value)
            {
                capture.Quit();
                return Task.CompletedTask;
            }
        }
    }

    private sealed class ProgressOutput : Stream
    {
        private readonly Channel<QueuedLine> _lines = Channel.CreateUnbounded<QueuedLine>();
        private byte[] _current = [];
        private int _offset;
        private TaskCompletionSource? _consumed;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public void Publish(byte[] line) => _lines.Writer.TryWrite(new(line, null));
        public Task PublishAsync(byte[] line)
        {
            var consumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _lines.Writer.TryWrite(new(line, consumed));
            return consumed.Task;
        }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            while (_offset == _current.Length)
            {
                if (!await _lines.Reader.WaitToReadAsync(cancellationToken))
                    return 0;
                if (!_lines.Reader.TryRead(out var line)) continue;
                _current = line.Bytes;
                _consumed = line.Consumed;
                _offset = 0;
            }

            var length = Math.Min(buffer.Length, _current.Length - _offset);
            _current.AsMemory(_offset, length).CopyTo(buffer);
            _offset += length;
            if (_offset == _current.Length)
            {
                _consumed?.TrySetResult();
                _consumed = null;
            }
            return length;
        }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing) _lines.Writer.TryComplete();
            base.Dispose(disposing);
        }

        private readonly record struct QueuedLine(byte[] Bytes, TaskCompletionSource? Consumed);
    }

    private sealed class ScriptedClipProcess(string output = "", Task? exit = null) : IChildProcess
    {
        private readonly Task _exit = exit ?? Task.CompletedTask;
        public int Id => 1;
        public int ExitCode => 0;
        public bool HasExited => _exit.IsCompleted;
        public StreamReader StandardOutput { get; } = new(new MemoryStream(Encoding.UTF8.GetBytes(output)));
        public StreamReader StandardError { get; } = new(new MemoryStream());
        public StreamWriter StandardInput { get; } = new(new MemoryStream());
        public Process? InnerProcess => null;
        public Task WaitForExitAsync(CancellationToken cancellationToken) => _exit.WaitAsync(cancellationToken);
        public void Kill(bool entireProcessTree) { }
        public void Dispose()
        {
            StandardOutput.Dispose();
            StandardError.Dispose();
            StandardInput.Dispose();
        }
    }

    private static async Task WaitForPhaseAsync(IStreamRecording recorder, StreamRecordingPhase phase)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (recorder.Status.Phase != phase) await Task.Delay(10, timeout.Token);
    }

    private static async Task WaitForAsync(Func<bool> ready)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!ready()) await Task.Delay(10, timeout.Token);
    }

    private sealed class CompletedCaptureLauncher : IProcessLauncher
    {
        private readonly CompletedCapture _capture = new();
        public string? Output { get; private set; }

        public IChildProcess Start(string fileName, IEnumerable<string> arguments, string workingDirectory)
        {
            Output = arguments.Last();
            File.WriteAllBytes(Output, [1]);
            return _capture;
        }
    }

    private sealed class CompletedCapture : IChildProcess
    {
        public int Id => 1;
        public int ExitCode => 0;
        public bool HasExited => true;
        public StreamReader StandardOutput { get; } = new(new MemoryStream());
        public StreamReader StandardError { get; } = new(new MemoryStream());
        public StreamWriter StandardInput { get; } = new(new MemoryStream());
        public Process? InnerProcess => null;
        public Task WaitForExitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public void Kill(bool entireProcessTree) { }
        public void Dispose()
        {
            StandardOutput.Dispose();
            StandardError.Dispose();
            StandardInput.Dispose();
        }
    }

    private sealed class NoProcesses : IProcessLauncher
    {
        public IChildProcess Start(string fileName, IEnumerable<string> arguments, string workingDirectory)
            => throw new Xunit.Sdk.XunitException("Recording was off or unavailable but a process was started.");
    }
}
