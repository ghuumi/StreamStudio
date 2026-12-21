using System.Buffers.Binary;
using System.Text;
using StreamStudio.Core.Audio;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Recording;

namespace StreamStudio.Core.Tests.Audio;

/// <summary>The file that gets saved: a plain 48,000 stereo 16-bit WAV, trimmed, faded at the ends and never distorted.</summary>
public sealed class WavFileTests
{
    private const int Rate = AudioResampler.OutputRate;

    [Fact]
    public void The_header_describes_a_48000_stereo_16_bit_file_of_exactly_the_right_size()
    {
        using var file = new MemoryStream();

        WavFile.Write(file, Tone.Silence(1000), 0, 1000);
        var wav = file.ToArray();

        Assert.Equal(WavFile.SizeOf(1000), wav.Length);
        Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal(36 + 4000, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(4)));
        Assert.Equal("WAVEfmt ", Encoding.ASCII.GetString(wav, 8, 8));
        Assert.Equal(16, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(16)));
        Assert.Equal(1, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(20)));
        Assert.Equal(2, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(22)));
        Assert.Equal(48000, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(24)));
        Assert.Equal(192000, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(28)));
        Assert.Equal(4, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(32)));
        Assert.Equal(16, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(34)));
        Assert.Equal("data", Encoding.ASCII.GetString(wav, 36, 4));
        Assert.Equal(4000, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(40)));
    }

    [Fact]
    public void The_media_library_takes_it_as_a_wav_sound()
    {
        var wav = WavFile.Render(Tone.Stereo(Rate, 440, 0.5, 0.5), 0, Rate / 2);

        var sniffed = MediaSniffer.Sniff(wav);

        Assert.NotNull(sniffed);
        Assert.Equal(MediaKind.Audio, sniffed.Kind);
        Assert.Equal(".wav", sniffed.Extension);
    }

    [Fact]
    public void A_whole_minute_is_under_the_media_librarys_limit() =>
        Assert.True(WavFile.SizeOf(RecordingTimeline.MaxFrames) < IMediaLibrary.MaxAudioBytes);

    [Fact]
    public void Samples_are_whole_numbers_with_left_first_and_the_ends_fade_in_and_out()
    {
        var stereo = Tone.Silence(2000);
        Tone.Fill(stereo, 0, 2000, 0.5f, 0.25f);

        var wav = WavFile.Render(stereo, 0, 2000);

        Assert.Equal(192, WavFile.FadeFrames);
        Assert.Equal(16384, Tone.Sample(wav, 1000, 0));
        Assert.Equal(8192, Tone.Sample(wav, 1000, 1));
        Assert.Equal(0, Tone.Sample(wav, 0, 0));
        Assert.Equal(0, Tone.Sample(wav, 0, 1));
        Assert.Equal(0, Tone.Sample(wav, 1999, 0));
        Assert.Equal(0, Tone.Sample(wav, 1999, 1));
        Assert.InRange(Tone.Sample(wav, WavFile.FadeFrames / 2, 0), 8191, 8193);
        Assert.Equal(16384, Tone.Sample(wav, WavFile.FadeFrames, 0));
        Assert.Equal(16384, Tone.Sample(wav, 2000 - WavFile.FadeFrames - 1, 0));
    }

    [Fact]
    public void A_shared_gain_override_is_used_for_both_full_and_selected_output()
    {
        var stereo = Tone.Silence(3000);
        Tone.Fill(stereo, 0, 1000, 2f, 2f);
        Tone.Fill(stereo, 1000, 2000, 0.5f, 0.5f);
        using var full = new MemoryStream();
        using var selected = new MemoryStream();
        const float gain = WavFile.Ceiling / 2f;

        WavFile.Write(full, stereo, 0, 3000, gain);
        WavFile.Write(selected, stereo, 1000, 2000, gain);

        Assert.InRange(Tone.Sample(full.ToArray(), 1500, 0), 8000, 8050);
        Assert.InRange(Tone.Sample(selected.ToArray(), 500, 0), 8000, 8050);
    }

    [Fact]
    public void A_rendered_wav_contains_only_the_selected_frames()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var source = Path.Combine(directory, "source.wav");
        Directory.CreateDirectory(directory);
        try
        {
            var stereo = Tone.Silence(3000);
            Tone.Fill(stereo, 0, 1000, 0.9f, 0.9f);
            Tone.Fill(stereo, 1000, 2000, 0.25f, 0.25f);
            Tone.Fill(stereo, 2000, 3000, 0.9f, 0.9f);
            File.WriteAllBytes(source, WavFile.Render(stereo, 0, 3000));

            var output = SoundTrimRenderer.Render(source, new SoundTrim { StartSeconds = 1000d / Rate, EndSeconds = 2000d / Rate }, directory, null);

            Assert.NotNull(output);
            Assert.Equal(WavFile.SizeOf(1000), new FileInfo(output).Length);
            Assert.Equal(8192, Tone.Sample(File.ReadAllBytes(output), 500, 0));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void A_selection_writes_only_its_part()
    {
        var stereo = Tone.Silence(3000);
        Tone.Fill(stereo, 0, 3000, 0.9f, 0.9f);
        Tone.Fill(stereo, 1000, 2000, 0.25f, 0.25f);

        var wav = WavFile.Render(stereo, 1000, 2000);

        Assert.Equal(WavFile.SizeOf(1000), wav.Length);
        Assert.Equal(8192, Tone.Sample(wav, 500, 0));
        Assert.Equal(8192, Tone.Sample(wav, 500, 1));
        for (var frame = 0; frame < 1000; frame++)
        {
            Assert.InRange(Tone.Sample(wav, frame, 0), 0, 8192);
        }
    }

    [Fact]
    public void A_selection_shorter_than_both_fades_still_fades_and_never_divides_by_nothing()
    {
        var stereo = Tone.Silence(1000);
        Tone.Fill(stereo, 0, 1000, 0.5f, 0.5f);

        foreach (var length in new[] { 0, 1, 2, 3, 100, 383, 384, 385 })
        {
            var wav = WavFile.Render(stereo, 10, 10 + length);

            Assert.Equal(WavFile.SizeOf(length), wav.Length);
            for (var frame = 0; frame < length; frame++)
            {
                Assert.InRange(Tone.Sample(wav, frame, 0), 0, 16384);
            }
        }
    }

    [Fact]
    public void A_sound_that_is_too_loud_is_turned_down_so_it_cannot_distort()
    {
        var stereo = Tone.Silence(4000);
        Tone.Fill(stereo, 0, 4000, 1.5f, -1.5f);

        var wav = WavFile.Render(stereo, 0, 4000);

        Assert.InRange(Tone.Sample(wav, 2000, 0), 32111, 32112);
        Assert.InRange(Tone.Sample(wav, 2000, 1), -32112, -32111);
    }

    [Fact]
    public void A_quiet_sound_is_not_turned_up()
    {
        var stereo = Tone.Silence(4000);
        Tone.Fill(stereo, 0, 4000, 0.1f, 0.1f);

        Assert.Equal(3277, Tone.Sample(WavFile.Render(stereo, 0, 4000), 2000, 0));
    }

    [Fact]
    public void The_loudness_of_the_part_chosen_decides_not_the_loudness_of_all_of_it()
    {
        var stereo = Tone.Silence(6000);
        Tone.Fill(stereo, 0, 1000, 2f, 2f);
        Tone.Fill(stereo, 3000, 5000, 0.5f, 0.5f);

        Assert.Equal(16384, Tone.Sample(WavFile.Render(stereo, 3000, 5000), 1000, 0));
    }

    [Fact]
    public void A_shared_gain_keeps_selections_at_the_same_level_as_the_full_recording()
    {
        var stereo = Tone.Silence(6000);
        Tone.Fill(stereo, 0, 1000, 2f, -2f);
        Tone.Fill(stereo, 3000, 5000, 0.5f, -0.5f);

        var gain = WavFile.GainFor(stereo);
        using var file = new MemoryStream();
        WavFile.Write(file, stereo, 3000, 5000, gain);
        var selected = WavFile.Render(stereo, 3000, 5000, gain);
        var full = WavFile.Render(stereo, 0, 6000, gain);

        Assert.Equal(WavFile.Ceiling / 2f, gain);
        Assert.Equal(file.ToArray(), selected);
        Assert.Equal(8028, Tone.Sample(selected, 1000, 0));
        Assert.Equal(-8028, Tone.Sample(selected, 1000, 1));
        Assert.Equal(Tone.Sample(full, 4000, 0), Tone.Sample(selected, 1000, 0));
        Assert.Equal(Tone.Sample(full, 4000, 1), Tone.Sample(selected, 1000, 1));
        Assert.Equal(1f, WavFile.GainFor(Tone.Constant(0.5f, 1000)));
    }

    [Fact]
    public void Nothing_goes_wrong_where_the_pieces_it_is_written_in_join()
    {
        var stereo = new float[100000 * 2];
        for (var i = 0; i < 100000; i++)
        {
            stereo[i * 2] = i / 200000f;
            stereo[i * 2 + 1] = -i / 200000f;
        }

        var wav = WavFile.Render(stereo, 0, 100000);

        foreach (var frame in new[] { 16383, 16384, 16385, 32767, 32768, 50000, 99000 })
        {
            var expected = (short)MathF.Round(frame / 200000f * 32767f);
            Assert.Equal(expected, Tone.Sample(wav, frame, 0));
            Assert.Equal(-expected, Tone.Sample(wav, frame, 1));
        }
    }

    [Fact]
    public void A_start_or_end_outside_the_recording_is_pulled_in()
    {
        var stereo = Tone.Silence(1000);
        Tone.Fill(stereo, 0, 1000, 0.25f, 0.25f);

        Assert.Equal(WavFile.SizeOf(1000), WavFile.Render(stereo, -50, 99999).Length);
        Assert.Equal(WavFile.SizeOf(0), WavFile.Render(stereo, 700, 300).Length);
        Assert.Equal(WavFile.SizeOf(0), WavFile.Render(stereo, 5000, 6000).Length);
    }

    [Fact]
    public void Rendering_gives_the_same_bytes_as_writing()
    {
        var stereo = Tone.Stereo(Rate, 440, 0.7, 0.2);
        using var file = new MemoryStream();

        WavFile.Write(file, stereo, 100, 9000);

        Assert.Equal(file.ToArray(), WavFile.Render(stereo, 100, 9000));
    }

    [Fact]
    public void A_missing_stream_is_refused() =>
        Assert.Throws<ArgumentNullException>(() => WavFile.Write(null!, Tone.Silence(10), 0, 10));

    [Fact]
    public void A_file_the_recorder_made_is_known_by_its_start_and_gives_its_frames()
    {
        var wav = TestSounds.Wav(0.5);

        Assert.True(WavFile.TryGetFrames(wav.AsSpan(0, WavFile.HeaderBytes), wav.Length, out var frames));
        Assert.Equal(Rate / 2, frames);
    }

    [Fact]
    public void Anything_after_the_sound_is_allowed_but_anything_missing_is_not()
    {
        var wav = TestSounds.Wav(0.5);
        var start = wav.AsSpan(0, WavFile.HeaderBytes);

        Assert.True(WavFile.TryGetFrames(start, wav.Length + 100, out var withExtra));
        Assert.Equal(Rate / 2, withExtra);

        Assert.False(WavFile.TryGetFrames(start, wav.Length - 4, out var cutShort));
        Assert.Equal(0, cutShort);
        Assert.False(WavFile.TryGetFrames(start, WavFile.HeaderBytes, out _));
    }

    [Fact]
    public void A_start_that_is_too_short_to_tell_is_refused()
    {
        var wav = TestSounds.Wav(0.1);

        Assert.False(WavFile.TryGetFrames(wav.AsSpan(0, WavFile.HeaderBytes - 1), wav.Length, out var frames));
        Assert.Equal(0, frames);
        Assert.False(WavFile.TryGetFrames(ReadOnlySpan<byte>.Empty, 0, out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(12)]
    [InlineData(36)]
    public void A_file_with_a_wrong_tag_is_refused(int offset)
    {
        var wav = TestSounds.Wav(0.1);
        wav[offset] = (byte)'X';

        Assert.False(WavFile.TryGetFrames(wav, wav.Length, out var frames));
        Assert.Equal(0, frames);
    }

    [Theory]
    [InlineData(16, 4, 18)]
    [InlineData(20, 2, 3)]
    [InlineData(22, 2, 1)]
    [InlineData(24, 4, 44_100)]
    [InlineData(28, 4, 176_400)]
    [InlineData(32, 2, 2)]
    [InlineData(34, 2, 24)]
    [InlineData(40, 4, 0)]
    [InlineData(40, 4, -4)]
    [InlineData(40, 4, 6)]
    [InlineData(40, 4, int.MaxValue - 3)]
    public void A_file_that_is_not_what_the_recorder_writes_is_refused(int offset, int size, int value)
    {
        var wav = TestSounds.Wav(0.1);
        if (size == 2)
        {
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(offset), (short)value);
        }
        else
        {
            BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(offset), value);
        }

        Assert.False(WavFile.TryGetFrames(wav, wav.Length, out var frames));
        Assert.Equal(0, frames);
    }

    [Fact]
    public void The_length_of_a_recorders_file_comes_from_its_size()
    {
        var wav = TestSounds.Wav(0.5);

        Assert.True(WavFile.TryGetDuration(wav, wav.Length, out var milliseconds));
        Assert.Equal(500, milliseconds);
    }

    [Fact]
    public void Only_the_start_of_the_file_is_needed_for_its_length()
    {
        var wav = TestSounds.Wav(2);

        Assert.True(WavFile.TryGetDuration(wav.AsSpan(0, 100), wav.Length, out var milliseconds));
        Assert.Equal(2000, milliseconds);
    }

    [Fact]
    public void Files_from_other_programs_work_too_even_with_other_chunks_before_the_sound()
    {
        var mono = TestSounds.OtherWav(44_100, 1, 44_100);
        var stereo = TestSounds.OtherWav(22_050, 2, 11_025);

        Assert.True(WavFile.TryGetDuration(mono, mono.Length, out var monoMilliseconds));
        Assert.True(WavFile.TryGetDuration(stereo, stereo.Length, out var stereoMilliseconds));
        Assert.Equal(1000, monoMilliseconds);
        Assert.Equal(500, stereoMilliseconds);
    }

    [Fact]
    public void A_chunk_with_an_odd_size_is_followed_by_one_spare_byte()
    {
        var wav = Riff(FormatChunk(), Chunk("junk", [1, 2, 3, 0], declaredSize: 3), Chunk("data", new byte[Rate * 4]));

        Assert.True(WavFile.TryGetDuration(wav, wav.Length, out var milliseconds));
        Assert.Equal(1000, milliseconds);
    }

    [Fact]
    public void A_format_chunk_that_is_longer_than_usual_is_fine()
    {
        var wav = Riff(FormatChunk(extraBytes: 2), Chunk("data", new byte[Rate * 4]));

        Assert.True(WavFile.TryGetDuration(wav, wav.Length, out var milliseconds));
        Assert.Equal(1000, milliseconds);
    }

    [Fact]
    public void A_size_that_is_bigger_than_the_file_is_cut_down_to_what_is_really_there()
    {
        var wav = Riff(FormatChunk(), Chunk("data", new byte[1920], declaredSize: 4_000_000_000));

        Assert.True(WavFile.TryGetDuration(wav, wav.Length, out var milliseconds));
        Assert.Equal(10, milliseconds);
    }

    [Fact]
    public void A_size_that_is_enormous_is_walked_past_without_crashing()
    {
        var wav = Riff(FormatChunk(), Chunk("junk", [1, 2, 3, 4], declaredSize: uint.MaxValue), Chunk("data", new byte[64]));

        Assert.False(WavFile.TryGetDuration(wav, wav.Length, out var milliseconds));
        Assert.Equal(0, milliseconds);
    }

    [Fact]
    public void A_file_without_the_needed_chunks_has_no_length()
    {
        var noSound = Riff(FormatChunk());
        var soundFirst = Riff(Chunk("data", new byte[100]), FormatChunk());
        var noRate = Riff(FormatChunk(byteRate: 0), Chunk("data", new byte[100]));
        var tinyFormat = Riff(Chunk("fmt ", new byte[8]), Chunk("data", new byte[100]));

        foreach (var wav in new[] { noSound, soundFirst, noRate, tinyFormat })
        {
            Assert.False(WavFile.TryGetDuration(wav, wav.Length, out var milliseconds));
            Assert.Equal(0, milliseconds);
        }
    }

    [Fact]
    public void A_start_that_ends_in_the_middle_of_the_format_has_no_length()
    {
        var wav = Riff(FormatChunk(), Chunk("data", new byte[100]));

        Assert.False(WavFile.TryGetDuration(wav.AsSpan(0, 30), wav.Length, out var milliseconds));
        Assert.Equal(0, milliseconds);
    }

    [Fact]
    public void A_length_too_long_to_count_in_milliseconds_is_refused()
    {
        var wav = Riff(FormatChunk(byteRate: 1), Chunk("data", new byte[8], declaredSize: 2_000_000_000));

        Assert.False(WavFile.TryGetDuration(wav, 3_000_000_000, out var milliseconds));
        Assert.Equal(0, milliseconds);
    }

    [Fact]
    public void Things_that_are_not_wav_files_have_no_length()
    {
        var notWave = TestSounds.Wav(0.1);
        notWave[8] = (byte)'X';
        var words = TestSounds.Words();

        Assert.False(WavFile.TryGetDuration(TestSounds.Mp3(), 256, out _));
        Assert.False(WavFile.TryGetDuration(TestSounds.Ogg(), 256, out _));
        Assert.False(WavFile.TryGetDuration(words, words.Length, out _));
        Assert.False(WavFile.TryGetDuration(notWave, notWave.Length, out _));
        Assert.False(WavFile.TryGetDuration("RIFF"u8, 4, out _));
        Assert.False(WavFile.TryGetDuration(ReadOnlySpan<byte>.Empty, 0, out _));
    }

    private static byte[] Riff(params byte[][] chunks)
    {
        using var memory = new MemoryStream();
        memory.Write("RIFF"u8);
        memory.Write(new byte[4]); // the size after RIFF is left at 0: nothing reads it
        memory.Write("WAVE"u8);
        foreach (var chunk in chunks)
        {
            memory.Write(chunk);
        }

        return memory.ToArray();
    }

    private static byte[] FormatChunk(int byteRate = Rate * 4, int extraBytes = 0)
    {
        var body = new byte[16 + extraBytes];
        BinaryPrimitives.WriteInt16LittleEndian(body, 1);
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), 2);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), Rate);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), byteRate);
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(12), 4);
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(14), 16);
        return Chunk("fmt ", body);
    }

    private static byte[] Chunk(string id, byte[] body, uint? declaredSize = null)
    {
        var chunk = new byte[8 + body.Length];
        Encoding.ASCII.GetBytes(id).CopyTo(chunk, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(chunk.AsSpan(4), declaredSize ?? (uint)body.Length);
        body.CopyTo(chunk, 8);
        return chunk;
    }
}
