using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.App;
using StreamStudio.App.Shell;
using StreamStudio.Core.Shell;

namespace StreamStudio.IntegrationTests.Updates;

public sealed class AppUpdateServiceTests
{
    [Theory]
    [InlineData(QuitReason.Update, true, false, false, true)]
    [InlineData(QuitReason.Update, false, false, false, false)]
    [InlineData(QuitReason.Update, true, true, false, false)]
    [InlineData(QuitReason.Update, true, false, true, false)]
    [InlineData(QuitReason.User, true, false, false, false)]
    public void Update_requires_uncontrolled_obs_stream_to_stop(
        QuitReason reason, bool streaming, bool builtIn, bool controlStreaming, bool expected) =>
        Assert.Equal(expected, MainWindow.UpdateRequiresObsStop(reason, streaming, builtIn, controlStreaming));

    [Theory]
    [InlineData(QuitReason.User, false, false, false)]
    [InlineData(QuitReason.User, true, false, true)]
    [InlineData(QuitReason.Update, false, true, true)]
    [InlineData(QuitReason.Uninstall, false, false, false)]
    public void A_committing_update_stops_a_stream_that_was_not_live_during_the_first_guard(
        QuitReason reason, bool endStream, bool commitsUpdate, bool expected) =>
        Assert.Equal(expected, MainWindow.StopsStreamBeforeQuit(reason, endStream, commitsUpdate));

    [Theory]
    [InlineData(StudioBusy.Streaming)]
    [InlineData(StudioBusy.Recording)]
    public async Task A_session_started_during_editor_approval_is_rechecked_before_scheduling(StudioBusy kind)
    {
        using var activity = new GateBackedActivity();
        var approval = new UpdateRestartApproval(activity.StartVersion);
        var editor = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var scheduled = 0;
        var checkedActivity = 0;
        activity.OnBusyRead = () =>
        {
            AssertAllStartsBlocked(activity);
            checkedActivity++;
        };

        async Task<bool> FinishAfterEditorAsync()
        {
            await editor.Task;
            return UpdateRestartCommit.TrySchedule(
                activity,
                approval,
                () => scheduled++);
        }

        var finish = FinishAfterEditorAsync();
        activity.SetBusy(kind);
        activity.BeginStart(kind).Dispose();
        editor.SetResult(true);

        Assert.False(await finish);
        Assert.Equal(1, checkedActivity);
        Assert.Equal(0, scheduled);
        AssertStartAllowed(activity, kind);
    }

    [Theory]
    [InlineData(StudioBusy.Streaming)]
    [InlineData(StudioBusy.Recording)]
    public void Final_approval_and_scheduling_block_new_in_app_starts(StudioBusy kind)
    {
        using var activity = new GateBackedActivity();
        activity.SetBusy(kind);
        var approval = new UpdateRestartApproval(activity.StartVersion).Approve(kind);
        var scheduled = 0;
        activity.OnBusyRead = () => AssertAllStartsBlocked(activity);

        var committed = UpdateRestartCommit.TrySchedule(
            activity,
            approval,
            () =>
            {
                AssertAllStartsBlocked(activity);
                scheduled++;
            });

        Assert.True(committed);
        Assert.Equal(1, scheduled);
        AssertAllStartsBlocked(activity);
    }

    [Theory]
    [InlineData(StudioBusy.Streaming)]
    [InlineData(StudioBusy.Recording)]
    public async Task A_start_still_in_progress_after_editor_approval_does_not_schedule(StudioBusy kind)
    {
        using var activity = new GateBackedActivity();
        var approval = new UpdateRestartApproval(activity.StartVersion);
        var editor = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var scheduled = 0;

        async Task<bool> FinishAfterEditorAsync()
        {
            await editor.Task;
            return UpdateRestartCommit.TrySchedule(activity, approval, () => scheduled++);
        }

        var finish = FinishAfterEditorAsync();
        var start = activity.BeginStart(kind);
        activity.SetBusy(kind);
        editor.SetResult(true);

        Assert.False(await finish);
        Assert.Equal(0, scheduled);
        start.Dispose();
        AssertStartAllowed(activity, kind);
    }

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
    public async Task Refusing_shutdown_keeps_the_download_ready_without_scheduling()
    {
        var package = new TestPackage("2.0.0");
        var client = new FakeUpdateClient { Pending = package };
        var shell = new FakeShell { ApproveUpdate = false };
        var service = Service(client, shell);

        await service.RestartAndUpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AppUpdatePhase.Ready, service.State.Phase);
        Assert.Equal("2.0.0", service.State.Version);
        Assert.Null(client.Scheduled);
        Assert.Equal(0, shell.UpdateRestarts);

        shell.ApproveUpdate = true;
        await service.RestartAndUpdateAsync(TestContext.Current.CancellationToken);

        Assert.Same(package, client.Scheduled);
        Assert.Equal(1, shell.UpdateRestarts);
    }

    [Fact]
    public async Task The_updater_is_not_scheduled_until_the_shell_approves_shutdown()
    {
        var client = new FakeUpdateClient { Pending = new TestPackage("2.0.0") };
        var approval = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var shell = new FakeShell { Approval = approval.Task };
        var service = Service(client, shell);

        var restart = service.RestartAndUpdateAsync(TestContext.Current.CancellationToken);
        Assert.Null(client.Scheduled);
        Assert.Equal(AppUpdatePhase.Restarting, service.State.Phase);

        approval.SetResult(true);
        await restart;

        Assert.NotNull(client.Scheduled);
        Assert.Equal(1, shell.UpdateRestarts);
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
        Assert.Equal(1, client.Checks);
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

    private static void AssertAllStartsBlocked(GateBackedActivity activity)
    {
        AssertStartBlocked(activity, StudioBusy.Streaming);
        AssertStartBlocked(activity, StudioBusy.Recording);
    }

    private static void AssertStartBlocked(GateBackedActivity activity, StudioBusy kind)
    {
        Assert.False(activity.TryBeginStart(kind, out var lease));
        Assert.Null(lease);
    }

    private static void AssertStartAllowed(GateBackedActivity activity, StudioBusy kind)
    {
        Assert.True(activity.TryBeginStart(kind, out var lease));
        Assert.NotNull(lease);
        lease.Dispose();
    }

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
        public bool ApproveUpdate { get; set; } = true;
        public Task<bool>? Approval { get; set; }

        public void ShowMainWindow() { }
        public void NavigateTo(string route) { }
        public void OpenExternal(string url) { }
        public void OpenFolder(string path) { }
        public void RequestQuit() { }
        public void RequestRestart() { }
        public async Task<bool> RequestUpdateRestartAsync(Action scheduleUpdate)
        {
            if (!(Approval is { } approval ? await approval : ApproveUpdate)) return false;
            scheduleUpdate();
            UpdateRestarts++;
            return true;
        }
    }

    private sealed class GateBackedActivity : IStudioActivityGate, IDisposable
    {
        private readonly ServiceProvider _provider = new ServiceCollection().BuildServiceProvider();
        private readonly StudioActivity _gate;

        public GateBackedActivity() => _gate = new StudioActivity(_provider);

        private StudioBusy _busy;
        public StudioBusy Busy
        {
            get
            {
                OnBusyRead?.Invoke();
                return _busy;
            }
        }
        public Action? OnBusyRead { get; set; }
        public long StartVersion => _gate.StartVersion;
        public event EventHandler? Changed;

        public bool TryBeginStart(StudioBusy kind, out IDisposable? lease) => _gate.TryBeginStart(kind, out lease);
        public IStudioStartBlock BlockNewStarts() => _gate.BlockNewStarts();
        public void SetBusy(StudioBusy busy) => _busy = busy;

        public IDisposable BeginStart(StudioBusy kind)
        {
            Assert.True(TryBeginStart(kind, out var lease));
            return lease!;
        }

        public void Dispose() => _provider.Dispose();
    }
}
