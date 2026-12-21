using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using StreamStudio.Core.Common;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Sounds.Recorder;

/// <summary>Renders a file consumer's selection without modifying the original sound.</summary>
internal static class SoundTrimRenderer
{
    public static string? Render(string source, SoundTrim trim, string directory, string? ffmpeg)
    {
        var key = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
            $"{source}|{trim.StartSeconds.ToString("R", CultureInfo.InvariantCulture)}|{trim.EndSeconds?.ToString("R", CultureInfo.InvariantCulture)}")));
        var output = Path.Combine(directory, key + ".wav");
        if (File.Exists(output)) return output;
        Directory.CreateDirectory(directory);
        var temporary = output + ".tmp";
        try
        {
            if (IsWav(source) && TryWav(source, temporary, trim) || TryFfmpeg(source, temporary, trim, ffmpeg))
            {
                if (new FileInfo(temporary).Length > 0)
                {
                    File.Move(temporary, output, overwrite: false);
                    return output;
                }
            }
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
        finally
        {
            SafeFile.TryDelete(temporary);
        }
    }

    private static bool IsWav(string source) => string.Equals(Path.GetExtension(source), ".wav", StringComparison.OrdinalIgnoreCase);

    private static void CopyExactly(FileStream input, FileStream output, int length)
    {
        var buffer = new byte[Math.Min(length, 81920)];
        var remaining = length;
        while (remaining > 0)
        {
            var count = input.Read(buffer, 0, Math.Min(buffer.Length, remaining));
            if (count == 0) throw new EndOfStreamException();
            output.Write(buffer, 0, count);
            remaining -= count;
        }
    }

    private static bool TryWav(string source, string output, SoundTrim trim)
    {
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        Span<byte> header = stackalloc byte[12];
        if (input.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) != header.Length
            || !header[..4].SequenceEqual("RIFF"u8) || !header.Slice(8, 4).SequenceEqual("WAVE"u8)) return false;

        var chunks = new List<(long At, int Size, bool Data)>();
        var format = (short)0;
        var alignment = 0;
        var rate = 0;
        Span<byte> chunk = stackalloc byte[8];
        Span<byte> fmt = stackalloc byte[16];
        while (input.Position + 8 <= input.Length)
        {
            var at = input.Position;
            if (input.ReadAtLeast(chunk, chunk.Length, throwOnEndOfStream: false) != chunk.Length) return false;
            var size = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
            if (size > input.Length - input.Position) return false;
            var data = chunk[..4].SequenceEqual("data"u8);
            if (chunk[..4].SequenceEqual("fmt "u8))
            {
                if (size < 16 || input.ReadAtLeast(fmt, fmt.Length, throwOnEndOfStream: false) != fmt.Length) return false;
                format = BinaryPrimitives.ReadInt16LittleEndian(fmt);
                alignment = BinaryPrimitives.ReadInt16LittleEndian(fmt[12..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(fmt[4..]);
            }
            chunks.Add((at, checked((int)size), data));
            input.Position = at + 8 + size + (size & 1);
            if (data) break;
        }
        if (format is not (1 or 3 or unchecked((short)0xfffe)) || alignment <= 0 || rate <= 0 || chunks.Count == 0 || !chunks[^1].Data) return false;
        var dataChunk = chunks[^1];
        var frames = dataChunk.Size / alignment;
        var start = (long)Math.Min(frames, Math.Floor(trim.StartSeconds * rate));
        var end = trim.EndSeconds is { } finish ? (long)Math.Min(frames, Math.Ceiling(finish * rate)) : frames;
        if (end <= start) return false;
        var length = checked((int)((end - start) * alignment));
        var sizeOf = checked((int)(dataChunk.At + 8 + length - 8));
        using (var writer = new FileStream(output, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            input.Position = 0;
            CopyExactly(input, writer, (int)dataChunk.At + 8);
            input.Position = dataChunk.At + 8 + start * alignment;
            CopyExactly(input, writer, length);
            writer.Position = 4;
            Span<byte> number = stackalloc byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(number, sizeOf);
            writer.Write(number);
            writer.Position = dataChunk.At + 4;
            BinaryPrimitives.WriteInt32LittleEndian(number, length);
            writer.Write(number);
        }
        return true;
    }

    private static bool TryFfmpeg(string source, string output, SoundTrim trim, string? ffmpeg)
    {
        if (string.IsNullOrWhiteSpace(ffmpeg) || !File.Exists(ffmpeg)) return false;
        var args = new List<string> { "-nostdin", "-hide_banner", "-loglevel", "error", "-y", "-i", source, "-ss", trim.StartSeconds.ToString("R", CultureInfo.InvariantCulture) };
        if (trim.EndSeconds is { } end) args.AddRange(["-to", end.ToString("R", CultureInfo.InvariantCulture)]);
        args.AddRange(["-map", "0:a:0", "-vn", "-c:a", "pcm_s16le", "-fflags", "+bitexact", "-map_metadata", "-1", "-f", "wav", output]);
        var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        using var process = Process.Start(info);
        if (process is null) return false;
        var error = process.StandardError.ReadToEndAsync();
        var stdout = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(30_000))
        {
            process.Kill(entireProcessTree: true);
            return false;
        }
        Task.WaitAll(error, stdout);
        return process.ExitCode == 0 && File.Exists(output);
    }

    private static void CopyTo(this Stream source, Stream target, int length)
    {
        var buffer = new byte[64 * 1024];
        while (length > 0)
        {
            var read = source.Read(buffer, 0, Math.Min(length, buffer.Length));
            if (read == 0) throw new EndOfStreamException();
            target.Write(buffer, 0, read);
            length -= read;
        }
    }
}
