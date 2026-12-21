using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.Core.Audio;
using StreamStudio.Core.Common;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Engine;
using StreamStudio.Core.Tests.Recording;

namespace StreamStudio.Core.Tests.Sounds.Recorder;

/// <summary>
/// Bringing the sounds already on her soundboards into My recordings: soundboards saved by 0.13.0 are read as they are,
/// nothing on the soundboard or in the media folder is changed, and anything missing, damaged or untrustworthy is skipped.
/// </summary>
public sealed class SoundboardImporterTests : IDisposable
{
    private readonly LibraryRig _rig = new();
    private readonly CaptureLogger<SoundboardImporter> _log = new();

    public SoundboardImporterTests() => Directory.CreateDirectory(_rig.Paths.MediaDir);

    public void Dispose() => _rig.Dispose();

    private string MediaFile(string mediaId) => Path.Combine(_rig.Paths.MediaDir, mediaId);

    /// <summary>A file in the media folder, named the way the media library names its files.</summary>
    private string PlaceMedia(string extension, byte[] bytes)
    {
        var id = MediaIds.New(extension);
        File.WriteAllBytes(MediaFile(id), bytes);
        return id;
    }

    private SoundboardImporter Importer(IStudioStateProvider studio, IRecordingLibrary? library = null) =>
        new(studio, _rig.Paths, library ?? _rig.Library, _log);

    private static StudioState Board(params SoundItem[] sounds) =>
        new() { Soundboards = [new Soundboard { Id = "board", Name = "Board", Sounds = [.. sounds] }] };

    private static SoundItem Sound(string? mediaId, string name, string? original = null) =>
        new() { Name = name, MediaId = mediaId!, OriginalFileName = original };

    /// <summary>Every file in the media folder with when it was last changed and what is in it, so any change shows.</summary>
    private string MediaSnapshot()
    {
        var text = new StringBuilder();
        foreach (var folder in Directory.GetDirectories(_rig.Paths.MediaDir).Order(StringComparer.Ordinal))
        {
            text.AppendLine("folder " + Path.GetFileName(folder));
        }

        foreach (var file in Directory.GetFiles(_rig.Paths.MediaDir).Order(StringComparer.Ordinal))
        {
            text.AppendLine($"{Path.GetFileName(file)} {File.GetLastWriteTimeUtc(file).Ticks} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))}");
        }

        return text.ToString();
    }

    private string StudioSnapshot(IStudioStateProvider studio) =>
        Convert.ToBase64String(File.ReadAllBytes(_rig.Paths.StudioFile)) + Environment.NewLine +
        JsonSerializer.Serialize(studio.Current, StudioJson.File) + Environment.NewLine +
        MediaSnapshot();

    [Fact]
    public async Task Sounds_on_soundboards_saved_by_0_13_0_come_in_under_their_soundboard_names_and_nothing_is_changed()
    {
        var horn = PlaceMedia(".mp3", TestSounds.Mp3("horn"));
        var applause = PlaceMedia(".wav", TestSounds.Wav(0.5, 300));
        var drums = PlaceMedia(".ogg", TestSounds.Ogg("drums"));
        File.WriteAllText(_rig.Paths.StudioFile, $$"""
            {
              "schemaVersion": 1,
              "soundboards": [
                {
                  "id": "board-main",
                  "name": "Main board",
                  "sounds": [
                    { "id": "s1", "name": "Air horn", "emoji": null, "color": "#7C3AED", "mediaId": "{{horn}}", "originalFileName": "airhorn.mp3", "volume": 0.8, "hotkey": "Ctrl+Alt+Digit1" },
                    { "id": "s2", "name": "Applause", "color": "#10B981", "mediaId": "{{applause}}", "volume": 1 }
                  ]
                },
                {
                  "id": "board-raid",
                  "name": "Raid",
                  "sounds": [
                    { "id": "s3", "name": "Drum roll", "mediaId": "{{drums}}", "originalFileName": "drums.ogg" }
                  ]
                }
              ],
              "soundsOnStream": true,
              "masterVolume": 1
            }
            """);
        using var studio = new StudioService(_rig.Paths, _rig.Time, NullLogger<StudioService>.Instance);
        var before = StudioSnapshot(studio);
        var changes = LibraryRig.Watch(_rig.Library);

        var outcome = await Importer(studio).ImportAsync();

        Assert.Equal(new ImportOutcome(3, 3, 0, 0), outcome);
        Assert.Equal(new[] { "Air horn", "Applause", "Drum roll" }, LibraryRig.Names(_rig.Library));
        var list = _rig.Library.List();
        Assert.All(list, recording => Assert.Equal(RecordingSource.Soundboard, recording.Source));
        Assert.Equal(new[] { "mp3", "wav", "ogg" }, list.Select(r => r.Format).ToArray());
        Assert.Equal(new int?[] { null, 500, null }, list.Select(r => r.DurationMs).ToArray());
        Assert.Equal(File.ReadAllBytes(MediaFile(horn)), File.ReadAllBytes(_rig.Master(list[0])));
        Assert.Equal(File.ReadAllBytes(MediaFile(applause)), File.ReadAllBytes(_rig.Master(list[1])));
        Assert.Equal(File.ReadAllBytes(MediaFile(drums)), File.ReadAllBytes(_rig.Master(list[2])));
        Assert.Equal(1, changes.Count);
        Assert.Equal(before, StudioSnapshot(studio));
    }

    [Fact]
    public async Task Doing_it_again_adds_nothing_and_a_sound_added_since_comes_in_alone()
    {
        var horn = PlaceMedia(".mp3", TestSounds.Mp3("horn"));
        var state = Board(Sound(horn, "Air horn"));
        var importer = Importer(new FakeStudio(state));
        await importer.ImportAsync();
        var files = Directory.GetFiles(_rig.Folder).Order().ToArray();
        var changes = LibraryRig.Watch(_rig.Library);

        var again = await importer.ImportAsync();

        Assert.Equal(new ImportOutcome(1, 0, 1, 0), again);
        Assert.Equal(0, changes.Count);
        Assert.Equal(files, Directory.GetFiles(_rig.Folder).Order().ToArray());

        var clap = PlaceMedia(".wav", TestSounds.Wav(0.5, 600));
        state.Soundboards[0].Sounds.Add(Sound(clap, "Clap"));

        var third = await importer.ImportAsync();

        Assert.Equal(new ImportOutcome(2, 1, 1, 0), third);
        Assert.Equal(new[] { "Clap", "Air horn" }, LibraryRig.Names(_rig.Library));
    }

    [Fact]
    public async Task Trimmed_sounds_export_only_the_selection_and_keep_the_original_for_editing()
    {
        var bytes = TestSounds.Wav(2, 440);
        var media = PlaceMedia(".wav", bytes);
        var sound = Sound(media, "Trimmed");
        sound.Trim = new SoundTrim { StartSeconds = 0.5, EndSeconds = 1.25 };
        var state = Board(sound);
        var snapshot = SoundboardSoundFiles.Read(state, _rig.Paths.MediaDir);
        try
        {
            var file = Assert.Single(snapshot.Files);
            Assert.NotEqual(MediaFile(media), file.Path);
            Assert.True(StreamStudio.Core.Audio.WavFile.TryGetDuration(File.ReadAllBytes(file.Path), new FileInfo(file.Path).Length, out var duration));
            Assert.Equal(750, duration);
            Assert.Equal(bytes, File.ReadAllBytes(MediaFile(media)));
        }
        finally
        {
            if (snapshot.TemporaryDirectory is not null) Directory.Delete(snapshot.TemporaryDirectory, recursive: true);
        }

        var outcome = await Importer(new FakeStudio(state)).ImportAsync();
        Assert.Equal(new ImportOutcome(1, 1, 0, 0), outcome);
        Assert.Equal(750, Assert.Single(_rig.Library.List()).DurationMs);
        Assert.Equal(bytes, File.ReadAllBytes(MediaFile(media)));
        Assert.Equal(new ImportOutcome(1, 0, 1, 0), await Importer(new FakeStudio(state)).ImportAsync());
    }

    [Theory]
    [InlineData(0.25, 0.75)]
    [InlineData(0.25, null)]
    public void A_trimmed_wav_copies_only_the_selected_samples_and_has_the_exact_file_length(double start, double? end)
    {
        const int rate = 48000;
        const int frames = rate * 3 / 2;
        var wav = WavFile.Render(Tone.Stereo(rate, 440, 0.5, 1.5), 0, frames);
        var source = new byte[wav.Length + 12];
        wav.CopyTo(source, 0);
        Encoding.ASCII.GetBytes("JUNK").CopyTo(source, wav.Length);
        BinaryPrimitives.WriteInt32LittleEndian(source.AsSpan(wav.Length + 4), 4);
        BinaryPrimitives.WriteInt32LittleEndian(source.AsSpan(wav.Length + 8), 1234);
        BinaryPrimitives.WriteInt32LittleEndian(source.AsSpan(4), source.Length - 8);
        var media = PlaceMedia(".wav", source);
        var sound = Sound(media, "Trimmed");
        sound.Trim = new SoundTrim { StartSeconds = start, EndSeconds = end };

        var snapshot = SoundboardSoundFiles.Read(Board(sound), _rig.Paths.MediaDir, Path.Combine(_rig.Folder, "trims"), "not-used");
        var file = Assert.Single(snapshot.Files);
        var exported = File.ReadAllBytes(file.Path);
        var first = (int)(start * rate);
        var last = end is { } finish ? (int)(finish * rate) : frames;
        var length = (last - first) * 4;

        Assert.Equal(WavFile.SizeOf(last - first), new FileInfo(file.Path).Length);
        Assert.Equal(WavFile.SizeOf(last - first), exported.Length);
        Assert.Equal(exported.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(exported.AsSpan(4)));
        Assert.Equal(length, BinaryPrimitives.ReadInt32LittleEndian(exported.AsSpan(40)));
        Assert.Equal(source.AsSpan(WavFile.HeaderBytes + first * 4, length).ToArray(), exported.AsSpan(WavFile.HeaderBytes).ToArray());
        Assert.True(WavFile.TryGetFrames(exported, exported.Length, out var selectedFrames));
        Assert.Equal(last - first, selectedFrames);
        Assert.True(WavFile.TryGetDuration(exported, exported.Length, out var duration));
        Assert.Equal((last - first) * 1000 / rate, duration);
        Assert.Equal(source, File.ReadAllBytes(MediaFile(media)));
    }

    [Fact]
    public void An_odd_sized_wav_selection_has_one_padding_byte_and_no_unselected_samples()
    {
        var source = WavFile.Render(Tone.Silence(2), 0, 2);
        BinaryPrimitives.WriteInt16LittleEndian(source.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(source.AsSpan(24), 8);
        BinaryPrimitives.WriteInt32LittleEndian(source.AsSpan(28), 8);
        BinaryPrimitives.WriteInt16LittleEndian(source.AsSpan(32), 1);
        BinaryPrimitives.WriteInt16LittleEndian(source.AsSpan(34), 8);
        for (var i = 0; i < 8; i++) source[WavFile.HeaderBytes + i] = (byte)(i + 1);
        var media = PlaceMedia(".wav", source);
        var sound = Sound(media, "Mono");
        sound.Trim = new SoundTrim { StartSeconds = 0.25, EndSeconds = 0.625 };

        var snapshot = SoundboardSoundFiles.Read(Board(sound), _rig.Paths.MediaDir, Path.Combine(_rig.Folder, "trims"), null);
        var file = Assert.Single(snapshot.Files);
        var exported = File.ReadAllBytes(file.Path);

        Assert.Equal(WavFile.HeaderBytes + 4, new FileInfo(file.Path).Length);
        Assert.Equal(exported.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(exported.AsSpan(4)));
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(exported.AsSpan(40)));
        Assert.Equal(new byte[] { 3, 4, 5, 0 }, exported.AsSpan(WavFile.HeaderBytes).ToArray());
        Assert.True(WavFile.TryGetDuration(exported, exported.Length, out var duration));
        Assert.Equal(375, duration);
    }

    [Fact]
    public async Task Sounds_already_brought_in_are_still_recognised_after_the_app_is_opened_again()
    {
        var horn = PlaceMedia(".mp3", TestSounds.Mp3("horn"));
        var studio = new FakeStudio(Board(Sound(horn, "Air horn")));
        await Importer(studio).ImportAsync();
        var reopened = await _rig.RestartAsync();

        var outcome = await Importer(studio, reopened).ImportAsync();

        Assert.Equal(new ImportOutcome(1, 0, 1, 0), outcome);
        Assert.Equal(1, reopened.Count);
    }

    [Fact]
    public async Task A_sound_a_recording_made_with_0_13_0_is_brought_in_like_any_other()
    {
        var recorded = PlaceMedia(".wav", TestSounds.Wav(0.5, 440));
        var state = Board(Sound(recorded, "Boss pull", "Boss pull.wav"));

        var outcome = await Importer(new FakeStudio(state)).ImportAsync();

        Assert.Equal(new ImportOutcome(1, 1, 0, 0), outcome);
        var recording = Assert.Single(_rig.Library.List());
        Assert.Equal("Boss pull", recording.Name);
        Assert.Equal("wav", recording.Format);
        Assert.Equal(500, recording.DurationMs);
    }

    [Fact]
    public async Task One_sound_on_two_buttons_or_in_two_files_is_brought_in_once()
    {
        var bytes = TestSounds.Mp3("same");
        var one = PlaceMedia(".mp3", bytes);
        var two = PlaceMedia(".mp3", bytes);
        var state = Board(Sound(one, "First"), Sound(two, "Second"), Sound(one, "Third"));

        var outcome = await Importer(new FakeStudio(state)).ImportAsync();

        Assert.Equal(new ImportOutcome(3, 1, 2, 0), outcome);
        Assert.Equal(new[] { "First" }, LibraryRig.Names(_rig.Library));
    }

    [Fact]
    public async Task A_sound_is_called_what_it_is_called_on_the_soundboard_or_else_what_its_file_was_called()
    {
        var media = PlaceMedia(".mp3", TestSounds.Mp3("a"));
        var library = new FakeRecordingLibrary();
        var state = Board(
            Sound(media, "Air horn", "ignored.mp3"),
            Sound(media, "", "my_air-horn.mp3"),
            Sound(media, "   ", @"C:\Users\her\Stuff\Big Cheer.wav"),
            Sound(media, "", null),
            Sound(media, "  ", "  "));

        await Importer(new FakeStudio(state), library).ImportAsync();

        var candidates = Assert.Single(library.Imports);
        Assert.Equal(
            new[] { "Air horn", "my_air-horn", "Big Cheer", "Soundboard sound", "Soundboard sound" },
            candidates.Select(c => c.Name).ToArray());
        Assert.All(candidates, candidate => Assert.Equal(Path.GetFullPath(MediaFile(media)), candidate.Path));
    }

    [Fact]
    public async Task Sounds_that_cannot_be_found_or_are_not_what_they_say_are_skipped_and_counted()
    {
        var good = PlaceMedia(".mp3", TestSounds.Mp3("good"));
        var picture = PlaceMedia(".png", TestSounds.Png());
        var folder = MediaIds.New(".mp3");
        Directory.CreateDirectory(MediaFile(folder));
        var outside = _rig.Source("outside.mp3", TestSounds.Mp3("outside"));
        var outsideBytes = File.ReadAllBytes(outside);
        var state = Board(
            Sound(good, "Good"),
            Sound(MediaIds.New(".mp3"), "Missing"),
            Sound(picture, "Picture"),
            Sound(folder, "Folder"),
            Sound("", "Blank"),
            Sound(null, "Nothing"),
            Sound(@"..\outside.mp3", "Up one"),
            Sound("../outside.mp3", "Up one slash"),
            Sound(@"..\..\..\" + good, "Far up"),
            Sound(outside, "Full path"),
            Sound(good + "\n", "Newline"),
            Sound(good.ToUpperInvariant(), "Upper case"),
            Sound(good[..32] + ".exe", "Program"));
        state.Soundboards[0].Sounds.Add(null!);
        state.Soundboards.Add(null!);
        state.Soundboards.Add(new Soundboard { Id = "no-sounds", Name = "No sounds", Sounds = null! });
        var before = MediaSnapshot();

        var outcome = await Importer(new FakeStudio(state)).ImportAsync();

        Assert.Equal(new ImportOutcome(14, 1, 0, 13), outcome);
        Assert.Equal(new[] { "Good" }, LibraryRig.Names(_rig.Library));
        Assert.Equal(outsideBytes, File.ReadAllBytes(outside));
        Assert.Equal(before, MediaSnapshot());
    }

    [Fact]
    public async Task A_sound_file_that_is_empty_damaged_or_in_use_is_skipped_and_counted_and_left_as_it_is()
    {
        var good = PlaceMedia(".mp3", TestSounds.Mp3("good"));
        var empty = PlaceMedia(".wav", []);
        var words = PlaceMedia(".mp3", TestSounds.Words());
        var busy = PlaceMedia(".ogg", TestSounds.Ogg("busy"));
        var state = Board(Sound(good, "Good"), Sound(empty, "Empty"), Sound(words, "Words"), Sound(busy, "Busy"));
        var before = MediaSnapshot();

        ImportOutcome outcome;
        using (new FileStream(MediaFile(busy), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            outcome = await Importer(new FakeStudio(state)).ImportAsync();
        }

        Assert.Equal(new ImportOutcome(4, 1, 0, 3), outcome);
        Assert.Equal(new[] { "Good" }, LibraryRig.Names(_rig.Library));
        Assert.Equal(before, MediaSnapshot());
    }

    [Fact]
    public async Task A_link_in_the_media_folder_is_not_followed()
    {
        var outside = _rig.Source("outside.mp3", TestSounds.Mp3("outside"));
        var link = MediaIds.New(".mp3");
        try
        {
            File.CreateSymbolicLink(MediaFile(link), outside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("This PC doesn't let tests make links.");
        }

        var outcome = await Importer(new FakeStudio(Board(Sound(link, "Linked")))).ImportAsync();

        Assert.Equal(new ImportOutcome(1, 0, 0, 1), outcome);
        Assert.Equal(0, _rig.Library.Count);
    }

    [Fact]
    public async Task Soundboards_with_no_sounds_give_nothing_to_bring_in()
    {
        var library = new FakeRecordingLibrary();
        var states = new[]
        {
            new StudioState { Soundboards = [] },
            new StudioState { Soundboards = [new Soundboard { Sounds = [] }] },
            new StudioState { Soundboards = null! },
            new StudioState { Soundboards = [null!, new Soundboard { Sounds = null! }] },
        };

        foreach (var state in states)
        {
            Assert.Equal(new ImportOutcome(0, 0, 0, 0), await Importer(new FakeStudio(state), library).ImportAsync());
        }

        Assert.Empty(library.Imports);
    }

    [Fact]
    public async Task When_none_of_the_sounds_can_be_found_the_library_is_not_asked_and_they_are_all_counted()
    {
        var library = new FakeRecordingLibrary();
        var state = Board(Sound(MediaIds.New(".mp3"), "Gone"), Sound("", "Blank"), Sound(MediaIds.New(".png"), "Picture"));

        var outcome = await Importer(new FakeStudio(state), library).ImportAsync();

        Assert.Equal(new ImportOutcome(3, 0, 0, 3), outcome);
        Assert.Empty(library.Imports);
    }

    [Fact]
    public async Task A_sound_taken_off_the_soundboard_later_is_still_in_my_recordings_and_can_still_be_used()
    {
        var horn = PlaceMedia(".mp3", TestSounds.Mp3("horn"));
        var state = Board(Sound(horn, "Air horn"));
        await Importer(new FakeStudio(state)).ImportAsync();

        state.Soundboards[0].Sounds.Clear();
        File.Delete(MediaFile(horn));
        var recording = Assert.Single(_rig.Library.List());
        var use = await _rig.Library.OpenForUseAsync(recording.Id);

        Assert.True(use.Sound is not null, "The sound should still be there to use.");
        try
        {
            Assert.Equal(TestSounds.Mp3("horn"), File.ReadAllBytes(use.Sound.FilePath));
            Assert.Equal("Air horn.mp3", Path.GetFileName(use.Sound.FilePath));
        }
        finally
        {
            use.Sound.Discard();
        }
    }

    [Fact]
    public async Task What_the_library_says_is_passed_on_and_sounds_that_were_not_found_count_as_skipped()
    {
        var media = PlaceMedia(".mp3", TestSounds.Mp3("a"));
        var library = new FakeRecordingLibrary { ImportResult = new ImportOutcome(2, 0, 0, 2, RecordingProblem.CouldNotAccess) };
        var state = Board(Sound(media, "One"), Sound(media, "Two"), Sound(MediaIds.New(".mp3"), "Gone"));

        var outcome = await Importer(new FakeStudio(state), library).ImportAsync();

        Assert.Equal(new ImportOutcome(3, 0, 0, 3, RecordingProblem.CouldNotAccess), outcome);
    }

    [Fact]
    public async Task It_never_throws_whatever_goes_wrong_and_says_nothing_about_the_sounds()
    {
        var media = PlaceMedia(".mp3", TestSounds.Mp3("a"));
        var state = Board(Sound(media, "Secret sound name"));
        var failingLibrary = new FakeRecordingLibrary { ImportThrows = new InvalidOperationException("Secret sound name") };

        var libraryFailed = await Importer(new FakeStudio(state), failingLibrary).ImportAsync();
        var studioFailed = await Importer(new FakeStudio(() => throw new InvalidOperationException("Secret sound name"))).ImportAsync();

        Assert.Equal(RecordingProblem.CouldNotAccess, libraryFailed.Problem);
        Assert.Equal(0, libraryFailed.Added);
        Assert.Equal(RecordingProblem.CouldNotAccess, studioFailed.Problem);
        Assert.Equal(0, studioFailed.Added);
        Assert.Contains("didn't expect", _log.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", _log.AllText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task What_is_logged_is_only_how_many_and_never_a_name()
    {
        var media = PlaceMedia(".mp3", TestSounds.Mp3("a"));
        var state = Board(
            Sound(media, "Secret sound name", "secret original.mp3"),
            Sound(MediaIds.New(".mp3"), "Secret missing one"));

        await Importer(new FakeStudio(state)).ImportAsync();
        await Importer(new FakeStudio(state)).ImportAsync();

        Assert.Contains("2 found", _log.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", _log.AllText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", _rig.Log.AllText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_importer_is_only_given_a_read_only_view_of_the_soundboard()
    {
        var parameters = typeof(SoundboardImporter).GetConstructors().Single().GetParameters();

        Assert.Contains(parameters, parameter => parameter.ParameterType == typeof(IStudioStateProvider));
        Assert.DoesNotContain(parameters, parameter => typeof(IStudioService).IsAssignableFrom(parameter.ParameterType));
    }

    [Fact]
    public void The_importer_needs_everything_it_is_given()
    {
        var studio = new FakeStudio(new StudioState());

        Assert.Throws<ArgumentNullException>(() => new SoundboardImporter(null!, _rig.Paths, _rig.Library, _log));
        Assert.Throws<ArgumentNullException>(() => new SoundboardImporter(studio, null!, _rig.Library, _log));
        Assert.Throws<ArgumentNullException>(() => new SoundboardImporter(studio, _rig.Paths, null!, _log));
        Assert.Throws<ArgumentNullException>(() => new SoundboardImporter(studio, _rig.Paths, _rig.Library, null!));
    }

    private sealed class FakeStudio(Func<StudioState> current) : IStudioStateProvider
    {
        public FakeStudio(StudioState state)
            : this(() => state)
        {
        }

        public StudioState Current => current();

        public event EventHandler<StudioChangedEventArgs>? Changed
        {
            add { }
            remove { }
        }

        event EventHandler? INotifyChanged.Changed
        {
            add { }
            remove { }
        }
    }
}
