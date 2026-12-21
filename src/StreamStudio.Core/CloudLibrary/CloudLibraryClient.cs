using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using StreamStudio.CloudLibrary;

namespace StreamStudio.Core.CloudLibrary;

/// <summary>Talks to the cloud library service. Only HTTPS, never follows a redirect (so the sign-in token can't be sent
/// anywhere else), and checks that every signed address points at Azure storage before it is used.</summary>
public sealed class CloudLibraryClient : ICloudLibraryApi, ICloudLibraryLister, ICloudSettingsLibrary
{
    /// <summary>Said when the library is older than settings copies. It names the update to run, with no technical words.</summary>
    public const string NeedsUpdate = "Your library needs its latest update before it can keep your settings. Run the library setup again with -Update.";

    private const string WithSettings = CloudLibraryCapabilities.Reels + "," + CloudLibraryCapabilities.Settings;

    private readonly HttpClient _http;
    private readonly ICloudTokenProvider _tokens;

    public CloudLibraryClient(HttpClient http, ICloudTokenProvider tokens)
    {
        if (http.BaseAddress is not { Scheme: "https" } baseAddress || baseAddress.Host.EndsWith('.'))
            throw new ArgumentException("The library service address must be HTTPS.", nameof(http));
        _http = http;
        _tokens = tokens;
    }

    /// <summary>A client with no redirects and no cookies, for the library service at <paramref name="serviceAddress"/>.</summary>
    public static HttpClient CreateHttpClient(Uri serviceAddress) =>
        new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = serviceAddress,
            Timeout = TimeSpan.FromSeconds(60)
        };

    public Task<CloudLibraryListing> ListAsync(CancellationToken cancellationToken) =>
        SendAsync<CloudLibraryListing>(HttpMethod.Get, "library/assets", null, cancellationToken);

    public Task<CloudLibraryListing> ListQuietlyAsync(CancellationToken cancellationToken) =>
        SendAsync<CloudLibraryListing>(HttpMethod.Get, "library/assets", null, cancellationToken, quiet: true);

    public async Task<StartUploadResponse> StartUploadAsync(StartUploadRequest request, CancellationToken cancellationToken)
    {
        var response = await SendAsync<StartUploadResponse>(HttpMethod.Post, "library/uploads", request, cancellationToken);
        if (response.Grant is not null) CloudGrantUrl.Require(response.Grant.Url);
        return response;
    }

    public async Task<TransferGrant> RefreshUploadGrantAsync(string assetId, CancellationToken cancellationToken)
    {
        var grant = await SendAsync<TransferGrant>(HttpMethod.Post, $"library/assets/{Segment(assetId)}/upload-grant", null, cancellationToken);
        CloudGrantUrl.Require(grant.Url);
        return grant;
    }

    public Task<CloudAsset> CompleteUploadAsync(string assetId, CancellationToken cancellationToken) =>
        SendAsync<CloudAsset>(HttpMethod.Post, $"library/assets/{Segment(assetId)}/complete", null, cancellationToken);

    public async Task<TransferGrant> DownloadGrantAsync(string assetId, CancellationToken cancellationToken)
    {
        var grant = await SendAsync<TransferGrant>(HttpMethod.Post, $"library/assets/{Segment(assetId)}/download-grant", null, cancellationToken);
        CloudGrantUrl.Require(grant.Url);
        return grant;
    }

    public async Task DeleteAsync(string assetId, CancellationToken cancellationToken) =>
        await SendAsync<object>(HttpMethod.Delete, $"library/assets/{Segment(assetId)}", null, cancellationToken);

    public async Task<IReadOnlyList<CloudAsset>> ListSettingsAsync(CancellationToken cancellationToken)
    {
        var supported = false;
        var listing = await SendAsync<CloudLibraryListing>(HttpMethod.Get, "library/assets", null, cancellationToken,
            capabilities: WithSettings,
            answered: response => supported = response.Headers.TryGetValues(CloudLibraryCapabilities.HeaderName, out var values)
                && CloudLibraryCapabilities.SupportsSettings(values));
        if (!supported) throw new CloudLibraryException(CloudProblemKind.NotReady, NeedsUpdate);
        return listing.Assets.Where(a => a.Role == CloudAssetRole.Settings && !a.ReadOnly).ToArray();
    }

    private static string Segment(string assetId) =>
        CloudLibraryRules.IsAssetId(assetId) ? assetId : throw new CloudLibraryException(CloudProblemKind.Invalid, "That file name isn't valid.");

    // A quiet call never opens a sign-in window: with no token ready it says so instead.
    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken, bool quiet = false,
        string capabilities = CloudLibraryCapabilities.Reels, Action<HttpResponseMessage>? answered = null)
    {
        var token = quiet
            ? await _tokens.GetTokenQuietlyAsync(cancellationToken)
                ?? throw new CloudLibraryException(CloudProblemKind.SignInRequired, "Sign in to see your library.")
            : await _tokens.GetTokenAsync(cancellationToken);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add(CloudLibraryCapabilities.HeaderName, capabilities);
            if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: CloudLibraryJson.Options);

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                throw new CloudLibraryException(CloudProblemKind.Unavailable, "Your library can't be reached right now.");
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                response.Dispose();
                token = quiet
                    ? await _tokens.GetTokenQuietlyAsync(cancellationToken, forceRefresh: true)
                        ?? throw new CloudLibraryException(CloudProblemKind.SignInRequired, "Sign in to see your library.")
                    : await _tokens.GetTokenAsync(cancellationToken, forceRefresh: true);
                continue;
            }

            using (response)
            {
                if (!response.IsSuccessStatusCode) throw await ProblemAsync(response, cancellationToken);
                answered?.Invoke(response);
                if (response.StatusCode == HttpStatusCode.NoContent) return default!;
                try
                {
                    return await response.Content.ReadFromJsonAsync<T>(CloudLibraryJson.Options, cancellationToken)
                        ?? throw new CloudLibraryException(CloudProblemKind.Unavailable, "Your library sent an answer that wasn't understood.");
                }
                catch (JsonException)
                {
                    throw new CloudLibraryException(CloudProblemKind.Unavailable, "Your library sent an answer that wasn't understood.");
                }
            }
        }

        throw new UnreachableException();
    }

    private static async Task<CloudLibraryException> ProblemAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            if (await response.Content.ReadFromJsonAsync<CloudProblem>(CloudLibraryJson.Options, cancellationToken) is { } problem)
                return new CloudLibraryException(problem.Kind, problem.Message);
        }
        catch (JsonException)
        {
            // Not our problem body: fall back to the status.
        }

        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => new(CloudProblemKind.SignInRequired, "Sign in to use your library."),
            HttpStatusCode.Forbidden => new(CloudProblemKind.NotAllowed, "This account can't use this library."),
            HttpStatusCode.NotFound => new(CloudProblemKind.NotFound, "That file isn't in the library."),
            _ => new(CloudProblemKind.Unavailable, "Your library is unavailable right now. Try again later.")
        };
    }
}

/// <summary>A signed address is only used when it is HTTPS to Azure blob storage, so a wrong answer can't send a file elsewhere.</summary>
public static class CloudGrantUrl
{
    public static bool IsSafe(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && string.IsNullOrEmpty(uri.UserInfo)
        && uri.Host.EndsWith(".blob.core.windows.net", StringComparison.OrdinalIgnoreCase);

    public static Uri Require(string? url) =>
        IsSafe(url) ? new Uri(url!) : throw new CloudLibraryException(CloudProblemKind.Unavailable, "Your library sent an address that can't be trusted.");
}
