using System.Reflection;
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
        var updates = await Manager.CheckForUpdatesAsync().WaitAsync(cancellationToken);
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
}
