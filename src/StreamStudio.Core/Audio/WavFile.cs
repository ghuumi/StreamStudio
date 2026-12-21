using System.Buffers.Binary;

namespace StreamStudio.Core.Audio;

/// <summary>
/// Writes a recording as a WAV file: 48,000 a second, stereo, 16 bits. Every player reads it, and so does the media
/// library, which takes sounds by what's inside them.
/// </summary>
public static class WavFile
{
    public const int HeaderBytes = 44;

    private const int Rate = AudioResampler.OutputRate;
    private const int ChunkFrames = 16384;

    /// <summary>The two ends fade over this many frames (4 ms), so a cut never clicks.</summary>
    public const int FadeFrames = Rate / 250;

    /// <summary>
    /// What goes above this is turned down to it so it can't distort. A quiet recording isn't turned up: that would
    /// make the hiss louder too.
    /// </summary>
    public const float Ceiling = 0.98f;

    /// <summary>How big the file is for <paramref name="frames"/> frames, in bytes.</summary>
    public static long SizeOf(int frames) => HeaderBytes + (long)frames * 4;

    /// <summary>The gain that keeps <paramref name="stereo"/> below <see cref="Ceiling"/> without turning up quiet sound.</summary>
    public static float GainFor(ReadOnlySpan<float> stereo)
    {
        var peak = Waveform.Peak(stereo);
        return peak > Ceiling ? Ceiling / peak : 1f;
    }

    /// <summary>
    /// True when <paramref name="header"/>, the start of a file that is <paramref name="fileLength"/> bytes long, is
    /// exactly what the recorder writes (48,000 a second, stereo, 16 bits) and has sound in it. Anything after the
    /// sound is allowed; anything missing is not.
    /// </summary>
    public static bool TryGetFrames(ReadOnlySpan<byte> header, long fileLength, out int frames)
    {
        frames = 0;
        if (header.Length < HeaderBytes ||
            !header[..4].SequenceEqual("RIFF"u8) ||
            !header.Slice(8, 8).SequenceEqual("WAVEfmt "u8) ||
            BinaryPrimitives.ReadInt32LittleEndian(header[16..]) != 16 ||
            BinaryPrimitives.ReadInt16LittleEndian(header[20..]) != 1 ||
            BinaryPrimitives.ReadInt16LittleEndian(header[22..]) != 2 ||
            BinaryPrimitives.ReadInt32LittleEndian(header[24..]) != Rate ||
            BinaryPrimitives.ReadInt32LittleEndian(header[28..]) != Rate * 4 ||
            BinaryPrimitives.ReadInt16LittleEndian(header[32..]) != 4 ||
            BinaryPrimitives.ReadInt16LittleEndian(header[34..]) != 16 ||
            !header.Slice(36, 4).SequenceEqual("data"u8))
        {
            return false;
        }

        var dataBytes = BinaryPrimitives.ReadInt32LittleEndian(header[40..]);
        if (dataBytes <= 0 || dataBytes % 4 != 0 || fileLength - HeaderBytes < dataBytes)
        {
            return false;
        }

        frames = dataBytes / 4;
        return true;
    }

    /// <summary>
    /// How long a WAV file plays, in milliseconds, worked out from <paramref name="bytes"/> (the start of the file,
    /// which is <paramref name="fileLength"/> bytes long). Reads any ordinary WAV file, not only the recorder's.
    /// False when it can't be worked out, and never trusts a size it is given.
    /// </summary>
    public static bool TryGetDuration(ReadOnlySpan<byte> bytes, long fileLength, out int durationMs)
    {
        durationMs = 0;
        if (bytes.Length < 12 || !bytes[..4].SequenceEqual("RIFF"u8) || !bytes.Slice(8, 4).SequenceEqual("WAVE"u8))
        {
            return false;
        }

        long byteRate = 0;
        long offset = 12;
        while (offset + 8 <= bytes.Length)
        {
            var at = (int)offset;
            var id = bytes.Slice(at, 4);
            var size = (long)BinaryPrimitives.ReadUInt32LittleEndian(bytes[(at + 4)..]);
            var body = offset + 8;
            if (id.SequenceEqual("fmt "u8))
            {
                if (size < 16 || body + 16 > bytes.Length)
                {
                    return false;
                }

                byteRate = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(int)(body + 8)..]);
            }
            else if (id.SequenceEqual("data"u8))
            {
                if (byteRate <= 0)
                {
                    return false;
                }

                var dataBytes = Math.Min(size, Math.Max(0, fileLength - body));
                var milliseconds = dataBytes * 1000 / byteRate;
                if (milliseconds > int.MaxValue)
                {
                    return false;
                }

                durationMs = (int)milliseconds;
                return true;
            }

            offset = body + size + (size & 1);
        }

        return false;
    }

    /// <summary>Writes the frames from <paramref name="startFrame"/> up to, not including, <paramref name="endFrame"/>, with gain based on that selection.</summary>
    public static void Write(Stream output, ReadOnlySpan<float> stereo, int startFrame, int endFrame) =>
        Write(output, stereo, startFrame, endFrame, GainFor(Selection(stereo, startFrame, endFrame)));

    /// <summary>Writes the selection using a shared gain, so different selections from the same recording play at the same level.</summary>
    public static void Write(Stream output, ReadOnlySpan<float> stereo, int startFrame, int endFrame, float gain)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!float.IsFinite(gain) || gain < 0 || gain > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(gain));
        }

        var frames = stereo.Length / 2;
        startFrame = Math.Clamp(startFrame, 0, frames);
        endFrame = Math.Clamp(endFrame, startFrame, frames);
        var count = endFrame - startFrame;
        var selection = stereo[(startFrame * 2)..(endFrame * 2)];
        var fade = Math.Min(FadeFrames, count / 2);

        Span<byte> header = stackalloc byte[HeaderBytes];
        WriteHeader(header, count);
        output.Write(header);

        var buffer = new byte[ChunkFrames * 4];
        for (var done = 0; done < count;)
        {
            var chunk = Math.Min(ChunkFrames, count - done);
            for (var i = 0; i < chunk; i++)
            {
                var frame = done + i;
                var level = gain;
                if (frame < fade)
                {
                    level *= (float)frame / fade;
                }
                else if (frame >= count - fade)
                {
                    level *= (float)(count - 1 - frame) / fade;
                }

                for (var channel = 0; channel < 2; channel++)
                {
                    var value = (int)MathF.Round(selection[frame * 2 + channel] * level * 32767f);
                    BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(i * 4 + channel * 2), (short)Math.Clamp(value, short.MinValue, short.MaxValue));
                }
            }

            output.Write(buffer, 0, chunk * 4);
            done += chunk;
        }
    }

    /// <summary>The same file, in memory (for playing it back).</summary>
    public static byte[] Render(ReadOnlySpan<float> stereo, int startFrame, int endFrame) =>
        Render(stereo, startFrame, endFrame, GainFor(Selection(stereo, startFrame, endFrame)));

    /// <summary>The same file, in memory, using a shared gain.</summary>
    public static byte[] Render(ReadOnlySpan<float> stereo, int startFrame, int endFrame, float gain)
    {
        var frames = stereo.Length / 2;
        startFrame = Math.Clamp(startFrame, 0, frames);
        endFrame = Math.Clamp(endFrame, startFrame, frames);
        using var memory = new MemoryStream((int)SizeOf(endFrame - startFrame));
        Write(memory, stereo, startFrame, endFrame, gain);
        return memory.ToArray();
    }

    private static ReadOnlySpan<float> Selection(ReadOnlySpan<float> stereo, int startFrame, int endFrame)
    {
        var frames = stereo.Length / 2;
        startFrame = Math.Clamp(startFrame, 0, frames);
        endFrame = Math.Clamp(endFrame, startFrame, frames);
        return stereo[(startFrame * 2)..(endFrame * 2)];
    }

    private static void WriteHeader(Span<byte> header, int frames)
    {
        var dataBytes = checked(frames * 4);
        "RIFF"u8.CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], 36 + dataBytes);
        "WAVEfmt "u8.CopyTo(header[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(header[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(header[22..], 2);
        BinaryPrimitives.WriteInt32LittleEndian(header[24..], Rate);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..], Rate * 4);
        BinaryPrimitives.WriteInt16LittleEndian(header[32..], 4);
        BinaryPrimitives.WriteInt16LittleEndian(header[34..], 16);
        "data"u8.CopyTo(header[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[40..], dataBytes);
    }
}
