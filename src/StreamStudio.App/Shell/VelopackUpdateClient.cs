using System.Reflection;
using System.Net.Http;
using Velopack;
using Velopack.Sources;

namespace StreamStudio.App.Shell;

internal sealed class VelopackUpdateClient : IAppUpdateClient
{
    private const string UpdateFeedMetadata = "StreamStudioUpdateFeedUrl";

    private readonly Lazy<UpdateManager> _updates = new(
        () => new UpdateManager(new GithubSource(RepositoryUrl, accessToken: string.Empty, prerelease: false)));

    private UpdateManager Manager => _updates.Value;

    internal static string RepositoryUrl => ReadRepositoryUrl();

    public bool IsInstalled => !SingleInstanceSignals.IsTestCopy && Manager.IsInstalled && !Manager.IsPortable;

    public AppUpdatePackage? PendingPackage =>
        IsInstalled && Manager.UpdatePendingRestart is { } target
            ? new VelopackUpdatePackage(target, Updates: null)
            : null;

    public async Task<AppUpdatePackage?> CheckForUpdatesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var manager = new UpdateManager(new GithubSource(
            RepositoryUrl, accessToken: string.Empty, prerelease: false,
            downloader: new FeedDownloader(cancellationToken)));
        var updates = await manager.CheckForUpdatesAsync();
        cancellationToken.ThrowIfCancellationRequested();
        return updates is null ? null : new VelopackUpdatePackage(updates.TargetFullRelease, updates);
    }

    public Task DownloadUpdatesAsync(AppUpdatePackage package, Action<int> progress, CancellationToken cancellationToken)
    {
        var velopackPackage = Package(package);
        if (velopackPackage.Updates is null)
        {
            throw new InvalidOperationException("A downloaded update cannot be downloaded again.");
        }

        return Manager.DownloadUpdatesAsync(velopackPackage.Updates, progress, cancellationToken);
    }

    public void ScheduleUpdateAndRestart(AppUpdatePackage package) =>
        Manager.WaitExitThenApplyUpdates(Package(package).Target, silent: false, restart: true);

    private static VelopackUpdatePackage Package(AppUpdatePackage package) =>
        package as VelopackUpdatePackage ?? throw new ArgumentException("The update came from another update client.", nameof(package));

    private static string ReadRepositoryUrl()
    {
        var value = typeof(VelopackUpdateClient).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(item => item.Key == UpdateFeedMetadata)?.Value;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase)
            || !uri.IsDefaultPort
            || !uri.UserInfo.Equals(string.Empty, StringComparison.Ordinal)
            || !uri.Query.Equals(string.Empty, StringComparison.Ordinal)
            || !uri.Fragment.Equals(string.Empty, StringComparison.Ordinal)
            || uri.AbsolutePath.Trim('/').Split('/').Length != 2)
        {
            throw new InvalidOperationException("The packaged app update feed is not a GitHub repository.");
        }

        return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }

    private sealed record VelopackUpdatePackage(VelopackAsset Target, UpdateInfo? Updates)
        : AppUpdatePackage(Target.Version.ToString());

    internal sealed class FeedDownloader(CancellationToken cancellationToken, HttpMessageHandler? handler = null) : IFileDownloader
    {
        public async Task<string> DownloadString(string url, IDictionary<string, string>? headers = null, double timeout = 30)
        {
            using var client = CreateClient(timeout);
            using var request = CreateRequest(url, headers);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(cancellationToken);
        }

        public async Task<byte[]> DownloadBytes(string url, IDictionary<string, string>? headers = null, double timeout = 30)
        {
            using var client = CreateClient(timeout);
            using var request = CreateRequest(url, headers);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }

        public async Task DownloadFile(string url, string targetFile, Action<int> progress,
            IDictionary<string, string>? headers = null, double timeout = 30, CancellationToken cancelToken = default)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, cancelToken);
            await new HttpClientFileDownloader().DownloadFile(url, targetFile, progress, headers, timeout, linked.Token);
        }

        private HttpClient CreateClient(double timeout)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var client = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
            client.Timeout = TimeSpan.FromMinutes(timeout);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("StreamStudio");
            return client;
        }

        private static HttpRequestMessage CreateRequest(string url, IDictionary<string, string>? headers)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (headers is not null)
            {
                foreach (var header in headers)
                {
                    request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
            }

            return request;
        }
    }
}
