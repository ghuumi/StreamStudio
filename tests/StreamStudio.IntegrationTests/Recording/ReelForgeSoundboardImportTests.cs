using System.IO.Compression;
using System.Text;
using System.Text.Json;
using StreamStudio.App.Recording;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Audio;

namespace StreamStudio.IntegrationTests.Recording;

public sealed class ReelForgeSoundboardImportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-reelforge-sounds-" + Guid.NewGuid().ToString("N"));

    public ReelForgeSoundboardImportTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Portable_Soundboard_backup_adds_its_unique_sounds_and_skips_missing_files()
    {
        var backup = Path.Combine(_root, "Soundboard backup.zip");
        var bell = new byte[] { 1, 2, 3, 4 };
        var music = new byte[] { 5, 6, 7, 8 };
        WriteZip(
            backup,
            ("phone-export/boards.json", Json(version: 1,
            [
                Sound("Door / bell", "sounds/doorbell.wav"),
                Sound("Theme", "sounds/theme.m4a"),
                Sound("Door bell again", "sounds/doorbell.wav"),
                Sound("Missing", "sounds/missing.ogg"),
            ])),
            ("phone-export/sounds/doorbell.wav", bell),
            ("phone-export/sounds/theme.m4a", music));
        var output = Path.Combine(_root, "extracted");

        var batch = await ReelForgeSoundboardImport.FromBackupAsync(backup, output);

        Assert.Equal(1, batch.Skipped);
        Assert.Equal(new[] { "Door bell", "Theme" }, batch.Sounds.Select(sound => sound.Name).ToArray());
        Assert.All(batch.Sounds, sound => Assert.StartsWith(output, sound.Path, StringComparison.Ordinal));
        Assert.Equal(bell, File.ReadAllBytes(batch.Sounds[0].Path));
        Assert.Equal(music, File.ReadAllBytes(batch.Sounds[1].Path));
        Assert.Equal(".wav", Path.GetExtension(batch.Sounds[0].Path));
        Assert.Equal(".m4a", Path.GetExtension(batch.Sounds[1].Path));
    }

    [Fact]
    public void Stream_Studio_sounds_are_read_only_and_repeated_media_is_added_once()
    {
        var media = Path.Combine(_root, "media");
        Directory.CreateDirectory(media);
        var id = MediaIds.New(".ogg");
        var path = Path.Combine(media, id);
        File.WriteAllBytes(path, [9, 10, 11]);
        var state = new StudioState
        {
            Soundboards =
            [
                new Soundboard
                {
                    Name = "Main",
                    Sounds =
                    [
                        new SoundItem { Name = "Raid / horn", MediaId = id },
                        new SoundItem { Name = "Other button", MediaId = id },
                        new SoundItem { Name = "Gone", MediaId = MediaIds.New(".mp3") },
                    ],
                },
            ],
        };

        var batch = ReelForgeSoundboardImport.FromStreamStudio(state, media);

        Assert.Equal(1, batch.Skipped);
        var sound = Assert.Single(batch.Sounds);
        Assert.Equal("Raid horn", sound.Name);
        Assert.Equal(Path.GetFullPath(path), sound.Path);
        Assert.Equal([9, 10, 11], File.ReadAllBytes(path));
    }

    [Fact]
    public void Stream_Studio_trimmed_copies_are_distinct_from_the_original_and_each_other()
    {
        var media = Path.Combine(_root, "media");
        Directory.CreateDirectory(media);
        var id = MediaIds.New(".wav");
        var path = Path.Combine(media, id);
        File.WriteAllBytes(path, WavFile.Render(new float[48000 * 2 * 2], 0, 48000 * 2));
        var state = new StudioState { Soundboards = [new Soundboard { Sounds =
        [
            new SoundItem { Name = "Whole", MediaId = id },
            new SoundItem { Name = "Part", MediaId = id, Trim = new SoundTrim { StartSeconds = 0.5, EndSeconds = 1 } },
            new SoundItem { Name = "Later", MediaId = id, Trim = new SoundTrim { StartSeconds = 1, EndSeconds = 1.5 } },
        ] }] };
        var output = Path.Combine(_root, "trimmed");

        var batch = ReelForgeSoundboardImport.FromStreamStudio(state, media, output);

        Assert.Equal(0, batch.Skipped);
        Assert.Equal(3, batch.Sounds.Count);
        Assert.Equal(path, batch.Sounds[0].Path);
        Assert.NotEqual(path, batch.Sounds[1].Path);
        Assert.NotEqual(batch.Sounds[1].Path, batch.Sounds[2].Path);
        Assert.Equal(500, WavDuration(batch.Sounds[1].Path));
        Assert.Equal(500, WavDuration(batch.Sounds[2].Path));
        Assert.Equal(2000, WavDuration(path));
        Assert.Equal(output, batch.TemporaryDirectory);
    }

    private static int WavDuration(string path)
    {
        var bytes = File.ReadAllBytes(path);
        Assert.True(WavFile.TryGetDuration(bytes, bytes.Length, out var duration));
        return duration;
    }

    [Fact]
    public async Task Unsafe_backup_references_are_never_extracted()
    {
        var backup = Path.Combine(_root, "unsafe.zip");
        WriteZip(
            backup,
            ("boards.json", Json(version: 1,
            [
                Sound("Outside", "../outside.wav"),
                Sound("Not a sound", "sounds/picture.png"),
            ])),
            ("outside.wav", [1, 2, 3]),
            ("sounds/picture.png", [4, 5, 6]));
        var output = Path.Combine(_root, "extracted");

        var batch = await ReelForgeSoundboardImport.FromBackupAsync(backup, output);

        Assert.Empty(batch.Sounds);
        Assert.Equal(2, batch.Skipped);
        Assert.Empty(Directory.GetFiles(output));
    }

    [Fact]
    public async Task A_newer_backup_is_rejected_instead_of_guessing_its_shape()
    {
        var backup = Path.Combine(_root, "future.zip");
        WriteZip(backup, ("boards.json", Json(version: 2, [])));

        var error = await Assert.ThrowsAsync<ReelForgeSoundboardProblem>(
            () => ReelForgeSoundboardImport.FromBackupAsync(backup, Path.Combine(_root, "future")));

        Assert.Contains("newer app", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_non_backup_zip_has_a_plain_recovery_message()
    {
        var backup = Path.Combine(_root, "other.zip");
        WriteZip(backup, ("readme.txt", Encoding.UTF8.GetBytes("not a soundboard")));

        var error = await Assert.ThrowsAsync<ReelForgeSoundboardProblem>(
            () => ReelForgeSoundboardImport.FromBackupAsync(backup, Path.Combine(_root, "other")));

        Assert.Contains("Soundboard app", error.Message, StringComparison.Ordinal);
    }

    private static object Sound(string name, string file) => new { name, file };

    private static byte[] Json(int version, object[] sounds) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            format = "soundboard-backup",
            version,
            boards = new[] { new { id = "board", name = "Board", sounds } },
        }));

    private static void WriteZip(string path, params (string Name, byte[] Bytes)[] files)
    {
        using var output = File.Create(path);
        using var archive = new ZipArchive(output, ZipArchiveMode.Create);
        foreach (var (name, bytes) in files)
        {
            var entry = archive.CreateEntry(name);
            using var input = entry.Open();
            input.Write(bytes);
        }
    }
}
