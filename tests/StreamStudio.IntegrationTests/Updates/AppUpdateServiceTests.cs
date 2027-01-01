using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.App.Shell;

namespace StreamStudio.IntegrationTests.Updates;

public sealed class AppUpdateServiceTests
{
    [Fact]
    public void The_packaged_repository_supplies_the_release_feed()
    {
        Assert.Equal("https://github.com/ghuumi/StreamStudio", VelopackUpdateClient.RepositoryUrl);
    }

    [Fact]
    public async Task An_installed_copy_downloads_the_latest_release()
    {
        var client = new FakeUpdateClient { Next = new TestPackage("1.3.0") };
        var shell = new FakeShell();
        var service = Service(client, shell);
        var phases = new List<AppUpdatePhase>();
        service.Changed += (_, _) => phases.Add(service.State.Phase);

        await service.CheckNowAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AppUpdatePhase.Ready, service.State.Phase);
        Assert.Equal("1.3.0", service.State.Version);
        Assert.Equal(100, service.State.Progress);
        Assert.Equal(1, client.Checks);
        Assert.Same(client.Next, client.Downloaded);
        Assert.Contains(AppUpdatePhase.Checking, phases);
        Assert.Contains(AppUpdatePhase.Downloading, phases);
        Assert.Equal(37, client.LastReportedProgress);
    }

    [Fact]
    public async Task A_portable_or_development_copy_does_not_contact_the_release_feed()
    {
        var client = new FakeUpdateClient { Installed = false };
        var service = Service(client, new FakeShell());

        await service.CheckNowAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AppUpdatePhase.Unavailable, service.State.Phase);
        Assert.Equal(0, client.Checks);
        Assert.Null(client.Downloaded);
    }

    [Fact]
    public async Task No_new_release_leaves_the_app_up_to_date()
    {
        var client = new FakeUpdateClient();
        var service = Service(client, new FakeShell());

        await service.CheckNowAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AppUpdatePhase.UpToDate, service.State.Phase);
        Assert.Equal(1, client.Checks);
        Assert.Null(client.Downloaded);
    }

    [Fact]
    public async Task A_failed_check_is_surfaced_and_can_be_tried_again()
    {
        var client = new FakeUpdateClient { CheckFailure = new HttpRequestException("offline") };
        var service = Service(client, new FakeShell());

        await service.CheckNowAsync(TestContext.Current.CancellationToken);
        Assert.Equal(AppUpdatePhase.Failed, service.State.Phase);

        client.CheckFailure = null;
        await service.CheckNowAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AppUpdatePhase.UpToDate, service.State.Phase);
        Assert.Equal(2, client.Checks);
    }

    [Fact]
    public async Task A_downloaded_release_is_applied_after_graceful_shutdown()
    {
        var package = new TestPackage("2.0.0");
        var client = new FakeUpdateClient { Pending = package };
        var shell = new FakeShell();
        var service = Service(client, shell);

        await service.CheckNowAsync(TestContext.Current.CancellationToken);
        await service.RestartAndUpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AppUpdatePhase.Restarting, service.State.Phase);
        Assert.Same(package, client.Scheduled);
        Assert.Equal(1, shell.UpdateRestarts);
        Assert.Equal(0, client.Checks);
        Assert.Null(client.Downloaded);
    }

    [Fact]
    public async Task A_failure_to_start_the_updater_keeps_the_app_open()
    {
        var client = new FakeUpdateClient
        {
            Pending = new TestPackage("2.0.1"),
            ScheduleFailure = new IOException("Updater missing."),
        };
        var shell = new FakeShell();
        var service = Service(client, shell);

        await service.CheckNowAsync(TestContext.Current.CancellationToken);
        await service.RestartAndUpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AppUpdatePhase.Failed, service.State.Phase);
        Assert.Equal("2.0.1", service.State.Version);
        Assert.Equal(0, shell.UpdateRestarts);
    }

    private static AppUpdateService Service(FakeUpdateClient client, FakeShell shell) =>
        new(client, shell, NullLogger<AppUpdateService>.Instance);

    private sealed record TestPackage(string Release) : AppUpdatePackage(Release);

    private sealed class FakeUpdateClient : IAppUpdateClient
    {
        public bool Installed { get; set; } = true;
        public AppUpdatePackage? Pending { get; set; }
        public AppUpdatePackage? Next { get; set; }
        public AppUpdatePackage? Downloaded { get; private set; }
        public AppUpdatePackage? Scheduled { get; private set; }
        public Exception? CheckFailure { get; set; }
        public Exception? ScheduleFailure { get; set; }
        public int Checks { get; private set; }
        public int LastReportedProgress { get; private set; }

        bool IAppUpdateClient.IsInstalled => Installed;
        AppUpdatePackage? IAppUpdateClient.PendingPackage => Pending;

        public Task<AppUpdatePackage?> CheckForUpdatesAsync(CancellationToken cancellationToken)
        {
            Checks++;
            return CheckFailure is { } error ? Task.FromException<AppUpdatePackage?>(error) : Task.FromResult(Next);
        }

        public Task DownloadUpdatesAsync(AppUpdatePackage package, Action<int> progress, CancellationToken cancellationToken)
        {
            Downloaded = package;
            LastReportedProgress = 37;
            progress(LastReportedProgress);
            return Task.CompletedTask;
        }

        public void ScheduleUpdateAndRestart(AppUpdatePackage package)
        {
            if (ScheduleFailure is { } error) throw error;
            Scheduled = package;
        }
    }

    private sealed class FakeShell : IShellService
    {
        public int UpdateRestarts { get; private set; }

        public void ShowMainWindow() { }
        public void NavigateTo(string route) { }
        public void OpenExternal(string url) { }
        public void OpenFolder(string path) { }
        public void RequestQuit() { }
        public void RequestRestart() { }
        public void RequestUpdateRestart() => UpdateRestarts++;
    }
}
