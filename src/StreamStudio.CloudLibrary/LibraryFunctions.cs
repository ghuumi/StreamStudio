using System.Net;
using System.Text.Json;
using Azure;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace StreamStudio.CloudLibrary;

internal sealed class LibraryFunctions(OwnerAuthenticator authenticator, LibraryService library, ILogger<LibraryFunctions> logger)
{
    private const int MaxBodyBytes = 4 * 1024;

    [Function("ListAssets")]
    public Task<HttpResponseData> ListAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "library/assets")] HttpRequestData request,
        CancellationToken cancellationToken) =>
        RunAsync(request, async () => await library.ListAsync(cancellationToken), HttpStatusCode.OK);

    [Function("StartUpload")]
    public Task<HttpResponseData> StartAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "library/uploads")] HttpRequestData request,
        CancellationToken cancellationToken) =>
        RunAsync(request, async () => await library.StartAsync(await ReadAsync<StartUploadRequest>(request, cancellationToken),
            cancellationToken), HttpStatusCode.OK);

    [Function("RefreshUploadGrant")]
    public Task<HttpResponseData> RegrantAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "library/assets/{assetId}/upload-grant")] HttpRequestData request,
        string assetId, CancellationToken cancellationToken) =>
        RunAsync(request, async () => await library.RegrantAsync(assetId, cancellationToken), HttpStatusCode.OK);

    [Function("CompleteUpload")]
    public Task<HttpResponseData> CompleteAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "library/assets/{assetId}/complete")] HttpRequestData request,
        string assetId, CancellationToken cancellationToken) =>
        RunAsync(request, async () => await library.CompleteAsync(assetId, cancellationToken), HttpStatusCode.OK);

    [Function("DownloadGrant")]
    public Task<HttpResponseData> DownloadAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "library/assets/{assetId}/download-grant")] HttpRequestData request,
        string assetId, CancellationToken cancellationToken) =>
        RunAsync(request, async () => await library.DownloadAsync(assetId, cancellationToken), HttpStatusCode.OK);

    [Function("DeleteAsset")]
    public Task<HttpResponseData> DeleteAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "library/assets/{assetId}")] HttpRequestData request,
        string assetId, CancellationToken cancellationToken) =>
        RunAsync(request, async () =>
        {
            await library.DeleteAsync(assetId, cancellationToken);
            return (object?)null;
        }, HttpStatusCode.NoContent);

    private async Task<HttpResponseData> RunAsync<T>(HttpRequestData request, Func<Task<T>> action, HttpStatusCode success)
    {
        try
        {
            request.Headers.TryGetValues("Authorization", out var values);
            await authenticator.CheckAsync(values?.SingleOrDefault());
            var result = await action();
            var response = request.CreateResponse(success);
            Advertise(response);
            if (result is not null)
            {
                request.Headers.TryGetValues(CloudLibraryCapabilities.HeaderName, out var capabilities);
                var asked = capabilities?.ToArray() ?? [];
                await WriteJsonAsync(response, ResponseForClient(result,
                    CloudLibraryCapabilities.SupportsReels(asked), CloudLibraryCapabilities.SupportsSettings(asked)));
            }
            return response;
        }
        catch (LibraryException ex)
        {
            return await ProblemAsync(request, ex.Kind, ex.Message);
        }
        catch (JsonException)
        {
            return await ProblemAsync(request, CloudProblemKind.Invalid, "The request wasn't understood.");
        }
        catch (Exception ex) when (ex is RequestFailedException or HttpRequestException or InvalidDataException or TimeoutException)
        {
            logger.LogWarning("A library call couldn't reach storage.");
            return await ProblemAsync(request, CloudProblemKind.Unavailable, "Your library is unavailable right now. Try again later.");
        }
    }

    // Older clients reject unknown enum values. Only the response is projected; stored roles stay intact. Settings copies are left
    // out of a listing for a client that didn't ask for them, so its sync and file views never meet them.
    internal static object ResponseForClient(object value, bool supportsReels, bool supportsSettings = false) => value switch
    {
        CloudAsset asset => supportsReels ? asset : LegacyAsset(asset),
        CloudLibraryListing listing => listing with
        {
            Assets = listing.Assets.Where(a => supportsSettings || a.Role != CloudAssetRole.Settings)
                .Select(a => supportsReels ? a : LegacyAsset(a)).ToArray()
        },
        StartUploadResponse started => supportsReels ? started : started with { Asset = LegacyAsset(started.Asset) },
        _ => value
    };

    private static CloudAsset LegacyAsset(CloudAsset asset) =>
        asset.Role == CloudAssetRole.Reel ? asset with { Role = CloudAssetRole.Export, ReadOnly = true } : asset;

    private static void Advertise(HttpResponseData response) =>
        response.Headers.Add(CloudLibraryCapabilities.HeaderName, CloudLibraryCapabilities.Offered);

    private static async Task<HttpResponseData> ProblemAsync(HttpRequestData request, CloudProblemKind kind, string message)
    {
        var response = request.CreateResponse(kind switch
        {
            CloudProblemKind.SignInRequired => HttpStatusCode.Unauthorized,
            CloudProblemKind.NotAllowed => HttpStatusCode.Forbidden,
            CloudProblemKind.NotFound => HttpStatusCode.NotFound,
            CloudProblemKind.OverLimit => HttpStatusCode.InsufficientStorage,
            CloudProblemKind.NotReady or CloudProblemKind.Busy => HttpStatusCode.Conflict,
            CloudProblemKind.Unavailable => HttpStatusCode.ServiceUnavailable,
            _ => HttpStatusCode.BadRequest
        });
        Advertise(response);
        await WriteJsonAsync(response, new CloudProblem { Kind = kind, Message = message });
        return response;
    }

    private static async Task WriteJsonAsync<T>(HttpResponseData response, T value)
    {
        response.Headers.Add("Content-Type", "application/json; charset=utf-8");
        response.Headers.Add("Cache-Control", "no-store");
        await response.WriteStringAsync(JsonSerializer.Serialize(value, CloudLibraryJson.Options));
    }

    private static async Task<T?> ReadAsync<T>(HttpRequestData request, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBodyBytes) throw new LibraryException(CloudProblemKind.Invalid, "The request is too large.");
            buffer.Write(chunk, 0, read);
        }

        return JsonSerializer.Deserialize<T>(buffer.ToArray(), CloudLibraryJson.Options);
    }
}
