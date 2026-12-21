using System.IO.Compression;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.CloudLibrary;
using StreamStudio.Core.CloudLibrary;
using StreamStudio.Core.Security;
using StreamStudio.Core.SettingsTransfer;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tests.CloudLibrary;
using StreamStudio.Engine.Contracts.Secrets;

namespace StreamStudio.Core.Tests.SettingsTransfer;

/// <summary>Settings saved on one PC and brought to another, through the real uploader, downloader, lock and swap.</summary>
public sealed class SettingsTransferTests : IDisposable
{
    private const string Password = "correct horse";
    private const string WidgetLink = "https://streamlabs.com/alert-box/v3/ABCDEFGHIJKLMNOPQRSTUVWXYZ123456";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-settings-" + Guid.NewGuid().ToString("N"));
    private readonly FakeLibraryApi _api = new();
    private readonly FakeBlockTransport _transport;
    private readonly SettingsLibrary _library;
    private readonly HttpClient _blobs;
    private readonly AppPaths _source;
    private readonly AppPaths _target;

    public SettingsTransferTests()
    {
        _transport = new FakeBlockTransport(_api);
        _library = new SettingsLibrary(_api);
        _blobs = new HttpClient(new Blobs(_transport));
        _source = AppPaths.ForRoot(Path.Combine(_root, "source"));
        _target = AppPaths.ForRoot(Path.Combine(_root, "target"));
    }

    public void Dispose()
    {
        _blobs.Dispose();
        try
        {
            Directory.Delete(_root, true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task Settings_saved_on_one_PC_replace_another_PCs_once_it_opens_again()
    {
        WriteSourcePc();
        WriteTargetPc();

        var copy = await Service(_source, "STUDIO-PC", Secrets(("destination-key:twitch", "live_abc"),
            ("cloud-library.msal", "source sign-in"), ("publish-key", "source publish key"))).SaveAsync(Password, CancellationToken.None);

        Assert.Equal(CloudAssetRole.Settings, copy.Role);
        Assert.Equal(CloudAssetKind.File, copy.Kind);
        Assert.StartsWith("Settings from STUDIO-PC ", copy.Name);
        Assert.EndsWith(".ssbackup", copy.Name);
        var stored = Assert.Single(_transport.Commits).Content;
        Assert.Equal(-1, stored.AsSpan().IndexOf("live_abc"u8));

        var target = Service(_target, "LAPTOP", Secrets());
        Assert.Equal(copy, Assert.Single(await target.ListAsync(CancellationToken.None)));
        await Assert.ThrowsAsync<SettingsPasswordException>(() => target.BringHereAsync(copy, "wrong horse", CancellationToken.None));
        Assert.False(target.RestoreWaiting);

        var manifest = await target.BringHereAsync(copy, Password, CancellationToken.None);
        Assert.Equal("STUDIO-PC", manifest.PcName);
        Assert.True(target.RestoreWaiting);
        Assert.Equal("light", Settings(_target)["theme"]!.GetValue<string>());

        var result = PendingSettingsRestore.ApplyIfWaiting(_target, new DateTimeOffset(2026, 12, 20, 21, 0, 0, TimeSpan.Zero));

        Assert.True(result!.Succeeded);
        Assert.False(target.RestoreWaiting);
        var settings = Settings(_target);
        Assert.Equal("dark", settings["theme"]!.GetValue<string>());
        Assert.Equal(300, settings["window"]!["left"]!.GetValue<int>());
        Assert.Equal(@"D:\laptop\obs64.exe", settings["obs"]!["obsPath"]!.GetValue<string>());
        Assert.Equal(4455, settings["obs"]!["port"]!.GetValue<int>());
        Assert.Null(settings["startWithWindows"]);

        var studio = JsonNode.Parse(File.ReadAllText(_target.StudioFile))!;
        Assert.Equal(Path.Combine(_target.MediaDir, "logo.png"), studio["logo"]!.GetValue<string>());
        Assert.Equal(_target.ObsPicturesDir.Replace('\\', '/') + "/frame.png", studio["frame"]!.GetValue<string>());
        Assert.Equal("https://example.com/keep", studio["link"]!.GetValue<string>());

        var scenes = WebAddressSecrets.RevealCollection((JsonObject)JsonNode.Parse(File.ReadAllText(_target.EngineScenesFile))!);
        Assert.Equal(WidgetLink, scenes["sources"]![0]!["settings"]!["url"]!.GetValue<string>());
        Assert.DoesNotContain(WidgetLink, File.ReadAllText(_target.EngineScenesFile));

        Assert.Equal([9, 9, 9], File.ReadAllBytes(Path.Combine(_target.MediaDir, "logo.png")));
        Assert.False(File.Exists(Path.Combine(_target.MediaDir, "old.png")));
        Assert.False(Directory.Exists(Path.Combine(_target.RecordingLibraryDir, "trash")));
        Assert.False(File.Exists(Path.Combine(_target.EngineDir, "import-ledger.json")));

        var secrets = SecretStore.Unprotect(File.ReadAllBytes(_target.SecretsFile));
        Assert.Equal("live_abc", secrets["destination-key:twitch"]);
        Assert.Equal("laptop sign-in", secrets["cloud-library.msal"]);
        Assert.False(secrets.ContainsKey("publish-key"));
        Assert.False(secrets.ContainsKey("destination-key:old"));

        var safety = Assert.Single(Directory.GetDirectories(_target.SettingsSafetyCopiesDir));
        Assert.Equal(result.SafetyCopy, safety);
        Assert.Equal("light", JsonNode.Parse(File.ReadAllText(Path.Combine(safety, "settings.json")))!["theme"]!.GetValue<string>());
        Assert.True(File.Exists(Path.Combine(safety, "media", "old.png")));
        Assert.True(File.Exists(Path.Combine(safety, "engine", "import-ledger.json")));
        Assert.Equal("laptop sign-in", SecretStore.Unprotect(File.ReadAllBytes(Path.Combine(safety, "secrets.dat")))["cloud-library.msal"]);

        Assert.Equal(result, target.TakeLastRestore());
        Assert.Null(target.TakeLastRestore());
    }

    [Fact]
    public async Task A_swap_that_fails_part_way_puts_this_PCs_settings_back()
    {
        WriteSourcePc();
        WriteTargetPc();
        var copy = await Service(_source, "STUDIO-PC", Secrets()).SaveAsync(Password, CancellationToken.None);
        await Service(_target, "LAPTOP", Secrets()).BringHereAsync(copy, Password, CancellationToken.None);
        var before = File.ReadAllText(_target.SettingsFile);

        SettingsRestoreResult? result;
        // A file held open in the media folder stops that folder from moving, after settings.json already has.
        using (new FileStream(Path.Combine(_target.MediaDir, "old.png"), FileMode.Open, FileAccess.Read, FileShare.None))
            result = PendingSettingsRestore.ApplyIfWaiting(_target, DateTimeOffset.Now);

        Assert.False(result!.Succeeded);
        Assert.Equal(before, File.ReadAllText(_target.SettingsFile));
        Assert.True(File.Exists(Path.Combine(_target.MediaDir, "old.png")));
        Assert.Equal("laptop sign-in", SecretStore.Unprotect(File.ReadAllBytes(_target.SecretsFile))["cloud-library.msal"]);
        Assert.False(PendingSettingsRestore.IsWaiting(_target));
        Assert.Empty(Directory.GetDirectories(_target.SettingsSafetyCopiesDir));
    }

    [Fact]
    public async Task A_library_without_its_update_is_named_before_anything_is_packed()
    {
        WriteSourcePc();
        _library.Supported = false;

        var problem = await Assert.ThrowsAsync<CloudLibraryException>(() =>
            Service(_source, "STUDIO-PC", Secrets()).SaveAsync(Password, CancellationToken.None));

        Assert.Equal(CloudLibraryClient.NeedsUpdate, problem.Message);
        Assert.Empty(_api.Requests);
    }

    [Theory]
    [InlineData("files/../secrets.dat")]
    [InlineData("files/obs-backups/settings.json")]
    [InlineData("files/recordings/trash/old.wav")]
    [InlineData("files/C:/Windows/win.ini")]
    public void A_copy_holding_anything_else_is_refused(string entry)
    {
        var zip = Path.Combine(_root, "bad.zip");
        Directory.CreateDirectory(_root);
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(archive.CreateEntry(SettingsPackage.ManifestEntry).Open()))
                writer.Write("""{"format":1,"pcName":"X","createdAt":"2026-12-20T00:00:00Z"}""");
            archive.CreateEntry(entry).Open().Dispose();
        }

        Assert.Throws<InvalidDataException>(() => SettingsPackage.Stage(zip, _target, _target.SettingsRestoreDir, CancellationToken.None));
        Assert.False(PendingSettingsRestore.IsWaiting(_target));
    }

    [Fact]
    public void Leftovers_of_a_copy_that_was_never_ready_are_thrown_away()
    {
        Directory.CreateDirectory(Path.Combine(_target.SettingsRestoreDir, PendingSettingsRestore.FilesFolder));
        File.WriteAllText(Path.Combine(_target.SettingsRestoreDir, PendingSettingsRestore.FilesFolder, "settings.json"), "{}");

        Assert.Null(PendingSettingsRestore.ApplyIfWaiting(_target, DateTimeOffset.Now));
        Assert.False(Directory.Exists(_target.SettingsRestoreDir));
        Assert.False(File.Exists(_target.SettingsFile));
    }

    [Fact]
    public void Only_the_newest_safety_copies_are_kept()
    {
        for (var day = 1; day <= PendingSettingsRestore.SafetyCopiesKept + 2; day++)
        {
            Directory.CreateDirectory(Path.Combine(_target.SettingsRestoreDir, PendingSettingsRestore.FilesFolder));
            File.WriteAllText(Path.Combine(_target.SettingsRestoreDir, PendingSettingsRestore.ReadyFile),
                """{"format":1,"pcName":"X","createdAt":"2026-12-20T00:00:00Z"}""");
            Directory.CreateDirectory(_target.RoamingRoot);
            File.WriteAllText(_target.SettingsFile, "{}");
            PendingSettingsRestore.ApplyIfWaiting(_target, new DateTimeOffset(2026, 12, day, 0, 0, 0, TimeSpan.Zero));
        }

        var kept = Directory.GetDirectories(_target.SettingsSafetyCopiesDir).Select(Path.GetFileName).Order().ToArray();
        Assert.Equal(["before-20261203-000000", "before-20261204-000000", "before-20261205-000000"], kept);
    }

    [Fact]
    public void A_copy_is_named_for_its_PC_and_time()
    {
        var at = new DateTimeOffset(2026, 12, 20, 21, 5, 0, TimeSpan.FromHours(-8));

        Assert.Equal("Settings from STUDIO-PC 2026-12-20 21.05.ssbackup", SettingsTransferService.CopyName("STUDIO-PC", at));
        Assert.Equal("Settings from a PC 2026-12-20 21.05.ssbackup", SettingsTransferService.CopyName("\u0001/\\ ", at));
        Assert.Null(CloudLibraryRules.Check(new StartUploadRequest
        {
            Kind = CloudAssetKind.File, Role = CloudAssetRole.Settings, MimeType = CloudFileFormats.SettingsBackup,
            Name = SettingsTransferService.CopyName(new string('x', 300), at), Bytes = 1, Sha256 = new string('a', 64),
        }));
    }

    private SettingsTransferService Service(AppPaths paths, string pc, IReadOnlyDictionary<string, string> secrets) => new(
        paths, _library, _library, new CloudUploader(_library, _transport, TimeProvider.System), new CloudDownloader(_library, _blobs),
        new FakeActivity(), () => Task.CompletedTask, () => secrets, NullLogger<SettingsTransferService>.Instance,
        pcName: pc, iterations: SettingsCipher.MinIterations);

    private static Dictionary<string, string> Secrets(params (string Name, string Value)[] values) =>
        values.ToDictionary(v => v.Name, v => v.Value);

    private static JsonNode Settings(AppPaths paths) => JsonNode.Parse(File.ReadAllText(paths.SettingsFile))!;

    private void WriteSourcePc()
    {
        Write(_source.SettingsFile, """
            {"schemaVersion":1,"theme":"dark","startWithWindows":true,"window":{"left":10},"obs":{"port":4455,"obsPath":"C:\\studio\\obs64.exe"}}
            """);
        Write(_source.StudioFile, new JsonObject
        {
            ["logo"] = Path.Combine(_source.MediaDir, "logo.png"),
            ["frame"] = _source.ObsPicturesDir.Replace('\\', '/') + "/frame.png",
            ["link"] = "https://example.com/keep",
        }.ToJsonString());
        var scenes = new JsonObject
        {
            ["name"] = "Stream Studio",
            ["sources"] = new JsonArray(new JsonObject { ["id"] = "browser_source", ["settings"] = new JsonObject { ["url"] = WidgetLink } }),
        };
        Write(_source.EngineScenesFile, WebAddressSecrets.ProtectCollection(scenes).ToJsonString());
        Write(Path.Combine(_source.MediaDir, "logo.png"), [9, 9, 9]);
        Write(Path.Combine(_source.ObsPicturesDir, "frame.png"), [7]);
        Write(_source.RecordingLibraryIndexFile, """{"recordings":[]}""");
        Write(Path.Combine(_source.RecordingLibraryDir, "trash", "old.wav"), [1]);
    }

    private void WriteTargetPc()
    {
        Write(_target.SettingsFile, """
            {"schemaVersion":1,"theme":"light","window":{"left":300},"obs":{"port":1,"obsPath":"D:\\laptop\\obs64.exe"}}
            """);
        Write(Path.Combine(_target.MediaDir, "old.png"), [1]);
        Write(Path.Combine(_target.EngineDir, "import-ledger.json"), "{}");
        Directory.CreateDirectory(_target.RoamingRoot);
        File.WriteAllBytes(_target.SecretsFile, SecretStore.Protect(Secrets(("cloud-library.msal", "laptop sign-in"), ("destination-key:old", "x"))));
    }

    private static void Write(string path, string text) => Write(path, System.Text.Encoding.UTF8.GetBytes(text));

    private static void Write(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    private sealed class SettingsLibrary(FakeLibraryApi api) : ICloudLibraryApi, ICloudSettingsLibrary
    {
        public bool Supported { get; set; } = true;

        public async Task<IReadOnlyList<CloudAsset>> ListSettingsAsync(CancellationToken cancellationToken)
        {
            if (!Supported) throw new CloudLibraryException(CloudProblemKind.NotReady, CloudLibraryClient.NeedsUpdate);
            return (await api.ListAsync(cancellationToken)).Assets.Where(a => a.Role == CloudAssetRole.Settings).ToArray();
        }

        public Task<CloudLibraryListing> ListAsync(CancellationToken cancellationToken) => api.ListAsync(cancellationToken);
        public Task<StartUploadResponse> StartUploadAsync(StartUploadRequest request, CancellationToken cancellationToken) => api.StartUploadAsync(request, cancellationToken);
        public Task<TransferGrant> RefreshUploadGrantAsync(string assetId, CancellationToken cancellationToken) => api.RefreshUploadGrantAsync(assetId, cancellationToken);
        public Task<CloudAsset> CompleteUploadAsync(string assetId, CancellationToken cancellationToken) => api.CompleteUploadAsync(assetId, cancellationToken);
        public Task DeleteAsync(string assetId, CancellationToken cancellationToken) => api.DeleteAsync(assetId, cancellationToken);

        public Task<TransferGrant> DownloadGrantAsync(string assetId, CancellationToken cancellationToken) => Task.FromResult(new TransferGrant
        {
            AssetId = assetId,
            AssetVersion = 2,
            Url = $"https://account.blob.core.windows.net/library/assets/{assetId}/v2.ssbackup?sig=r",
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(1),
        });
    }

    private sealed class Blobs(FakeBlockTransport transport) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var id = request.RequestUri!.Segments[^2].TrimEnd('/');
            var file = transport.Commits.Last(c => c.AssetId == id);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(file.Content) });
        }
    }
}
