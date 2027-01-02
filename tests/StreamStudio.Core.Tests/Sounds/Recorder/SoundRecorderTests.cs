using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Sounds;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Engine;
using StreamStudio.Core.Tests.Recording;
using StreamStudio.Core.Tests.Storage;

namespace StreamStudio.Core.Tests.Sounds.Recorder;

/// <summary>The recorder as a page uses it: ask for a sound, get a file back or nothing.</summary>
public sealed class SoundRecorderTests : IDisposable
{
    private const int Rate = RecordingTimeline.Rate;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-recorder-root-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly FakeAudioInputFactory _factory = new();
    private readonly FakeAudioCatalog _catalog = new();
    private readonly FakeRecorderHost _host = new();
    private readonly InMemorySettings _settings = new();
    private readonly AppPaths _paths;
    private readonly RecordingLibrary _library;
    private readonly SoundRecorder _recorder;

    public SoundRecorderTests()
    {
        _paths = AppPaths.ForRoot(_root);
        _library = new RecordingLibrary(_paths, _time, NullLogger<RecordingLibrary>.Instance);
        _recorder = NewRecorder();
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public async Task A_recording_goes_from_the_window_to_the_page_as_a_file()
    {
        var changes = 0;
        _recorder.Changed += (_, _) => Interlocked.Increment(ref changes);
        var (recording, session) = Open();
        Assert.True(_recorder.IsOpen);
        Assert.Equal(1, _host.Opens);
        var mic = ListeningToMicrophone();

        session.Record();
        Hear(mic, 1);
        _time.Advance(TimeSpan.FromSeconds(1));
        session.Stop();
        await session.SaveAsync();
        var sound = await recording;

        Assert.NotNull(sound);
        try
        {
            Assert.StartsWith(_recorder.RecordingsFolder + Path.DirectorySeparatorChar, sound.FilePath);
            Assert.True(File.Exists(sound.FilePath));
            Assert.False(_recorder.IsOpen);
            Assert.Equal(1, _host.Closed);
            Assert.Equal(2, Volatile.Read(ref changes));
        }
        finally
        {
            sound.Discard();
        }

        Assert.False(File.Exists(sound.FilePath));
    }

    [Fact]
    public async Task A_soundboard_recording_keeps_the_group_she_chose_before_saving()
    {
        var studio = new InMemoryStudio(new StudioState { Soundboards = [new Soundboard { Id = "b", Groups = [new SoundGroup { Id = "g", Name = "Greetings" }] }] });
        using var groups = new SoundboardGroupPicker(studio, "b");
        var recording = _recorder.RecordAsync(groups);
        var session = _host.Last;
        var mic = ListeningToMicrophone();

        Assert.Same(groups, session.SoundboardGroups);
        groups.GroupId = "g";
        session.Record();
        Hear(mic, 1);
        _time.Advance(TimeSpan.FromSeconds(1));
        session.Stop();
        await session.SaveAsync();
        var sound = await recording;

        Assert.NotNull(sound);
        try { Assert.Equal("g", sound.SoundboardGroupId); }
        finally { sound.Discard(); }
    }

    [Fact]
    public async Task Asking_again_while_the_recorder_is_open_brings_it_to_the_front()
    {
        var (first, session) = Open();

        var second = await _recorder.RecordAsync();

        Assert.Null(second);
        Assert.Equal(1, _host.BroughtToFront);
        Assert.Equal(1, _host.Opens);
        Assert.True(_recorder.IsOpen);

        session.Cancel();

        Assert.Null(await first);
    }

    [Fact]
    public async Task Closing_the_window_without_saving_gives_nothing_back()
    {
        var (recording, session) = Open();

        Assert.True(session.RequestClose());

        Assert.Null(await recording);
        Assert.False(_recorder.IsOpen);
        Assert.Equal(1, _host.Closed);
    }

    [Fact]
    public async Task Cancelling_closes_the_recorder_and_gives_nothing_back()
    {
        using var cancel = new CancellationTokenSource();
        var (recording, _) = Open(cancel.Token);
        Assert.True(_recorder.IsOpen);

        await cancel.CancelAsync();

        Assert.Null(await recording);
        Assert.False(_recorder.IsOpen);
        Assert.Equal(1, _host.Closed);
    }

    [Fact]
    public async Task A_request_that_is_already_cancelled_opens_nothing()
    {
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        Assert.Null(await _recorder.RecordAsync(cancel.Token));

        Assert.Equal(0, _host.Opens);
        Assert.False(_recorder.IsOpen);
    }

    [Fact]
    public async Task Quitting_closes_the_recorder_at_once_and_it_does_not_open_again()
    {
        var (recording, _) = Open();

        _recorder.CloseForQuit();

        Assert.Null(await recording);
        Assert.True(_host.Closed >= 1);
        var opens = _host.Opens;

        Assert.Null(await _recorder.RecordAsync());

        Assert.Equal(opens, _host.Opens);
    }

    [Fact]
    public async Task Quitting_before_the_recorder_was_opened_stops_it_opening()
    {
        _recorder.CloseForQuit();

        Assert.Null(await _recorder.RecordAsync());

        Assert.Equal(0, _host.Opens);
        Assert.False(_recorder.IsOpen);
    }

    [Fact]
    public async Task Update_is_refused_while_a_recording_is_open()
    {
        var (recording, session) = Open();

        Assert.False(_recorder.TryHoldForUpdate());
        Assert.True(_recorder.IsOpen);

        session.Cancel();
        Assert.Null(await recording);
        Assert.True(_recorder.TryHoldForUpdate());
    }

    [Fact]
    public async Task Update_is_refused_while_a_saved_recording_is_still_being_copied_to_my_recordings()
    {
        var library = new SlowRecordingLibrary();
        var recorder = NewRecorder(library);

        var recording = await SaveWithoutWaitingAsync(recorder, "Boss pull");
        SessionRig.WaitFor(() => library.Started == 1, "the copy to begin");

        Assert.False(recorder.IsOpen);
        Assert.False(recorder.TryHoldForUpdate());

        library.LetOneFinish();
        var sound = await recording;

        Assert.NotNull(sound);
        try
        {
            Assert.Equal("Boss pull", Assert.Single(library.Kept.Added).Name);
            Assert.True(recorder.TryHoldForUpdate());
        }
        finally
        {
            sound.Discard();
        }
    }

    [Fact]
    public async Task Update_waits_for_every_saved_recording_that_is_still_being_copied()
    {
        var library = new SlowRecordingLibrary();
        var recorder = NewRecorder(library);
        var first = await SaveWithoutWaitingAsync(recorder, "First");
        SessionRig.WaitFor(() => library.Started == 1, "the first copy to begin");
        var second = await SaveWithoutWaitingAsync(recorder, "Second");
        SessionRig.WaitFor(() => library.Started == 2, "the second copy to begin");

        library.LetOneFinish();
        await Task.WhenAny(first, second);

        Assert.False(recorder.TryHoldForUpdate());

        library.LetOneFinish();
        var sounds = await Task.WhenAll(first, second);

        try
        {
            Assert.True(recorder.TryHoldForUpdate());
        }
        finally
        {
            foreach (var sound in sounds) sound?.Discard();
        }
    }

    [Fact]
    public async Task Update_is_not_kept_waiting_by_a_saved_recording_that_could_not_be_copied()
    {
        var library = new FakeRecordingLibrary { AddThrows = new InvalidOperationException("No room.") };
        var recorder = NewRecorder(library);

        var sound = await RecordAndSaveAsync(recorder, "Boss pull");

        try
        {
            Assert.Equal(RecordingProblem.CouldNotAccess, sound.LibraryProblem);
            Assert.True(recorder.TryHoldForUpdate());
        }
        finally
        {
            sound.Discard();
        }
    }

    [Fact]
    public async Task Update_is_not_kept_waiting_when_the_recorder_fails_after_a_recording_was_saved()
    {
        var recorder = NewRecorder();
        recorder.Changed += (_, _) =>
        {
            if (!recorder.IsOpen) throw new InvalidOperationException("Something listening failed.");
        };

        var recording = await SaveWithoutWaitingAsync(recorder);

        await Assert.ThrowsAsync<InvalidOperationException>(() => recording);
        Assert.True(recorder.TryHoldForUpdate());
    }

    [Fact]
    public async Task Update_hold_prevents_new_recordings_and_can_be_released()
    {
        Assert.True(_recorder.TryHoldForUpdate());
        Assert.False(_recorder.TryHoldForUpdate());
        Assert.Null(await _recorder.RecordAsync());
        Assert.Equal(0, _host.Opens);

        _recorder.ReleaseUpdateHold();
        var (recording, session) = Open();
        Assert.True(_recorder.IsOpen);
        session.Cancel();
        Assert.Null(await recording);
    }

    [Fact]
    public async Task Her_choices_are_remembered_and_used_next_time()
    {
        var (first, session) = Open();
        SessionRig.WaitFor(() => session.View.CanRecord, "the recorder to be listening");
        Assert.Equal(0, _settings.Updates);

        await session.SetEnabledAsync(RecorderSource.Speakers, false);
        await session.SelectDeviceAsync(RecorderSource.Microphone, "mic-b");

        Assert.False(_settings.Current.Recorder.UseSpeakers);
        Assert.Equal("mic-b", _settings.Current.Recorder.MicrophoneId);
        Assert.Equal(2, _settings.Updates);
        Assert.True(session.RequestClose());
        Assert.Null(await first);

        var (second, next) = Open();
        SessionRig.WaitFor(() => next.View.CanRecord, "the recorder to be listening again");

        Assert.False(next.View.Speakers.On);
        Assert.Equal("mic-b", _factory.Latest(RecorderSource.Microphone).DeviceId);
        Assert.Equal(1, _factory.Opened(RecorderSource.Speakers));
        Assert.Equal(2, _host.Opens);

        next.Cancel();

        Assert.Null(await second);
    }

    [Fact]
    public async Task Turning_a_source_back_on_is_remembered_too()
    {
        var (recording, session) = Open();
        SessionRig.WaitFor(() => session.View.CanRecord, "the recorder to be listening");

        await session.SetEnabledAsync(RecorderSource.Microphone, false);
        await session.SetEnabledAsync(RecorderSource.Microphone, true);

        Assert.True(_settings.Current.Recorder.UseMicrophone);
        Assert.Equal(2, _settings.Updates);

        session.Cancel();
        await recording;
    }

    [Fact]
    public async Task The_session_gets_a_copy_of_her_choices_not_the_settings_themselves()
    {
        _settings.Current.Recorder.MicrophoneId = "mic-b";
        var saved = _settings.Current.Recorder;
        var (recording, session) = Open();
        SessionRig.WaitFor(() => session.View.CanRecord, "the recorder to be listening");

        await session.SetEnabledAsync(RecorderSource.Speakers, false);

        Assert.NotSame(saved, _settings.Current.Recorder);
        Assert.True(saved.UseSpeakers);
        Assert.Equal("mic-b", saved.MicrophoneId);

        session.Cancel();
        await recording;
    }

    [Fact]
    public async Task A_window_that_cannot_open_is_reported_and_the_recorder_can_be_used_again()
    {
        _host.OpenFails = new InvalidOperationException("No window.");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _recorder.RecordAsync());

        Assert.False(_recorder.IsOpen);
        Assert.Equal(1, _host.Closed);

        _host.OpenFails = null;
        var (recording, session) = Open();

        Assert.True(_recorder.IsOpen);

        session.Cancel();

        Assert.Null(await recording);
        Assert.False(_recorder.IsOpen);
    }

    [Fact]
    public void Recordings_wait_in_the_runtime_folder()
    {
        Assert.Equal(Path.Combine(_paths.RuntimeDir, "recordings"), _recorder.RecordingsFolder);
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef", true)]
    [InlineData("0123456789ABCDEF0123456789ABCDEF", false)]
    [InlineData("0123456789abcdef0123456789abcde", false)]
    [InlineData("0123456789abcdef0123456789abcdef0", false)]
    [InlineData("g123456789abcdef0123456789abcdef", false)]
    [InlineData("", false)]
    [InlineData("my recordings", false)]
    public void Only_folders_the_recorder_made_are_recognised(string name, bool expected)
    {
        Assert.Equal(expected, SoundRecorder.IsRecordingFolderName(name));
    }

    [Fact]
    public async Task Recordings_left_behind_for_more_than_a_day_are_tidied_up_and_nothing_else_is_touched()
    {
        var folder = _recorder.RecordingsFolder;
        var old = Leftover(folder, Guid.NewGuid().ToString("N"), TimeSpan.FromDays(2), "a.wav");
        var recent = Leftover(folder, Guid.NewGuid().ToString("N"), TimeSpan.FromHours(2), "b.wav");
        var hers = Leftover(folder, "my-own-folder", TimeSpan.FromDays(30), "c.wav");
        var mixed = Leftover(folder, Guid.NewGuid().ToString("N"), TimeSpan.FromDays(2), "d.wav", "keep.txt");

        var (recording, session) = Open();
        SessionRig.WaitFor(() => !Directory.Exists(old) && !File.Exists(Path.Combine(mixed, "d.wav")), "the old recordings to be tidied up");

        Assert.True(File.Exists(Path.Combine(recent, "b.wav")));
        Assert.True(File.Exists(Path.Combine(hers, "c.wav")));
        Assert.True(File.Exists(Path.Combine(mixed, "keep.txt")));

        session.Cancel();
        await recording;
    }

    [Fact]
    public void Every_part_it_needs_must_be_given()
    {
        var log = NullLogger<SoundRecorder>.Instance;

        Assert.Throws<ArgumentNullException>(() => new SoundRecorder(null!, _catalog, _host, _settings, _paths, _library, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundRecorder(_factory, null!, _host, _settings, _paths, _library, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundRecorder(_factory, _catalog, null!, _settings, _paths, _library, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundRecorder(_factory, _catalog, _host, null!, _paths, _library, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundRecorder(_factory, _catalog, _host, _settings, null!, _library, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundRecorder(_factory, _catalog, _host, _settings, _paths, null!, _time, log));
        Assert.Throws<ArgumentNullException>(() => new SoundRecorder(_factory, _catalog, _host, _settings, _paths, _library, null!, log));
        Assert.Throws<ArgumentNullException>(() => new SoundRecorder(_factory, _catalog, _host, _settings, _paths, _library, _time, null!));
    }

    [Fact]
    public async Task A_recording_she_saves_is_kept_in_my_recordings_as_well_as_going_to_the_page()
    {
        var sound = await RecordAndSaveAsync(name: "Boss pull");

        try
        {
            Assert.Null(sound.LibraryProblem);
            Assert.True(File.Exists(sound.FilePath));
            var kept = Assert.Single(_library.List());
            Assert.Equal("Boss pull", kept.Name);
            Assert.Equal(sound.Name, kept.Name);
            Assert.Equal(RecordingSource.Recorded, kept.Source);
            Assert.Equal("wav", kept.Format);
            Assert.Equal(new FileInfo(sound.FilePath).Length, kept.Bytes);
            Assert.Equal(File.ReadAllBytes(sound.FilePath), File.ReadAllBytes(Path.Combine(_paths.RecordingLibraryDir, kept.Id + ".wav")));
        }
        finally
        {
            sound.Discard();
        }

        // The page is finished with its file, and what she kept is still there.
        Assert.False(File.Exists(sound.FilePath));
        var stillKept = Assert.Single(_library.List());
        Assert.True(File.Exists(Path.Combine(_paths.RecordingLibraryDir, stillKept.Id + ".wav")));
    }

    [Fact]
    public async Task Every_recording_is_kept_whichever_page_asked_for_it()
    {
        var first = await RecordAndSaveAsync(name: "First");
        var second = await RecordAndSaveAsync(name: "Second");
        try
        {
            Assert.Equal(["Second", "First"], _library.List().Select(item => item.Name));
        }
        finally
        {
            first.Discard();
            second.Discard();
        }
    }

    [Fact]
    public async Task A_recording_that_cannot_be_kept_still_goes_to_the_page_and_the_reason_is_noted()
    {
        var library = new FakeRecordingLibrary { AddFails = RecordingProblem.DiskFull };
        var log = new CaptureLogger<SoundRecorder>();
        var recorder = new SoundRecorder(_factory, _catalog, _host, _settings, _paths, library, _time, log);

        var sound = await RecordAndSaveAsync(recorder, "Secret boss pull");

        try
        {
            Assert.True(File.Exists(sound.FilePath));
            Assert.Equal(RecordingProblem.DiskFull, sound.LibraryProblem);
            Assert.Equal("Secret boss pull", Assert.Single(library.Added).Name);
            Assert.Contains("DiskFull", log.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain("Secret boss pull", log.AllText, StringComparison.Ordinal);
        }
        finally
        {
            sound.Discard();
        }
    }

    [Fact]
    public async Task A_library_that_throws_does_not_stop_the_recording_reaching_the_page()
    {
        var library = new FakeRecordingLibrary { AddThrows = new InvalidOperationException("Secret boss pull is in the message") };
        var log = new CaptureLogger<SoundRecorder>();
        var recorder = new SoundRecorder(_factory, _catalog, _host, _settings, _paths, library, _time, log);

        var sound = await RecordAndSaveAsync(recorder, "Secret boss pull");

        try
        {
            Assert.True(File.Exists(sound.FilePath));
            Assert.Equal(RecordingProblem.CouldNotAccess, sound.LibraryProblem);
            Assert.Contains("InvalidOperationException", log.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain("Secret boss pull", log.AllText, StringComparison.Ordinal);
        }
        finally
        {
            sound.Discard();
        }

        Assert.False(File.Exists(sound.FilePath));
    }

    [Fact]
    public async Task A_recording_she_cancels_is_not_kept()
    {
        var (recording, session) = Open();

        session.Cancel();

        Assert.Null(await recording);
        Assert.Empty(_library.List());
        Assert.False(Directory.Exists(_paths.RecordingLibraryDir) && Directory.EnumerateFileSystemEntries(_paths.RecordingLibraryDir).Any());
    }

    [Fact]
    public async Task Copies_of_sounds_picked_from_my_recordings_are_tidied_up_too_when_they_are_left_behind()
    {
        var folder = _recorder.RecordingsFolder;
        var old = Leftover(folder, Guid.NewGuid().ToString("N"), TimeSpan.FromDays(2), "a.mp3", "b.ogg", "c.wav", "keep.txt");
        var recent = Leftover(folder, Guid.NewGuid().ToString("N"), TimeSpan.FromHours(2), "d.mp3");

        var (recording, session) = Open();
        SessionRig.WaitFor(() => !File.Exists(Path.Combine(old, "a.mp3")) && !File.Exists(Path.Combine(old, "b.ogg")) && !File.Exists(Path.Combine(old, "c.wav")), "the old copies to be tidied up");

        Assert.True(File.Exists(Path.Combine(old, "keep.txt")));
        Assert.True(File.Exists(Path.Combine(recent, "d.mp3")));

        session.Cancel();
        await recording;
    }

    private SoundRecorder NewRecorder(IRecordingLibrary? library = null) =>
        new(_factory, _catalog, _host, _settings, _paths, library ?? _library, _time, NullLogger<SoundRecorder>.Instance);

    /// <summary>Opens the recorder; the window is opened by the time the call returns.</summary>
    private (Task<RecordedSound?> Recording, RecorderSession Session) Open(CancellationToken cancellationToken = default, SoundRecorder? recorder = null)
    {
        var recording = (recorder ?? _recorder).RecordAsync(cancellationToken);
        return (recording, _host.Last);
    }

    /// <summary>Records a second of a tone, names it and saves it, as she would; what the page would be handed comes back.</summary>
    private async Task<RecordedSound> RecordAndSaveAsync(SoundRecorder? recorder = null, string? name = null)
    {
        var recording = await SaveWithoutWaitingAsync(recorder, name);
        return await recording ?? throw new InvalidOperationException("Nothing was saved.");
    }

    /// <summary>
    /// Records and saves as <see cref="RecordAndSaveAsync"/> does, but comes back as soon as it's saved, with the request
    /// still going: the recorder may be copying what she saved yet.
    /// </summary>
    private async Task<Task<RecordedSound?>> SaveWithoutWaitingAsync(SoundRecorder? recorder = null, string? name = null)
    {
        var micsBefore = _factory.Opened(RecorderSource.Microphone);
        var (recording, session) = Open(default, recorder);
        FakeAudioInput? mic = null;
        SessionRig.WaitFor(
            () =>
            {
                var mics = _factory.Inputs.Where(i => i.Source == RecorderSource.Microphone).ToList();
                mic = mics.Count > micsBefore ? mics[micsBefore] : null;
                return mic is { StartCalls: > 0 };
            },
            "this recording's microphone to be listened to");
        session.Record();
        Hear(mic!, 1);
        _time.Advance(TimeSpan.FromSeconds(1));
        session.Stop();
        if (name is not null)
        {
            session.SetName(name);
        }

        await session.SaveAsync();
        return recording;
    }

    private FakeAudioInput ListeningToMicrophone()
    {
        FakeAudioInput? mic = null;
        SessionRig.WaitFor(
            () =>
            {
                mic = _factory.Inputs.LastOrDefault(i => i.Source == RecorderSource.Microphone);
                return mic is { StartCalls: > 0 };
            },
            "the microphone to be listened to");
        return mic!;
    }

    /// <summary>A second of a tone, in pieces of 10 milliseconds, starting now.</summary>
    private void Hear(FakeAudioInput input, double seconds)
    {
        var start = _time.GetTimestamp();
        var stereo = Tone.Stereo(Rate, 440, 0.3, seconds);
        var chunk = Rate / 100;
        for (var from = 0; from < stereo.Length / 2; from += chunk)
        {
            var count = Math.Min(chunk, stereo.Length / 2 - from);
            input.Send(stereo.AsSpan(from * 2, count * 2).ToArray(), start + (long)from * 10_000_000 / Rate);
        }
    }

    /// <summary>A recording folder with files in it, last touched <paramref name="age"/> ago.</summary>
    private static string Leftover(string recordings, string name, TimeSpan age, params string[] files)
    {
        var folder = Path.Combine(recordings, name);
        Directory.CreateDirectory(folder);
        foreach (var file in files)
        {
            File.WriteAllText(Path.Combine(folder, file), "left behind");
        }

        Directory.SetLastWriteTimeUtc(folder, DateTime.UtcNow - age);
        return folder;
    }

    /// <summary>My recordings in which every copy waits until a test lets it finish, so the recorder can be looked at while a copy is being made.</summary>
    private sealed class SlowRecordingLibrary : IRecordingLibrary
    {
        private readonly SemaphoreSlim _finish = new(0);
        private int _started;

        /// <summary>What has been kept, once the copies have finished.</summary>
        public FakeRecordingLibrary Kept { get; } = new();

        /// <summary>How many copies have begun.</summary>
        public int Started => Volatile.Read(ref _started);

        /// <summary>Lets one of the copies that are waiting finish.</summary>
        public void LetOneFinish() => _finish.Release();

        public async Task<RecordingResult> AddAsync(string wavPath, string name)
        {
            Interlocked.Increment(ref _started);
            await _finish.WaitAsync();
            return await Kept.AddAsync(wavPath, name);
        }

        public event EventHandler? Changed
        {
            add => Kept.Changed += value;
            remove => Kept.Changed -= value;
        }

        public bool IsLoaded => Kept.IsLoaded;

        public int Count => Kept.Count;

        public IReadOnlyList<SavedRecording> List() => Kept.List();

        public Task PrepareAsync() => Kept.PrepareAsync();

        public Task<RecordingResult> RenameAsync(string id, string name) => Kept.RenameAsync(id, name);

        public Task<RecordingResult> DeleteAsync(string id) => Kept.DeleteAsync(id);

        public Task<RecordingResult> TrashAsync(string id) => Kept.TrashAsync(id);

        public Task<RecordingResult> RestoreAsync(SavedRecording recording) => Kept.RestoreAsync(recording);

        public Task DiscardTrashedAsync(string id) => Kept.DiscardTrashedAsync(id);

        public bool IsTrashed(string id) => Kept.IsTrashed(id);

        public Task<RecordingUse> OpenForUseAsync(string id) => Kept.OpenForUseAsync(id);

        public Task<RecordingAudio> ReadAudioAsync(string id) => Kept.ReadAudioAsync(id);

        public Task<ImportOutcome> ImportFilesAsync(IReadOnlyList<ImportCandidate> candidates) => Kept.ImportFilesAsync(candidates);
    }
}
