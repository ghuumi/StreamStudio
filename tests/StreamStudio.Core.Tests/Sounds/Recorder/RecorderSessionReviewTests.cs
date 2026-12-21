using System.Text;
using StreamStudio.Core.Audio;
using StreamStudio.Core.Presentation.Recording;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Tests.Recording;

namespace StreamStudio.Core.Tests.Sounds.Recorder;

/// <summary>What she can do with a recording once it's made: trim it, listen, name it, save it, record again or throw it away.</summary>
public sealed class RecorderSessionReviewTests
{
    [Fact]
    public async Task The_quiet_at_each_end_is_cut_off_to_start_with()
    {
        using var rig = new SessionRig();
        await rig.Session.StartAsync();
        rig.Record();

        rig.Play(rig.Mic, 440, 0.3, 1, at: 1);
        rig.Time.Advance(TimeSpan.FromSeconds(3));
        rig.Session.Stop();

        Assert.Equal(3000, rig.View.LengthMs);
        Assert.InRange(rig.View.StartMs, 900, 940);
        Assert.InRange(rig.View.EndMs, 2180, 2230);
        Assert.Equal(RecorderPresenter.Trimmed, rig.View.Message);
        Assert.False(rig.View.MessageIsProblem);
        Assert.Equal("Keeping 1.2 of 3.0 seconds", rig.View.SelectionText);
    }

    [Fact]
    public async Task Moving_a_handle_drops_the_hint_about_trimming()
    {
        using var rig = new SessionRig();
        await rig.Session.StartAsync();
        rig.Record();
        rig.Play(rig.Mic, 440, 0.3, 1, at: 1);
        rig.Time.Advance(TimeSpan.FromSeconds(3));
        rig.Session.Stop();
        Assert.Equal(RecorderPresenter.Trimmed, rig.View.Message);

        rig.Session.SetStart(rig.View.StartMs + 100);

        Assert.Null(rig.View.Message);
    }

    [Fact]
    public async Task A_recording_with_sound_all_the_way_is_kept_whole()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(2);

        Assert.Equal(0, rig.View.StartMs);
        Assert.Equal(2000, rig.View.EndMs);
        Assert.Null(rig.View.Message);
        Assert.Equal("Keeping 2.0 of 2.0 seconds", rig.View.SelectionText);
        Assert.Equal("0:00.0", rig.View.StartText);
        Assert.Equal("0:02.0", rig.View.EndText);
    }

    [Fact]
    public async Task The_start_and_end_cannot_cross_each_other_or_leave_the_recording()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(3);
        rig.KeepAll();
        Assert.Equal(0, rig.View.StartMs);
        Assert.Equal(3000, rig.View.EndMs);

        rig.Session.SetStart(5000);

        Assert.Equal(2900, rig.View.StartMs);
        Assert.Equal(3000, rig.View.EndMs);

        rig.Session.SetStart(-50);

        Assert.Equal(0, rig.View.StartMs);

        rig.Session.SetEnd(0);

        Assert.Equal(100, rig.View.EndMs);

        rig.Session.SetEnd(999999);

        Assert.Equal(rig.View.LengthMs, rig.View.EndMs);

        rig.Session.SetEnd(1500);
        rig.Session.SetStart(700);

        Assert.Equal(1500, rig.View.EndMs);
        Assert.Equal(700, rig.View.StartMs);
    }

    [Fact]
    public async Task A_selection_shorter_than_a_tenth_of_a_second_cannot_be_saved_but_a_tenth_can()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(3);
        rig.KeepAll();

        rig.Session.SetEnd(0);

        Assert.Equal(100, rig.View.EndMs - rig.View.StartMs);
        Assert.True(rig.View.CanSave);
    }

    [Fact]
    public async Task The_preview_is_the_part_she_keeps_as_a_WAV_file()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(3);
        rig.KeepAll();
        rig.Session.SetStart(500);
        rig.Session.SetEnd(2500);

        var wav = rig.Session.RenderPreview()!;

        Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal(WavFile.SizeOf((rig.View.EndMs - rig.View.StartMs) * 48), (long)wav.Length);
    }

    [Fact]
    public async Task A_trimmed_capture_keeps_the_full_original_for_later_soundboard_edits()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(3);
        rig.KeepAll();
        rig.Session.SetStart(500);
        rig.Session.SetEnd(2000);
        await rig.Session.SaveAsync();
        var sound = (await rig.Session.Completion)!;

        Assert.NotNull(sound.OriginalFilePath);
        Assert.Equal(.5, sound.Trim!.StartSeconds);
        Assert.Equal(2, sound.Trim.EndSeconds);
        Assert.True(WavFile.TryGetFrames(await File.ReadAllBytesAsync(sound.OriginalFilePath), new FileInfo(sound.OriginalFilePath).Length, out var frames));
        Assert.Equal(3 * 48000, frames);
        Assert.Equal(WavFile.SizeOf(1500 * 48), new FileInfo(sound.FilePath).Length);

        sound.Discard();
        Assert.False(File.Exists(sound.OriginalFilePath));
    }

    [Fact]
    public async Task A_loud_discarded_section_does_not_make_the_original_quieter_than_the_preview_or_selected_file()
    {
        using var rig = new SessionRig();
        await rig.Session.StartAsync();
        rig.Record();
        rig.Feed(rig.Mic, Tone.Constant(2f, SessionRig.Rate), 0);
        rig.Feed(rig.Mic, Tone.Constant(0.5f, SessionRig.Rate), 1);
        rig.Time.Advance(TimeSpan.FromSeconds(3));
        rig.Session.Stop();
        rig.KeepAll();
        rig.Session.SetStart(1000);
        rig.Session.SetEnd(2000);

        var preview = rig.Session.RenderPreview()!;
        var expected = (short)MathF.Round(0.5f * WavFile.Ceiling / 2f * 32767f);
        Assert.Equal(expected, Tone.Sample(preview, 500, 0));
        Assert.Equal(expected, Tone.Sample(preview, 500, 1));

        rig.Session.SetEnd(3000);
        rig.Session.SetStart(0);
        rig.Session.SetEnd(1000);
        Assert.Equal((short)MathF.Round(WavFile.Ceiling * 32767f), Tone.Sample(rig.Session.RenderPreview()!, 500, 0));
        rig.Session.SetEnd(2000);
        rig.Session.SetStart(1000);
        Assert.Equal(preview, rig.Session.RenderPreview());

        await rig.Session.SaveAsync();
        var sound = (await rig.Session.Completion)!;
        var original = await File.ReadAllBytesAsync(sound.OriginalFilePath!);
        var playback = SoundTrimRenderer.Render(sound.OriginalFilePath!, sound.Trim!, Path.Combine(rig.Folder, "trims"), null);
        var exported = await File.ReadAllBytesAsync(playback!);

        Assert.Equal(preview, await File.ReadAllBytesAsync(sound.FilePath));
        Assert.Equal(expected, Tone.Sample(original, SessionRig.Rate + 500, 0));
        Assert.Equal(expected, Tone.Sample(original, SessionRig.Rate + 500, 1));
        Assert.Equal(expected, Tone.Sample(exported, 500, 0));
        Assert.Equal(expected, Tone.Sample(exported, 500, 1));
        Assert.Equal((short)MathF.Round(WavFile.Ceiling * 32767f), Tone.Sample(original, 500, 0));
    }

    [Fact]
    public async Task The_recording_has_a_picture_to_trim_by()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(2);

        Assert.Equal(Waveform.Bars, rig.View.Waveform.Length);
        Assert.True(rig.View.WaveformVersion > 0);
        Assert.Contains(rig.View.Waveform, bar => bar > 0.1f);
    }

    [Fact]
    public async Task The_name_is_limited_and_never_cuts_a_character_in_half()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(2);

        rig.Session.SetName(new string('a', 500));

        Assert.Equal(200, rig.View.Name.Length);

        rig.Session.SetName(new string('a', 199) + "😀");

        Assert.Equal(new string('a', 199), rig.View.Name);

        rig.Session.SetName(null);

        Assert.Equal(string.Empty, rig.View.Name);
    }

    [Fact]
    public async Task The_name_can_only_be_set_once_there_is_a_recording()
    {
        using var rig = new SessionRig();
        await rig.Session.StartAsync();

        rig.Session.SetName("Too early");

        Assert.Equal("My recording", rig.View.Name);
    }

    [Fact]
    public async Task Saving_writes_the_sound_to_a_folder_of_its_own()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(2);
        rig.Session.SetName("Airhorn");
        var preview = rig.Session.RenderPreview()!;

        await rig.Session.SaveAsync();
        var sound = await rig.Session.Completion;

        Assert.NotNull(sound);
        Assert.Equal(RecorderPhase.Done, rig.Session.Phase);
        Assert.Equal("Airhorn", sound.Name);
        Assert.Equal("Airhorn.wav", Path.GetFileName(sound.FilePath));
        var folder = Path.GetDirectoryName(sound.FilePath)!;
        Assert.Equal(rig.Folder, Path.GetDirectoryName(folder));
        Assert.True(SoundRecorder.IsRecordingFolderName(Path.GetFileName(folder)));
        Assert.Equal(preview, await File.ReadAllBytesAsync(sound.FilePath));
        Assert.True(rig.Session.RequestClose());

        sound.Discard();

        Assert.False(File.Exists(sound.FilePath));
        Assert.False(Directory.Exists(folder));
        Assert.True(Directory.Exists(rig.Folder));
    }

    [Fact]
    public async Task A_sound_without_a_name_is_called_my_recording()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(2);
        rig.Session.SetName("   ");

        await rig.Session.SaveAsync();
        var sound = await rig.Session.Completion;

        Assert.Equal("My recording", sound!.Name);
        Assert.Equal("My recording.wav", Path.GetFileName(sound.FilePath));
        sound.Discard();
    }

    [Fact]
    public async Task A_name_with_characters_Windows_does_not_allow_in_file_names_is_made_safe()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(2);
        rig.Session.SetName("a/b:c");

        await rig.Session.SaveAsync();
        var sound = await rig.Session.Completion;

        Assert.Equal("a b c", sound!.Name);
        Assert.Equal("a b c.wav", Path.GetFileName(sound.FilePath));
        sound.Discard();
    }

    [Fact]
    public async Task Saving_does_nothing_before_there_is_something_to_save()
    {
        using var rig = new SessionRig();
        await rig.Session.StartAsync();

        await rig.Session.SaveAsync();

        Assert.Equal(RecorderPhase.Ready, rig.Session.Phase);
        Assert.False(Directory.Exists(rig.Folder));
    }

    [Fact]
    public async Task When_saving_fails_she_is_back_at_the_recording_with_a_message()
    {
        var blocker = Path.Combine(Path.GetTempPath(), "ss-recorder-blocker-" + Guid.NewGuid().ToString("N"));
        await File.WriteAllTextAsync(blocker, "this is a file, not a folder");
        try
        {
            using var rig = new SessionRig(folder: Path.Combine(blocker, "recordings"));
            await rig.RecordToneAsync(2);

            await rig.Session.SaveAsync();

            Assert.Equal(RecorderPhase.Review, rig.Session.Phase);
            Assert.Equal(RecorderPresenter.SaveFailed, rig.View.Message);
            Assert.True(rig.View.MessageIsProblem);
            Assert.True(rig.View.CanSave);
            Assert.False(rig.Session.Completion.IsCompleted);
        }
        finally
        {
            File.Delete(blocker);
        }
    }

    [Fact]
    public async Task Closing_while_saving_waits_for_the_save_and_throws_the_file_away()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var rig = new SessionRig(beforeWrite: () =>
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(5));
        });
        await rig.RecordToneAsync(2);

        var save = rig.Session.SaveAsync();
        Assert.True(entered.Wait(TimeSpan.FromSeconds(5)));

        Assert.Equal(RecorderPhase.Saving, rig.Session.Phase);
        Assert.False(rig.View.CanSave);
        Assert.False(rig.Session.RequestClose());

        rig.Session.Cancel();

        Assert.Equal(RecorderPhase.Saving, rig.Session.Phase);
        Assert.False(rig.Session.Completion.IsCompleted);

        release.Set();
        await save;

        Assert.Null(await rig.Session.Completion);
        Assert.Equal(RecorderPhase.Done, rig.Session.Phase);
        Assert.Empty(Directory.GetFileSystemEntries(rig.Folder));
    }

    [Fact]
    public async Task The_recorder_closes_at_once_when_nothing_was_recorded()
    {
        using var rig = new SessionRig();
        await rig.Session.StartAsync();
        var mic = rig.Mic;

        Assert.True(rig.Session.RequestClose());

        Assert.True(mic.IsDisposed);
        Assert.Equal(RecorderPhase.Done, rig.Session.Phase);
        Assert.Null(await rig.Session.Completion);
        Assert.True(rig.Session.RequestClose());
    }

    [Fact]
    public async Task Closing_during_a_recording_of_a_second_or_more_asks_first()
    {
        using var rig = new SessionRig();
        await rig.Session.StartAsync();
        rig.Record();
        rig.Time.Advance(TimeSpan.FromSeconds(1));

        Assert.False(rig.Session.RequestClose());

        Assert.True(rig.View.Confirming);
        Assert.Equal("Keep recording", rig.View.KeepLabel);
        Assert.Equal(RecorderPhase.Recording, rig.Session.Phase);
        Assert.False(rig.Session.RequestClose());
        Assert.Equal(RecorderPhase.Recording, rig.Session.Phase);

        rig.Session.KeepRecording();

        Assert.False(rig.View.Confirming);
        Assert.Equal(RecorderPhase.Recording, rig.Session.Phase);
        Assert.False(rig.Session.RequestClose());

        await rig.Session.ConfirmDiscardAsync();

        Assert.Equal(RecorderPhase.Done, rig.Session.Phase);
        Assert.Null(await rig.Session.Completion);
    }

    [Fact]
    public async Task Closing_during_a_short_recording_closes_at_once()
    {
        using var rig = new SessionRig();
        await rig.Session.StartAsync();
        rig.Record();
        rig.Time.Advance(TimeSpan.FromMilliseconds(500));

        Assert.True(rig.Session.RequestClose());

        Assert.Equal(RecorderPhase.Done, rig.Session.Phase);
    }

    [Fact]
    public async Task Closing_with_a_recording_of_a_second_or_more_asks_first()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(2);

        Assert.False(rig.Session.RequestClose());

        Assert.True(rig.View.Confirming);
        Assert.Equal("Keep it", rig.View.KeepLabel);
        Assert.Equal(RecorderPhase.Review, rig.Session.Phase);

        rig.Session.KeepRecording();

        Assert.False(rig.View.Confirming);
        Assert.True(rig.View.CanSave);
        Assert.False(rig.Session.RequestClose());

        await rig.Session.ConfirmDiscardAsync();

        Assert.Equal(RecorderPhase.Done, rig.Session.Phase);
        Assert.Null(await rig.Session.Completion);
    }

    [Fact]
    public async Task Closing_with_a_short_recording_or_one_of_silence_closes_at_once()
    {
        using var shortOne = new SessionRig();
        await shortOne.RecordToneAsync(0.5);

        Assert.True(shortOne.Session.RequestClose());

        using var silent = new SessionRig();
        await silent.Session.StartAsync();
        silent.Record();
        silent.Time.Advance(TimeSpan.FromSeconds(3));
        silent.Session.Stop();

        Assert.True(silent.Session.RequestClose());
    }

    [Fact]
    public async Task Recording_again_asks_first_and_then_starts_over()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(2);
        rig.Session.SetName("Old name");
        var picture = rig.View.WaveformVersion;

        await rig.Session.RecordAgainAsync();

        Assert.True(rig.View.Confirming);
        Assert.Equal(RecorderPhase.Review, rig.Session.Phase);

        await rig.Session.ConfirmDiscardAsync();

        Assert.Equal(RecorderPhase.Ready, rig.Session.Phase);
        Assert.Equal(2, rig.Factory.Opened(RecorderSource.Microphone));
        Assert.Equal(2, rig.Factory.Opened(RecorderSource.Speakers));
        Assert.Equal("My recording", rig.View.Name);
        Assert.Null(rig.View.Message);
        Assert.NotEqual(picture, rig.View.WaveformVersion);
        Assert.True(rig.View.CanRecord);

        rig.Record();
        rig.Play(rig.Mic, 440, 0.3, 1);
        rig.Time.Advance(TimeSpan.FromSeconds(1));
        rig.Session.Stop();

        Assert.Equal(RecorderPhase.Review, rig.Session.Phase);
        Assert.True(rig.View.CanSave);
    }

    [Fact]
    public async Task Recording_again_after_a_short_recording_starts_over_at_once()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(0.5);

        await rig.Session.RecordAgainAsync();

        Assert.Equal(RecorderPhase.Ready, rig.Session.Phase);
        Assert.False(rig.View.Confirming);
        Assert.Equal(2, rig.Factory.Opened(RecorderSource.Microphone));
    }

    [Fact]
    public async Task Keeping_the_recording_cancels_recording_again()
    {
        using var rig = new SessionRig();
        await rig.RecordToneAsync(2);

        await rig.Session.RecordAgainAsync();
        rig.Session.KeepRecording();
        await rig.Session.ConfirmDiscardAsync();

        Assert.Equal(RecorderPhase.Review, rig.Session.Phase);
        Assert.False(rig.View.Confirming);
        Assert.True(rig.View.CanSave);
        Assert.Equal(1, rig.Factory.Opened(RecorderSource.Microphone));
    }
}
