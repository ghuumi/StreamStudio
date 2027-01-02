using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.App.Shell;

namespace StreamStudio.IntegrationTests.Updates;

public sealed class AppUpdateCheckTests
{
    [Fact]
    public async Task Automatic_check_does_not_contact_the_feed_when_ineligible()
    {
        var client = new FakeUpdateClient { Next = new TestPackage("1.3.0") };
        var service = Service(client);

        await service.CheckAutomaticallyAsync(() => false, TestContext.Current.CancellationToken);

        Assert.Equal(0, client.Checks);
        Assert.Null(client.Downloaded);
        Assert.Equal(AppUpdatePhase.Idle, service.State.Phase);
    }

    [Fact]
    public async Task Automatic_check_rechecks_eligibility_before_downloading()
    {
        var enabled = true;
        var client = new FakeUpdateClient
        {
            Next = new TestPackage("1.3.0"),
            CheckCompleted = () => enabled = false,
        };
        var service = Service(client);

        await service.CheckAutomaticallyAsync(() => enabled, TestContext.Current.CancellationToken);

        Assert.Equal(1, client.Checks);
        Assert.Null(client.Downloaded);
        Assert.Equal(AppUpdatePhase.Idle, service.State.Phase);
    }

    [Fact]
    public void A_pending_download_is_offered_without_an_automatic_feed_check()
    {
        var client = new FakeUpdateClient { Pending = new TestPackage("1.2.0") };

        var service = Service(client);

        Assert.Equal(AppUpdatePhase.Ready, service.State.Phase);
        Assert.Equal("1.2.0", service.State.Version);
        Assert.Equal(0, client.Checks);
    }

    [Fact]
    public async Task Opting_out_when_checking_is_announced_prevents_the_feed_request()
    {
        var client = new FakeUpdateClient { Next = new TestPackage("1.3.0") };
        var service = Service(client);
        var enabled = true;
        service.Changed += (_, _) =>
        {
            if (service.State.Phase == AppUpdatePhase.Checking) enabled = false;
        };

        await service.CheckAutomaticallyAsync(() => enabled, TestContext.Current.CancellationToken);

        Assert.Equal(0, client.Checks);
        Assert.Null(client.Downloaded);
        Assert.Equal(AppUpdatePhase.Idle, service.State.Phase);
    }

    [Fact]
    public async Task Opting_out_when_the_download_is_announced_prevents_the_download()
    {
        var client = new FakeUpdateClient { Next = new TestPackage("1.3.0") };
        var service = Service(client);
        var enabled = true;
        service.Changed += (_, _) =>
        {
            if (service.State.Phase == AppUpdatePhase.Downloading) enabled = false;
        };

        await service.CheckAutomaticallyAsync(() => enabled, TestContext.Current.CancellationToken);

        Assert.Equal(1, client.Checks);
        Assert.Null(client.Downloaded);
        Assert.Equal(AppUpdatePhase.Idle, service.State.Phase);
    }

    [Fact]
    public async Task Manual_check_is_not_restricted_by_automatic_eligibility()
    {
        var client = new FakeUpdateClient { Next = new TestPackage("1.3.0") };
        var service = Service(client);

        await service.CheckNowAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, client.Checks);
        Assert.Same(client.Next, client.Downloaded);
        Assert.Equal(AppUpdatePhase.Ready, service.State.Phase);
    }

    [Fact]
    public async Task A_failed_pending_package_read_does_not_escape_the_check()
    {
        var client = new FakeUpdateClient { PendingFailure = new IOException("Cannot read package.") };
        var service = Service(client);

        await service.CheckNowAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AppUpdatePhase.Failed, service.State.Phase);
        Assert.Equal(0, client.Checks);
        Assert.Null(client.Downloaded);

        client.PendingFailure = null;
        await service.CheckNowAsync(TestContext.Current.CancellationToken);
        Assert.Equal(AppUpdatePhase.UpToDate, service.State.Phase);
    }

    [Fact]
    public async Task Revalidation_keeps_a_pending_package_when_the_feed_check_fails()
    {
        var pending = new TestPackage("1.2.0");
        var client = new FakeUpdateClient
        {
            Pending = pending,
            CheckFailure = new HttpRequestException("offline"),
        };
        var service = Service(client);

        await service.CheckAutomaticallyAsync(() => true, TestContext.Current.CancellationToken);

        Assert.Equal(1, client.Checks);
        Assert.Null(client.Downloaded);
        Assert.Equal(AppUpdatePhase.Ready, service.State.Phase);
        Assert.Equal("1.2.0", service.State.Version);
    }

    [Fact]
    public async Task Cancellation_does_not_offer_a_pending_package_deleted_by_the_downloader()
    {
        var pending = new TestPackage("1.2.0");
        using var cancellation = new CancellationTokenSource();
        var client = new FakeUpdateClient
        {
            Pending = pending,
            Next = new TestPackage("1.3.0"),
        };
        client.DownloadStarting = () =>
        {
            client.Pending = null;
            cancellation.Cancel();
        };
        var service = Service(client);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.CheckAutomaticallyAsync(() => true, cancellation.Token));

        Assert.Null(client.Downloaded);
        Assert.Null(client.Pending);
        Assert.Equal(AppUpdatePhase.Idle, service.State.Phase);
        Assert.Null(service.State.Version);
    }

    [Theory]
    [InlineData("1.2.0")]
    [InlineData("1.1.9")]
    [InlineData("1.2.0+build.2")]
    public async Task Revalidation_does_not_replace_a_pending_package_with_the_same_or_older_version(string candidateVersion)
    {
        var pending = new TestPackage("1.2.0");
        var client = new FakeUpdateClient { Pending = pending, Next = new TestPackage(candidateVersion) };
        var service = Service(client);

        await service.CheckAutomaticallyAsync(() => true, TestContext.Current.CancellationToken);

        Assert.Equal(1, client.Checks);
        Assert.Null(client.Downloaded);
        Assert.Equal(AppUpdatePhase.Ready, service.State.Phase);
        Assert.Equal("1.2.0", service.State.Version);
    }

    [Theory]
    [InlineData("1.3.0")]
    [InlineData("1.3.0+build.2")]
    public async Task An_unreadable_pending_package_is_not_offered_after_download_failure(string candidateVersion)
    {
        var pending = new TestPackage("1.2.0");
        var newer = new TestPackage(candidateVersion);
        var client = new FakeUpdateClient
        {
            Pending = pending,
            Next = newer,
            DownloadFailure = new IOException("download failed"),
        };
        client.DownloadStarting = () =>
        {
            client.Pending = null;
            client.PendingFailure = new IOException("Pending package was removed.");
        };
        var service = Service(client);

        await service.CheckAutomaticallyAsync(() => true, TestContext.Current.CancellationToken);

        Assert.Null(client.Pending);
        Assert.Equal(AppUpdatePhase.Failed, service.State.Phase);
        Assert.Null(service.State.Version);

        client.PendingFailure = null;
        client.DownloadFailure = null;
        await service.CheckAutomaticallyAsync(() => true, TestContext.Current.CancellationToken);

        Assert.Same(newer, client.Downloaded);
        Assert.Equal(AppUpdatePhase.Ready, service.State.Phase);
        Assert.Equal(candidateVersion, service.State.Version);
    }

    [Fact]
    public async Task A_pending_package_that_survives_download_failure_is_still_offered()
    {
        var client = new FakeUpdateClient
        {
            Pending = new TestPackage("1.2.0"),
            Next = new TestPackage("1.3.0"),
            DownloadFailure = new IOException("download failed"),
        };
        var service = Service(client);

        await service.CheckNowAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AppUpdatePhase.Ready, service.State.Phase);
        Assert.Equal("1.2.0", service.State.Version);
    }

    private static AppUpdateService Service(FakeUpdateClient client) =>
        new(client, new FakeShell(), NullLogger<AppUpdateService>.Instance);

    private sealed record TestPackage(string Release) : AppUpdatePackage(Release);

    private sealed class FakeUpdateClient : IAppUpdateClient
    {
        public AppUpdatePackage? Pending { get; set; }
        public AppUpdatePackage? Next { get; set; }
        public AppUpdatePackage? Downloaded { get; private set; }
        public Exception? CheckFailure { get; set; }
        public Exception? PendingFailure { get; set; }
        public Exception? DownloadFailure { get; set; }
        public Action? DownloadStarting { get; set; }
        public Action? CheckCompleted { get; set; }
        public int Checks { get; private set; }

        public bool IsInstalled => true;
        AppUpdatePackage? IAppUpdateClient.PendingPackage => PendingFailure is { } error ? throw error : Pending;

        public Task<AppUpdatePackage?> CheckForUpdatesAsync(CancellationToken cancellationToken)
        {
            Checks++;
            CheckCompleted?.Invoke();
            return CheckFailure is { } error
                ? Task.FromException<AppUpdatePackage?>(error)
                : Task.FromResult(Next);
        }

        public Task DownloadUpdatesAsync(AppUpdatePackage package, Action<int> progress, CancellationToken cancellationToken)
        {
            DownloadStarting?.Invoke();
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }

            if (DownloadFailure is { } error)
            {
                return Task.FromException(error);
            }

            Downloaded = package;
            progress(37);
            return Task.CompletedTask;
        }

        public void ScheduleUpdateAndRestart(AppUpdatePackage package) { }
    }

    private sealed class FakeShell : IShellService
    {
        public void ShowMainWindow() { }
        public void NavigateTo(string route) { }
        public void OpenExternal(string url) { }
        public void OpenFolder(string path) { }
        public void RequestQuit() { }
        public void RequestRestart() { }
        public Task<bool> RequestUpdateRestartAsync(Action scheduleUpdate) => Task.FromResult(true);
    }
}
