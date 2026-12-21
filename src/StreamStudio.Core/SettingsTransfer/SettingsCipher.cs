using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace StreamStudio.Core.SettingsTransfer;

/// <summary>The password wrong, or the copy damaged: either way it can't be opened. The message is plain words.</summary>
public sealed class SettingsPasswordException() : Exception("That password doesn't open these settings. Check it and try again.");

/// <summary>
/// Locks a settings copy with a password, so the cloud library only ever holds bytes nobody can read without it. The key comes from
/// the password with PBKDF2-SHA256 and a random salt. The data is cut into 1 MiB pieces, each sealed with AES-256-GCM under its
/// own nonce (a random prefix, the piece's number and whether it's the last), so a piece can't be changed, moved, dropped or cut
/// off without the copy refusing to open. The header is sealed into every piece too.
/// </summary>
public static class SettingsCipher
{
    public const int MinPasswordLength = 8;
    public const int DefaultIterations = 600_000;
    internal const int MinIterations = 100_000;
    private const int MaxIterations = 10_000_000;
    internal const int ChunkBytes = 1024 * 1024;
    private const int TagBytes = 16;
    private const int SaltBytes = 16;
    private const int PrefixBytes = 7;
    private const int KeyBytes = 32;
    private static ReadOnlySpan<byte> Magic => "SSSETS01"u8;
    private static int HeaderBytes => Magic.Length + sizeof(int) + SaltBytes + PrefixBytes;

    /// <summary>A stream that locks everything written to it into <paramref name="target"/>. Dispose it (or call
    /// <see cref="LockingStream.Finish"/>) to seal the last piece; a copy that wasn't finished doesn't open.</summary>
    public static LockingStream Lock(Stream target, string password, int iterations = DefaultIterations)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, MinIterations);
        var header = new byte[HeaderBytes];
        Magic.CopyTo(header);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(Magic.Length), iterations);
        RandomNumberGenerator.Fill(header.AsSpan(Magic.Length + sizeof(int), SaltBytes + PrefixBytes));
        target.Write(header);
        return new LockingStream(target, Key(password, header, iterations), header);
    }

    /// <summary>Opens a locked copy into <paramref name="plain"/>.</summary>
    /// <exception cref="SettingsPasswordException">The password is wrong, or the copy was changed or cut short.</exception>
    public static async Task UnlockAsync(Stream source, Stream plain, string password, CancellationToken cancellationToken)
    {
        var header = new byte[HeaderBytes];
        if (await ReadFullyAsync(source, header, cancellationToken) != header.Length || !header.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new SettingsPasswordException();
        var iterations = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(Magic.Length));
        if (iterations is < MinIterations or > MaxIterations) throw new SettingsPasswordException();

        using var aes = new AesGcm(Key(password, header, iterations), TagBytes);
        var record = ChunkBytes + TagBytes;
        var current = new byte[record];
        var next = new byte[record];
        var opened = new byte[ChunkBytes];
        var length = await ReadFullyAsync(source, current, cancellationToken);
        for (uint index = 0; ; index++)
        {
            if (length < TagBytes) throw new SettingsPasswordException();
            // Only a full piece can have another after it; a short one has to be the last.
            var nextLength = length == record ? await ReadFullyAsync(source, next, cancellationToken) : 0;
            var last = nextLength == 0;
            var size = length - TagBytes;
            try
            {
                aes.Decrypt(Nonce(header, index, last), current.AsSpan(0, size), current.AsSpan(size, TagBytes), opened.AsSpan(0, size), header);
            }
            catch (CryptographicException)
            {
                throw new SettingsPasswordException();
            }

            await plain.WriteAsync(opened.AsMemory(0, size), cancellationToken);
            if (last) return;
            (current, next) = (next, current);
            length = nextLength;
        }
    }

    private static byte[] Key(string password, byte[] header, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), header.AsSpan(Magic.Length + sizeof(int), SaltBytes),
            iterations, HashAlgorithmName.SHA256, KeyBytes);

    private static byte[] Nonce(byte[] header, uint index, bool last)
    {
        var nonce = new byte[12];
        header.AsSpan(Magic.Length + sizeof(int) + SaltBytes, PrefixBytes).CopyTo(nonce);
        BinaryPrimitives.WriteUInt32BigEndian(nonce.AsSpan(PrefixBytes), index);
        nonce[^1] = last ? (byte)1 : (byte)0;
        return nonce;
    }

    private static async Task<int> ReadFullyAsync(Stream source, byte[] buffer, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await source.ReadAsync(buffer.AsMemory(total), cancellationToken);
            if (read == 0) break;
            total += read;
        }

        return total;
    }

    /// <summary>Write-only: what's written is locked a piece at a time. The zip writer can use it directly, as it never seeks.</summary>
    public sealed class LockingStream : Stream
    {
        private readonly Stream _target;
        private readonly AesGcm _aes;
        private readonly byte[] _header;
        private readonly byte[] _buffer = new byte[ChunkBytes];
        private readonly byte[] _sealed = new byte[ChunkBytes + TagBytes];
        private int _filled;
        private uint _index;
        private long _written;
        private bool _finished;

        internal LockingStream(Stream target, byte[] key, byte[] header)
        {
            _target = target;
            _aes = new AesGcm(key, TagBytes);
            _header = header;
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => !_finished;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => _written;
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(_finished, this);
            while (!buffer.IsEmpty)
            {
                // A full piece is only sealed once more arrives, because the last piece is sealed differently.
                if (_filled == ChunkBytes) Seal(last: false);
                var take = Math.Min(buffer.Length, ChunkBytes - _filled);
                buffer[..take].CopyTo(_buffer.AsSpan(_filled));
                _filled += take;
                _written += take;
                buffer = buffer[take..];
            }
        }

        /// <summary>Seals the last piece. Nothing can be written after this.</summary>
        public void Finish()
        {
            if (_finished) return;
            Seal(last: true);
            _finished = true;
            _target.Flush();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Finish();
                _aes.Dispose();
            }

            base.Dispose(disposing);
        }

        private void Seal(bool last)
        {
            _aes.Encrypt(Nonce(_header, _index++, last), _buffer.AsSpan(0, _filled), _sealed.AsSpan(0, _filled),
                _sealed.AsSpan(_filled, TagBytes), _header);
            _target.Write(_sealed, 0, _filled + TagBytes);
            _filled = 0;
        }
    }
}
