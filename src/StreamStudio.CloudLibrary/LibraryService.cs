namespace StreamStudio.CloudLibrary;

/// <summary>What the library does, apart from HTTP and Azure, so the rules can be tested alone. Only the signed-in owner
/// reaches it: the caller has already been checked.</summary>
internal sealed class LibraryService(ILibraryCatalog catalog, IObjectStore store, TimeProvider clock)
{
    // Version 2 keeps each file in an object whose name ends with its format ("v2.mp4"). Files stored as version 1 are still read the old way.
    private const int Version = 2;

    public async Task<CloudLibraryListing> ListAsync(CancellationToken cancellationToken)
    {
        await PurgeExpiredAsync(cancellationToken);
        return Listing(await catalog.ReadAsync(cancellationToken));
    }

    public async Task<StartUploadResponse> StartAsync(StartUploadRequest? request, CancellationToken cancellationToken)
    {
        if (CloudLibraryRules.Check(request) is { } problem) throw new LibraryException(CloudProblemKind.Invalid, problem);
        await PurgeExpiredAsync(cancellationToken);

        var now = clock.GetUtcNow();
        var asset = await catalog.UpdateAsync(assets =>
        {
            // The same file asked for again: carry on with it rather than spend the space twice.
            var same = assets.FirstOrDefault(a => a.Sha256 == request!.Sha256 && a.Bytes == request.Bytes
                && a.Role == request.Role && a.Kind == request.Kind);
            if (same is not null)
            {
                if (same.Role == CloudAssetRole.Sound && !same.ReadOnly && same.Name != request!.Name.Trim())
                {
                    var index = assets.IndexOf(same);
                    assets[index] = same with { Name = request.Name.Trim() };
                    return assets[index];
                }
                return same;
            }

            if (assets.Count >= CloudLibraryRules.MaxAssets)
                throw new LibraryException(CloudProblemKind.OverLimit, "The library has too many files.");
            if (Used(assets) + request!.Bytes > CloudLibraryRules.LimitBytes)
                throw new LibraryException(CloudProblemKind.OverLimit, "There isn't enough room left in the library.");

            var created = new CloudAsset
            {
                AssetId = Guid.NewGuid().ToString("N"),
                AssetVersion = Version,
                Kind = request.Kind,
                Role = request.Role,
                Name = request.Name.Trim(),
                MimeType = request.MimeType,
                Bytes = request.Bytes,
                Sha256 = request.Sha256,
                State = CloudAssetState.Pending,
                CreatedAt = now
            };
            assets.Add(created);
            return created;
        }, cancellationToken);

        return new StartUploadResponse
        {
            Asset = asset,
            Grant = asset.State == CloudAssetState.Pending ? await WriteGrantAsync(asset, cancellationToken) : null
        };
    }

    public async Task<TransferGrant> RegrantAsync(string assetId, CancellationToken cancellationToken)
    {
        var asset = await FindAsync(assetId, cancellationToken);
        RequireOwned(asset);
        if (asset.State != CloudAssetState.Pending)
            throw new LibraryException(CloudProblemKind.Invalid, "That file has already been uploaded.");
        return await WriteGrantAsync(asset, cancellationToken);
    }

    public async Task<CloudAsset> CompleteAsync(string assetId, CancellationToken cancellationToken)
    {
        var asset = await FindAsync(assetId, cancellationToken);
        RequireOwned(asset);
        if (asset.State == CloudAssetState.Committed) return asset;

        var name = CloudLibraryRules.BlobName(asset);
        var length = await store.LengthAsync(name, cancellationToken)
            ?? throw new LibraryException(CloudProblemKind.NotReady, "The upload hasn't finished yet.");
        if (length != asset.Bytes)
        {
            await store.DeleteAsync(name, cancellationToken);
            throw new LibraryException(CloudProblemKind.Invalid, "The uploaded file isn't the size it should be. Send it again.");
        }

        await store.SealAsync(name, cancellationToken);
        return await catalog.UpdateAsync(assets =>
        {
            var index = assets.FindIndex(a => a.AssetId == assetId);
            if (index < 0) throw new LibraryException(CloudProblemKind.NotFound, "That file isn't in the library.");
            return assets[index] = assets[index] with { State = CloudAssetState.Committed };
        }, cancellationToken);
    }

    public async Task<TransferGrant> DownloadAsync(string assetId, CancellationToken cancellationToken)
    {
        var asset = await FindAsync(assetId, cancellationToken);
        if (asset.State != CloudAssetState.Committed)
            throw new LibraryException(CloudProblemKind.NotReady, "That file hasn't finished uploading.");

        var expires = clock.GetUtcNow() + CloudLibraryRules.GrantLifetime;
        var blobName = asset.ReadOnly
            ? await catalog.ReadOnlyBlobNameAsync(assetId, cancellationToken)
            : CloudLibraryRules.BlobName(asset);
        return new TransferGrant
        {
            AssetId = asset.AssetId,
            AssetVersion = asset.AssetVersion,
            Url = await store.ReadUrlAsync(blobName, expires, cancellationToken),
            ExpiresAt = expires
        };
    }

    public async Task DeleteAsync(string assetId, CancellationToken cancellationToken)
    {
        var asset = await FindAsync(assetId, cancellationToken);
        RequireOwned(asset);
        // The bytes go first: if this fails the entry stays and the delete can be tried again.
        await store.DeleteAsync(CloudLibraryRules.BlobName(asset), cancellationToken);
        await catalog.UpdateAsync(assets => assets.RemoveAll(a => a.AssetId == assetId), cancellationToken);
    }

    private async Task<TransferGrant> WriteGrantAsync(CloudAsset asset, CancellationToken cancellationToken)
    {
        var expires = clock.GetUtcNow() + CloudLibraryRules.GrantLifetime;
        return new TransferGrant
        {
            AssetId = asset.AssetId,
            AssetVersion = asset.AssetVersion,
            Url = await store.WriteUrlAsync(CloudLibraryRules.BlobName(asset), expires, cancellationToken),
            ExpiresAt = expires
        };
    }

    private async Task<CloudAsset> FindAsync(string assetId, CancellationToken cancellationToken)
    {
        if (!CloudLibraryRules.IsAssetId(assetId)) throw new LibraryException(CloudProblemKind.Invalid, "That file name isn't valid.");
        return (await catalog.ReadAsync(cancellationToken)).FirstOrDefault(a => a.AssetId == assetId)
            ?? throw new LibraryException(CloudProblemKind.NotFound, "That file isn't in the library.");
    }

    /// <summary>Gives back the space of uploads that were started and never finished.</summary>
    private async Task PurgeExpiredAsync(CancellationToken cancellationToken)
    {
        var cutoff = clock.GetUtcNow() - CloudLibraryRules.ReservationLifetime;
        var expired = await catalog.UpdateAsync(
            assets => assets.Where(a => a.State == CloudAssetState.Pending && a.CreatedAt < cutoff).ToList(), cancellationToken);
        foreach (var asset in expired)
        {
            await store.DeleteAsync(CloudLibraryRules.BlobName(asset), cancellationToken);
            await catalog.UpdateAsync(assets => assets.RemoveAll(a => a.AssetId == asset.AssetId && a.State == CloudAssetState.Pending),
                cancellationToken);
        }
    }

    private static long Used(IEnumerable<CloudAsset> assets) => assets.Sum(a => a.Bytes);

    private static void RequireOwned(CloudAsset asset)
    {
        if (asset.ReadOnly)
            throw new LibraryException(CloudProblemKind.Invalid, "That file belongs to ReelForge and can't be changed here.");
    }

    private static CloudLibraryListing Listing(IReadOnlyList<CloudAsset> assets) => new()
    {
        Assets = assets,
        UsedBytes = Used(assets),
        LimitBytes = CloudLibraryRules.LimitBytes
    };
}
