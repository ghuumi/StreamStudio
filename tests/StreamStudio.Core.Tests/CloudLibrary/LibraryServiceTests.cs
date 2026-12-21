using Microsoft.Extensions.Time.Testing;
using StreamStudio.CloudLibrary;
using System.Text.Json;

namespace StreamStudio.Core.Tests.CloudLibrary;

public sealed class LibraryServiceTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero));
    private readonly MemoryCatalog _catalog = new();
    private readonly MemoryStore _store = new();

    private LibraryService Service() => new(_catalog, _store, _clock);

    private static StartUploadRequest Request(long bytes = 1000, string? sha = null) => new()
    {
        Kind = CloudAssetKind.Video,
        Role = CloudAssetRole.Recording,
        Name = "Stream.mp4",
        MimeType = "video/mp4",
        Bytes = bytes,
        Sha256 = sha ?? new string('a', 64)
    };

    [Fact]
    public async Task Start_reserves_space_and_grants_a_write_address_for_one_blob()
    {
        var started = await Service().StartAsync(Request(), CancellationToken.None);

        Assert.Equal(CloudAssetState.Pending, started.Asset.State);
        Assert.NotNull(started.Grant);
        Assert.Contains($"assets/{started.Asset.AssetId}/v2.mp4", started.Grant!.Url);
        Assert.Equal(_clock.GetUtcNow() + CloudLibraryRules.GrantLifetime, started.Grant.ExpiresAt);
        Assert.Equal(1000, (await Service().ListAsync(CancellationToken.None)).UsedBytes);
    }

    [Theory]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Clip, "video/mp4", "Clip.mp4", ".mp4")]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Reel, "video/mp4", "Reel.mp4", ".mp4")]
    [InlineData(CloudAssetKind.Audio, CloudAssetRole.Sound, "audio/mpeg", "Cheer.mp3", ".mp3")]
    [InlineData(CloudAssetKind.Image, CloudAssetRole.Artwork, "image/png", "Logo.png", ".png")]
    [InlineData(CloudAssetKind.Image, CloudAssetRole.Artwork, "image/jpeg", "Photo.jpeg", ".jpg")]
    [InlineData(CloudAssetKind.Image, CloudAssetRole.Artwork, "image/gif", "Wave.gif", ".gif")]
    public async Task Every_kind_of_file_is_stored_under_a_name_that_ends_with_its_format(
        CloudAssetKind kind, CloudAssetRole role, string mime, string name, string extension)
    {
        var started = await Service().StartAsync(Request() with { Kind = kind, Role = role, MimeType = mime, Name = name }, CancellationToken.None);

        Assert.Equal(2, started.Asset.AssetVersion);
        Assert.EndsWith($"assets/{started.Asset.AssetId}/v2{extension}", started.Grant!.Url);
    }

    [Fact]
    public async Task A_file_stored_before_the_formats_were_kept_to_is_still_read_by_its_old_name()
    {
        var legacy = new CloudAsset
        {
            AssetId = new string('c', 32),
            AssetVersion = 1,
            Kind = CloudAssetKind.Video,
            Role = CloudAssetRole.Recording,
            Name = "Old stream.mp4",
            MimeType = "video/mp4",
            Bytes = 1000,
            Sha256 = new string('d', 64),
            State = CloudAssetState.Committed,
            CreatedAt = _clock.GetUtcNow()
        };
        await _catalog.UpdateAsync(assets =>
        {
            assets.Add(legacy);
            return 0;
        }, CancellationToken.None);
        _store.Lengths[$"assets/{legacy.AssetId}/v1"] = 1000;

        var grant = await Service().DownloadAsync(legacy.AssetId, CancellationToken.None);
        Assert.Equal($"read:assets/{legacy.AssetId}/v1", grant.Url);

        await Service().DeleteAsync(legacy.AssetId, CancellationToken.None);
        Assert.Empty(_store.Lengths);
    }

    [Fact]
    public async Task Start_refuses_a_file_that_would_pass_the_one_terabyte_limit()
    {
        var service = Service();
        for (var i = 1; i <= 16; i++)
            await service.StartAsync(Request(CloudLibraryRules.MaxAssetBytes, i.ToString("x64")), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<LibraryException>(() =>
            service.StartAsync(Request(1, 17.ToString("x64")), CancellationToken.None));
        Assert.Equal(CloudProblemKind.OverLimit, ex.Kind);
    }

    [Fact]
    public async Task Start_for_the_same_file_resumes_the_same_asset_instead_of_spending_space_twice()
    {
        var first = await Service().StartAsync(Request(), CancellationToken.None);
        var second = await Service().StartAsync(Request(), CancellationToken.None);

        Assert.Equal(first.Asset.AssetId, second.Asset.AssetId);
        Assert.Equal(1000, (await Service().ListAsync(CancellationToken.None)).UsedBytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Starting_the_same_sound_with_a_new_name_renames_the_cloud_asset_without_reuploading(bool committed)
    {
        var request = Request() with { Kind = CloudAssetKind.Audio, Role = CloudAssetRole.Sound, MimeType = "audio/mpeg", Name = "Airhorn.mp3" };
        var first = await Service().StartAsync(request, CancellationToken.None);
        if (committed)
        {
            _store.Lengths[CloudLibraryRules.BlobName(first.Asset)] = request.Bytes;
            await Service().CompleteAsync(first.Asset.AssetId, CancellationToken.None);
        }

        var renamed = await Service().StartAsync(request with { Name = "Bigger airhorn.mp3" }, CancellationToken.None);
        Assert.Equal(first.Asset.AssetId, renamed.Asset.AssetId);
        Assert.Equal("Bigger airhorn.mp3", renamed.Asset.Name);
        Assert.Equal(committed ? null : first.Grant, renamed.Grant);
        Assert.Equal(renamed.Asset, Assert.Single((await Service().ListAsync(CancellationToken.None)).Assets));
    }

    [Theory]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Recording, "video/mp4", "Stream.mp4", "Other.mp4", false)]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Recording, "video/mp4", "Stream.mp4", "Other.mp4", true)]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Clip, "video/mp4", "Clip.mp4", "Other.mp4", false)]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Clip, "video/mp4", "Clip.mp4", "Other.mp4", true)]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Reel, "video/mp4", "Reel.mp4", "Other.mp4", false)]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Reel, "video/mp4", "Reel.mp4", "Other.mp4", true)]
    [InlineData(CloudAssetKind.Image, CloudAssetRole.Artwork, "image/png", "Logo.png", "Other.png", false)]
    [InlineData(CloudAssetKind.Image, CloudAssetRole.Artwork, "image/png", "Logo.png", "Other.png", true)]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Artwork, "video/mp4", "Logo.mp4", "Other.mp4", false)]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Artwork, "video/mp4", "Logo.mp4", "Other.mp4", true)]
    public async Task Starting_the_same_non_sound_with_a_new_name_preserves_the_cloud_asset_name(
        CloudAssetKind kind, CloudAssetRole role, string mime, string name, string newName, bool committed)
    {
        var request = Request() with { Kind = kind, Role = role, MimeType = mime, Name = name };
        var first = await Service().StartAsync(request, CancellationToken.None);
        if (committed)
        {
            _store.Lengths[CloudLibraryRules.BlobName(first.Asset)] = request.Bytes;
            await Service().CompleteAsync(first.Asset.AssetId, CancellationToken.None);
        }

        var same = await Service().StartAsync(request with { Name = newName }, CancellationToken.None);

        Assert.Equal(first.Asset.AssetId, same.Asset.AssetId);
        Assert.Equal(name, same.Asset.Name);
        Assert.Equal(committed ? null : first.Grant, same.Grant);
        Assert.Equal(same.Asset, Assert.Single((await Service().ListAsync(CancellationToken.None)).Assets));
    }

    [Fact]
    public async Task Starting_the_same_deduplicated_reel_keeps_its_original_name()
    {
        var request = Request() with { Kind = CloudAssetKind.Video, Role = CloudAssetRole.Reel, MimeType = "video/mp4", Name = "Clip.mp4" };
        var first = await Service().StartAsync(request, CancellationToken.None);
        _store.Lengths[$"assets/{first.Asset.AssetId}/v2.mp4"] = request.Bytes;
        await Service().CompleteAsync(first.Asset.AssetId, CancellationToken.None);

        var second = await Service().StartAsync(request with { Name = "Different.mp4" }, CancellationToken.None);

        Assert.Equal("Clip.mp4", second.Asset.Name);
    }

    [Fact]
    public async Task Start_rejects_unsupported_formats_and_mismatched_roles()
    {
        var service = Service();
        await Assert.ThrowsAsync<LibraryException>(() => service.StartAsync(Request() with { MimeType = "application/x-msdownload" }, CancellationToken.None));
        await Assert.ThrowsAsync<LibraryException>(() => service.StartAsync(Request() with { Role = CloudAssetRole.Sound }, CancellationToken.None));
        await Assert.ThrowsAsync<LibraryException>(() => service.StartAsync(Request() with
        {
            Kind = CloudAssetKind.Audio, Role = CloudAssetRole.Reel, MimeType = "audio/mpeg", Name = "Sound.mp3"
        }, CancellationToken.None));
        await Assert.ThrowsAsync<LibraryException>(() => service.StartAsync(Request() with { Sha256 = "nothex" }, CancellationToken.None));
        await Assert.ThrowsAsync<LibraryException>(() => service.StartAsync(Request(CloudLibraryRules.MaxAssetBytes + 1), CancellationToken.None));
    }

    [Theory]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Artwork, "video/webm", "Sticker.webm")]
    [InlineData(CloudAssetKind.Audio, CloudAssetRole.Sound, "audio/wav", "Cheer.wav")]
    [InlineData(CloudAssetKind.Audio, CloudAssetRole.Sound, "audio/ogg", "Cheer.ogg")]
    [InlineData(CloudAssetKind.Image, CloudAssetRole.Artwork, "image/webp", "Logo.webp")]
    [InlineData(CloudAssetKind.Video, CloudAssetRole.Recording, "video/mp4", "Stream.mov")]
    [InlineData(CloudAssetKind.Audio, CloudAssetRole.Sound, "audio/mpeg", "Cheer.wav")]
    [InlineData(CloudAssetKind.Image, CloudAssetRole.Artwork, "image/png", "Logo")]
    public async Task Start_only_takes_the_formats_the_library_keeps_under_a_name_that_says_so(
        CloudAssetKind kind, CloudAssetRole role, string mime, string name)
    {
        var ex = await Assert.ThrowsAsync<LibraryException>(() =>
            Service().StartAsync(Request() with { Kind = kind, Role = role, MimeType = mime, Name = name }, CancellationToken.None));

        Assert.Equal(CloudProblemKind.Invalid, ex.Kind);
        Assert.Empty((await Service().ListAsync(CancellationToken.None)).Assets);
    }

    [Fact]
    public async Task Complete_seals_the_object_and_commits_when_the_length_matches()
    {
        var service = Service();
        var started = await service.StartAsync(Request(), CancellationToken.None);
        _store.Lengths[CloudLibraryRules.BlobName(started.Asset)] = 1000;

        var done = await service.CompleteAsync(started.Asset.AssetId, CancellationToken.None);

        Assert.Equal(CloudAssetState.Committed, done.State);
        Assert.Contains(CloudLibraryRules.BlobName(started.Asset), _store.Sealed);
        Assert.Null((await service.StartAsync(Request(), CancellationToken.None)).Grant);
    }

    [Fact]
    public async Task Reels_complete_resume_download_and_delete_without_changing_other_roles()
    {
        var service = Service();
        var request = Request() with { Role = CloudAssetRole.Reel };
        var reel = await service.StartAsync(request, CancellationToken.None);
        var recording = await service.StartAsync(Request(), CancellationToken.None);
        Assert.NotEqual(recording.Asset.AssetId, reel.Asset.AssetId);
        Assert.Equal(reel.Grant, await service.RegrantAsync(reel.Asset.AssetId, CancellationToken.None));
        _store.Lengths[CloudLibraryRules.BlobName(reel.Asset)] = request.Bytes;

        var committed = await service.CompleteAsync(reel.Asset.AssetId, CancellationToken.None);

        Assert.Equal(CloudAssetRole.Reel, committed.Role);
        Assert.Null((await service.StartAsync(request, CancellationToken.None)).Grant);
        Assert.Equal($"read:{CloudLibraryRules.BlobName(reel.Asset)}",
            (await service.DownloadAsync(reel.Asset.AssetId, CancellationToken.None)).Url);
        await service.DeleteAsync(reel.Asset.AssetId, CancellationToken.None);
        Assert.Equal(recording.Asset, Assert.Single((await service.ListAsync(CancellationToken.None)).Assets));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reels_are_projected_for_legacy_clients_without_rewriting_the_catalog(bool supportsReels)
    {
        var service = Service();
        var started = await service.StartAsync(Request() with { Role = CloudAssetRole.Reel }, CancellationToken.None);
        var recording = await service.StartAsync(Request(), CancellationToken.None);
        var listing = await service.ListAsync(CancellationToken.None);
        var expected = supportsReels ? CloudAssetRole.Reel : CloudAssetRole.Export;

        var uploadResponse = Assert.IsType<StartUploadResponse>(LibraryFunctions.ResponseForClient(started, supportsReels));
        var listResponse = Assert.IsType<CloudLibraryListing>(LibraryFunctions.ResponseForClient(listing, supportsReels));
        var assetResponse = Assert.IsType<CloudAsset>(LibraryFunctions.ResponseForClient(started.Asset, supportsReels));

        Assert.All(new[] { uploadResponse.Asset, listResponse.Assets[0], assetResponse }, asset =>
        {
            Assert.Equal(expected, asset.Role);
            Assert.Equal(!supportsReels, asset.ReadOnly);
        });
        Assert.Equal(started.Grant, uploadResponse.Grant);
        Assert.Equal(listing.UsedBytes, listResponse.UsedBytes);
        Assert.Equal(listing.LimitBytes, listResponse.LimitBytes);
        Assert.Equal(recording.Asset, listResponse.Assets[1]);
        var json = JsonSerializer.Serialize(listResponse, CloudLibraryJson.Options);
        Assert.Contains(supportsReels ? "\"role\":\"reel\"" : "\"role\":\"export\"", json);
        Assert.Equal(listResponse.Assets, JsonSerializer.Deserialize<CloudLibraryListing>(json, CloudLibraryJson.Options)!.Assets);
        Assert.Equal(CloudAssetRole.Reel, (await service.ListAsync(CancellationToken.None)).Assets[0].Role);
        Assert.False(started.Asset.ReadOnly);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("something-else", false)]
    [InlineData("not-reels", false)]
    [InlineData("reels", true)]
    [InlineData("other, REELS ", true)]
    public void Reels_require_an_explicit_capability(string value, bool expected) =>
        Assert.Equal(expected, CloudLibraryCapabilities.SupportsReels([value]));

    [Theory]
    [InlineData("reels", false)]
    [InlineData("reels,settings", true)]
    [InlineData(" SETTINGS ", true)]
    [InlineData("settingsx", false)]
    public void Settings_copies_require_their_own_capability(string value, bool expected) =>
        Assert.Equal(expected, CloudLibraryCapabilities.SupportsSettings([value]));

    [Fact]
    public async Task Settings_copies_are_stored_as_files_and_hidden_from_apps_that_cant_read_them()
    {
        var service = Service();
        var request = Request() with
        {
            Kind = CloudAssetKind.File, Role = CloudAssetRole.Settings, MimeType = CloudFileFormats.SettingsBackup,
            Name = "Settings from STUDIO 2026-12-20 21.05.ssbackup",
        };
        var settings = await service.StartAsync(request, CancellationToken.None);
        var recording = await service.StartAsync(Request(), CancellationToken.None);
        var listing = await service.ListAsync(CancellationToken.None);

        Assert.EndsWith($"assets/{settings.Asset.AssetId}/v2.ssbackup", settings.Grant!.Url);
        await Assert.ThrowsAsync<LibraryException>(() => service.StartAsync(request with { Kind = CloudAssetKind.Video, Sha256 = new string('b', 64) }, CancellationToken.None));
        await Assert.ThrowsAsync<LibraryException>(() => service.StartAsync(request with { Role = CloudAssetRole.Recording, Sha256 = new string('b', 64) }, CancellationToken.None));

        var older = Assert.IsType<CloudLibraryListing>(LibraryFunctions.ResponseForClient(listing, supportsReels: true));
        Assert.Equal(recording.Asset, Assert.Single(older.Assets));
        Assert.Equal(listing.UsedBytes, older.UsedBytes);
        Assert.DoesNotContain("settings", JsonSerializer.Serialize(older, CloudLibraryJson.Options));

        var newer = Assert.IsType<CloudLibraryListing>(LibraryFunctions.ResponseForClient(listing, supportsReels: true, supportsSettings: true));
        Assert.Equal(listing.Assets, newer.Assets);
    }

    [Fact]
    public async Task Complete_before_the_bytes_arrive_is_not_ready_and_a_wrong_length_is_thrown_away()
    {
        var service = Service();
        var started = await service.StartAsync(Request(), CancellationToken.None);
        var name = CloudLibraryRules.BlobName(started.Asset);

        Assert.Equal(CloudProblemKind.NotReady,
            (await Assert.ThrowsAsync<LibraryException>(() => service.CompleteAsync(started.Asset.AssetId, CancellationToken.None))).Kind);

        _store.Lengths[name] = 999;
        Assert.Equal(CloudProblemKind.Invalid,
            (await Assert.ThrowsAsync<LibraryException>(() => service.CompleteAsync(started.Asset.AssetId, CancellationToken.None))).Kind);
        Assert.DoesNotContain(name, _store.Lengths.Keys);
    }

    [Fact]
    public async Task Download_is_only_for_finished_files_and_Delete_frees_the_space()
    {
        var service = Service();
        var started = await service.StartAsync(Request(), CancellationToken.None);
        var id = started.Asset.AssetId;
        await Assert.ThrowsAsync<LibraryException>(() => service.DownloadAsync(id, CancellationToken.None));

        _store.Lengths[CloudLibraryRules.BlobName(started.Asset)] = 1000;
        await service.CompleteAsync(id, CancellationToken.None);
        Assert.StartsWith("read:", (await service.DownloadAsync(id, CancellationToken.None)).Url);

        await service.DeleteAsync(id, CancellationToken.None);
        Assert.Equal(0, (await service.ListAsync(CancellationToken.None)).UsedBytes);
        Assert.Empty(_store.Lengths);
    }

    [Fact]
    public async Task Unfinished_uploads_give_their_space_back_after_the_reservation_expires()
    {
        var service = Service();
        await service.StartAsync(Request(), CancellationToken.None);
        _clock.Advance(CloudLibraryRules.ReservationLifetime + TimeSpan.FromMinutes(1));

        var listing = await service.ListAsync(CancellationToken.None);

        Assert.Empty(listing.Assets);
        Assert.Equal(0, listing.UsedBytes);
    }

    [Fact]
    public async Task Ids_that_are_not_asset_ids_never_reach_the_store()
    {
        var ex = await Assert.ThrowsAsync<LibraryException>(() => Service().DownloadAsync("../../secret", CancellationToken.None));
        Assert.Equal(CloudProblemKind.Invalid, ex.Kind);
    }

    internal sealed class MemoryCatalog : ILibraryCatalog
    {
        private List<CloudAsset> _assets = [];

        public Task<IReadOnlyList<CloudAsset>> ReadAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CloudAsset>>(_assets.ToList());

        public Task<string> ReadOnlyBlobNameAsync(string assetId, CancellationToken cancellationToken) =>
            throw new LibraryException(CloudProblemKind.NotFound, "That file isn't in the library.");

        public Task<T> UpdateAsync<T>(Func<List<CloudAsset>, T> change, CancellationToken cancellationToken)
        {
            var copy = _assets.ToList();
            var result = change(copy);
            _assets = copy;
            return Task.FromResult(result);
        }
    }

    internal sealed class MemoryStore : IObjectStore
    {
        public Dictionary<string, long> Lengths { get; } = [];

        public HashSet<string> Sealed { get; } = [];

        public Task<string> WriteUrlAsync(string blobName, DateTimeOffset expiresAt, CancellationToken cancellationToken) =>
            Task.FromResult($"write:{blobName}");

        public Task<string> ReadUrlAsync(string blobName, DateTimeOffset expiresAt, CancellationToken cancellationToken) =>
            Task.FromResult($"read:{blobName}");

        public Task<long?> LengthAsync(string blobName, CancellationToken cancellationToken) =>
            Task.FromResult(Lengths.TryGetValue(blobName, out var length) ? length : (long?)null);

        public Task SealAsync(string blobName, CancellationToken cancellationToken)
        {
            Sealed.Add(blobName);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(string blobName, CancellationToken cancellationToken)
        {
            Lengths.Remove(blobName);
            Sealed.Remove(blobName);
            return Task.CompletedTask;
        }
    }
}
