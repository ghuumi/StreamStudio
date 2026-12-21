using StreamStudio.Core.SettingsTransfer;

namespace StreamStudio.Core.Tests.SettingsTransfer;

public sealed class SettingsCipherTests
{
    private const string Password = "correct horse";

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(SettingsCipher.ChunkBytes)]
    [InlineData(SettingsCipher.ChunkBytes * 2 + 5)]
    public async Task What_is_locked_opens_with_the_same_password(int size)
    {
        var plain = new byte[size];
        Random.Shared.NextBytes(plain);

        var opened = await UnlockAsync(Lock(plain), Password);

        Assert.Equal(plain, opened);
    }

    [Fact]
    public async Task A_wrong_password_doesnt_open_it()
    {
        var locked = Lock([1, 2, 3]);

        await Assert.ThrowsAsync<SettingsPasswordException>(() => UnlockAsync(locked, "wrong horse"));
    }

    [Fact]
    public async Task A_copy_cut_short_at_a_piece_boundary_or_changed_doesnt_open()
    {
        var plain = new byte[SettingsCipher.ChunkBytes * 2 + 5];
        var locked = Lock(plain);
        const int header = 35;
        const int record = SettingsCipher.ChunkBytes + 16;

        await Assert.ThrowsAsync<SettingsPasswordException>(() => UnlockAsync(locked[..(header + record)], Password));
        await Assert.ThrowsAsync<SettingsPasswordException>(() => UnlockAsync(locked[..(header + 2 * record)], Password));

        var changed = locked.ToArray();
        changed[header + record + 10] ^= 1;
        await Assert.ThrowsAsync<SettingsPasswordException>(() => UnlockAsync(changed, Password));
    }

    [Fact]
    public async Task Each_copy_is_locked_differently()
    {
        byte[] plain = [1, 2, 3];

        Assert.NotEqual(Lock(plain), Lock(plain));
        Assert.Equal(plain, await UnlockAsync(Lock(plain), Password));
    }

    private static byte[] Lock(byte[] plain)
    {
        using var target = new MemoryStream();
        using (var locked = SettingsCipher.Lock(target, Password, SettingsCipher.MinIterations))
        {
            // Written in odd sizes, as the zip writer does.
            for (var offset = 0; offset < plain.Length; offset += 70_001)
                locked.Write(plain, offset, Math.Min(70_001, plain.Length - offset));
        }

        return target.ToArray();
    }

    private static async Task<byte[]> UnlockAsync(byte[] locked, string password)
    {
        using var plain = new MemoryStream();
        await SettingsCipher.UnlockAsync(new MemoryStream(locked), plain, password, CancellationToken.None);
        return plain.ToArray();
    }
}
