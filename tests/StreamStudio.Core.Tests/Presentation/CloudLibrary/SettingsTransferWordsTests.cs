using System.Reflection;
using StreamStudio.CloudLibrary;
using StreamStudio.Core.Presentation.CloudLibrary;
using StreamStudio.Core.SettingsTransfer;

namespace StreamStudio.Core.Tests.Presentation.CloudLibrary;

public sealed class SettingsTransferWordsTests
{
    private static readonly string[] Jargon = ["error", "exception", "http", "oauth", "token", "scope", "null", "json", "zip", "dpapi", "401", "403", "500"];

    [Fact]
    public void Everything_the_card_says_is_plain()
    {
        var at = new DateTimeOffset(2026, 12, 20, 21, 5, 0, TimeSpan.Zero);
        var copy = new CloudAsset
        {
            AssetId = "a", AssetVersion = 2, Kind = CloudAssetKind.File, Role = CloudAssetRole.Settings,
            Name = "Settings from STUDIO 2026-12-20 21.05.ssbackup", MimeType = CloudFileFormats.SettingsBackup,
            Bytes = 3_000_000, Sha256 = new string('a', 64), State = CloudAssetState.Committed, CreatedAt = at,
        };
        var lines = typeof(SettingsTransferWords).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (string)f.GetValue(null)!)
            .Concat([
                SettingsTransferWords.Describe(copy),
                SettingsTransferWords.Ready(new SettingsManifest { PcName = "STUDIO", CreatedAt = at }),
                SettingsTransferWords.Brought(new SettingsRestoreResult(true, "STUDIO", at, "x")),
                SettingsTransferWords.Brought(new SettingsRestoreResult(false, "STUDIO", at, null)),
                SettingsTransferWords.PasswordProblem("short", "short")!,
                SettingsTransferWords.PasswordProblem("long enough", "long enougj")!,
                SettingsTransferWords.Working(new SettingsTransferStatus("Sending…", 50, 200)),
            ]);

        Assert.All(lines, line => Assert.All(Jargon, word => Assert.DoesNotContain(word, line, StringComparison.OrdinalIgnoreCase)));
        Assert.StartsWith("Settings from STUDIO 2026-12-20 21.05 (", SettingsTransferWords.Describe(copy));
        Assert.Null(SettingsTransferWords.PasswordProblem("long enough", "long enough"));
        Assert.Equal("Sending… 25%", SettingsTransferWords.Working(new SettingsTransferStatus("Sending…", 50, 200)));
    }
}
