using StreamStudio.CloudLibrary;

namespace StreamStudio.Core.CloudLibrary;

/// <summary>The library calls, aimed at whichever library is set up right now. Until one is, every call says so in plain words.</summary>
public sealed class ConfiguredCloudLibraryApi(ICloudAccountStore accounts, ICloudTokenProvider tokens) : ICloudLibraryApi, ICloudLibraryLister, ICloudSettingsLibrary, IDisposable
{
    private readonly Lock _gate = new();
    private CloudLibraryClient? _client;
    private HttpClient? _http;
    private string? _key;

    public Task<CloudLibraryListing> ListAsync(CancellationToken cancellationToken) => Client().ListAsync(cancellationToken);

    public Task<IReadOnlyList<CloudAsset>> ListSettingsAsync(CancellationToken cancellationToken) => Client().ListSettingsAsync(cancellationToken);

    public Task<CloudLibraryListing> ListQuietlyAsync(CancellationToken cancellationToken) => Client().ListQuietlyAsync(cancellationToken);

    public Task<StartUploadResponse> StartUploadAsync(StartUploadRequest request, CancellationToken cancellationToken) => Client().StartUploadAsync(request, cancellationToken);

    public Task<TransferGrant> RefreshUploadGrantAsync(string assetId, CancellationToken cancellationToken) => Client().RefreshUploadGrantAsync(assetId, cancellationToken);

    public Task<CloudAsset> CompleteUploadAsync(string assetId, CancellationToken cancellationToken) => Client().CompleteUploadAsync(assetId, cancellationToken);

    public Task<TransferGrant> DownloadGrantAsync(string assetId, CancellationToken cancellationToken) => Client().DownloadGrantAsync(assetId, cancellationToken);

    public Task DeleteAsync(string assetId, CancellationToken cancellationToken) => Client().DeleteAsync(assetId, cancellationToken);

    public void Dispose() => _http?.Dispose();

    private CloudLibraryClient Client()
    {
        var account = accounts.Current;
        if (!account.IsComplete)
            throw new CloudLibraryException(CloudProblemKind.SignInRequired, "Set up your cloud library first.");

        lock (_gate)
        {
            if (_client is null || _key != account.ServiceAddress)
            {
                _http?.Dispose();
                _http = CloudLibraryClient.CreateHttpClient(account.ServiceUri);
                _client = new CloudLibraryClient(_http, tokens);
                _key = account.ServiceAddress;
            }

            return _client;
        }
    }
}
