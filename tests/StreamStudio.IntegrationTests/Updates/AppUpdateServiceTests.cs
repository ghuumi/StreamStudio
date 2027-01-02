using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.App;
using StreamStudio.App.Shell;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Settings;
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
            return await UpdateRestartCommit.TryScheduleAsync(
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
    public async Task Final_approval_and_scheduling_block_new_in_app_starts(StudioBusy kind)
    {
        using var activity = new GateBackedActivity();
        activity.SetBusy(kind);
        var approval = new UpdateRestartApproval(activity.StartVersion).Approve(kind);
        var scheduled = 0;
        activity.OnBusyRead = () => AssertAllStartsBlocked(activity);

        var committed = await UpdateRestartCommit.TryScheduleAsync(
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
            return await UpdateRestartCommit.TryScheduleAsync(activity, approval, () => scheduled++);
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
    public async Task An_obs_stream_that_became_uncontrolled_during_editor_approval_keeps_the_app_open()
    {
        using var activity = new GateBackedActivity();
        activity.SetBusy(StudioBusy.Streaming);
        var approval = new UpdateRestartApproval(activity.StartVersion).Approve(StudioBusy.Streaming);
        var settings = new AppSettings();
        var obs = new FakeObs();
        var guard = Guard(obs, settings);
        var scheduled = 0;

        // Approved while Stream Studio could end OBS's stream; not any more by the time ReelForge has closed.
        settings.Obs.ControlStreaming = false;

        Assert.False(await Commit(activity, approval, () => scheduled++, guard));
        Assert.Equal(0, scheduled);
        Assert.Equal(0, obs.Stops);
        Assert.Equal(UpdateObsStreamCheck.NeedsStopInObs, guard.Result);
        AssertStartAllowed(activity, StudioBusy.Streaming);
    }

    [Fact]
    public async Task A_controlled_obs_stream_is_ended_before_the_updater_is_scheduled()
    {
        using var activity = new GateBackedActivity();
        activity.SetBusy(StudioBusy.Streaming);
        var approval = new UpdateRestartApproval(activity.StartVersion).Approve(StudioBusy.Streaming);
        var steps = new List<string>();
        var startsBlockedWhileEnding = false;
        var obs = new FakeObs
        {
            OnStop = _ =>
            {
                startsBlockedWhileEnding = !activity.TryBeginStart(StudioBusy.Streaming, out var lease);
                lease?.Dispose();
                steps.Add("stop");
                return Task.CompletedTask;
            },
        };
        var guard = Guard(obs, new AppSettings());

        Assert.True(await Commit(activity, approval, () => steps.Add("schedule"), guard));

        Assert.Equal(new[] { "stop", "schedule" }, steps);
        Assert.True(startsBlockedWhileEnding);
        Assert.True(guard.EndedStream);
        Assert.False(obs.Status.Streaming);
        AssertAllStartsBlocked(activity);
    }

    [Fact]
    public async Task The_updater_waits_until_obs_reports_the_stream_ended()
    {
        using var activity = new GateBackedActivity();
        activity.SetBusy(StudioBusy.Streaming);
        var approval = new UpdateRestartApproval(activity.StartVersion).Approve(StudioBusy.Streaming);
        var steps = new List<string>();
        var obs = new FakeObs { StopEndsStream = false };
        obs.OnStop = token =>
        {
            steps.Add("stop");
            _ = Task.Run(async () =>
            {
                await Task.Delay(150);
                steps.Add("ended");
                obs.EndStream();
            });
            return Task.CompletedTask;
        };

        Assert.True(await Commit(activity, approval, () => steps.Add("schedule"), Guard(obs, new AppSettings())));

        Assert.Equal(new[] { "stop", "ended", "schedule" }, steps);
    }

    public enum ObsStopProblem { Rejected, NeverAnswers, KeepsStreaming, ConnectionDrops }

    [Theory]
    [InlineData(ObsStopProblem.Rejected)]
    [InlineData(ObsStopProblem.NeverAnswers)]
    [InlineData(ObsStopProblem.KeepsStreaming)]
    [InlineData(ObsStopProblem.ConnectionDrops)]
    public async Task A_stream_that_obs_does_not_end_keeps_the_app_open(ObsStopProblem problem)
    {
        using var activity = new GateBackedActivity();
        activity.SetBusy(StudioBusy.Streaming);
        var approval = new UpdateRestartApproval(activity.StartVersion).Approve(StudioBusy.Streaming);
        var obs = new FakeObs();
        switch (problem)
        {
            case ObsStopProblem.Rejected:
                obs.OnStop = _ => Task.FromException(new ObsException("OBS didn't answer in time. Try again."));
                break;
            case ObsStopProblem.NeverAnswers:
                obs.OnStop = cancellation => Task.Delay(Timeout.Infinite, cancellation);
                break;
            case ObsStopProblem.KeepsStreaming:
                obs.StopEndsStream = false;
                break;
            case ObsStopProblem.ConnectionDrops:
                obs.StopEndsStream = false;
                obs.OnStop = _ =>
                {
                    obs.Disconnect();
                    return Task.CompletedTask;
                };
                break;
        }

        var guard = Guard(obs, new AppSettings(), endLimit: TimeSpan.FromMilliseconds(300));
        var scheduled = 0;

        Assert.False(await Commit(activity, approval, () => scheduled++, guard));

        Assert.Equal(0, scheduled);
        Assert.Equal(1, obs.Stops);
        Assert.Equal(UpdateObsStreamCheck.CouldNotEndStream, guard.Result);
        Assert.False(guard.EndedStream);
        AssertStartAllowed(activity, StudioBusy.Streaming);
    }

    [Fact]
    public async Task A_failed_updater_after_the_stream_ended_propagates_and_releases_the_block()
    {
        using var activity = new GateBackedActivity();
        activity.SetBusy(StudioBusy.Streaming);
        var approval = new UpdateRestartApproval(activity.StartVersion).Approve(StudioBusy.Streaming);
        var obs = new FakeObs();
        var guard = Guard(obs, new AppSettings());
        var failure = new IOException("Updater missing.");

        var thrown = await Assert.ThrowsAsync<IOException>(() => Commit(activity, approval, () => throw failure, guard));

        Assert.Same(failure, thrown);
        Assert.Equal(1, obs.Stops);
        Assert.True(guard.EndedStream);
        AssertStartAllowed(activity, StudioBusy.Streaming);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_built_in_engine_and_an_idle_obs_are_left_to_clean_up(bool builtInEngineStreaming)
    {
        using var activity = new GateBackedActivity();
        var kind = builtInEngineStreaming ? StudioBusy.Streaming : StudioBusy.Nothing;
        activity.SetBusy(kind);
        var approval = new UpdateRestartApproval(activity.StartVersion).Approve(kind);
        var obs = new FakeObs();
        var settings = new AppSettings();
        if (builtInEngineStreaming) settings.VideoEngine = VideoEngineKind.BuiltIn;
        else obs.EndStream();
        var guard = Guard(obs, settings);
        var scheduled = 0;

        Assert.True(await Commit(activity, approval, () => scheduled++, guard));

        Assert.Equal(1, scheduled);
        Assert.Equal(0, obs.Stops);
        Assert.False(guard.EndedStream);
    }

    [Fact]
    public async Task The_stream_is_not_ended_when_another_check_refuses_the_update()
    {
        using var activity = new GateBackedActivity();
        var approval = new UpdateRestartApproval(activity.StartVersion).Approve(StudioBusy.Streaming);
        activity.SetBusy(StudioBusy.Streaming | StudioBusy.Recording);
        var obs = new FakeObs();
        var guard = Guard(obs, new AppSettings());
        var scheduled = 0;

        Assert.False(await Commit(activity, approval, () => scheduled++, guard));

        Assert.Equal(0, scheduled);
        Assert.Equal(0, obs.Stops);
        Assert.True(obs.Status.Streaming);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(200, 1)]
    public async Task Ending_the_stream_gets_only_the_time_the_quit_has_left(int millisecondsLeft, int expectedStops)
    {
        using var activity = new GateBackedActivity();
        activity.SetBusy(StudioBusy.Streaming);
        var approval = new UpdateRestartApproval(activity.StartVersion).Approve(StudioBusy.Streaming);
        var obs = new FakeObs { OnStop = cancellation => Task.Delay(Timeout.Infinite, cancellation) };
        var guard = Guard(obs, new AppSettings(), endLimit: TimeSpan.FromSeconds(30), timeAvailable: () => TimeSpan.FromMilliseconds(millisecondsLeft));
        var scheduled = 0;

        var committed = await Commit(activity, approval, () => scheduled++, guard).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.False(committed);
        Assert.Equal(0, scheduled);
        Assert.Equal(expectedStops, obs.Stops);
        Assert.Equal(UpdateObsStreamCheck.CouldNotEndStream, guard.Result);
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

    private static UpdateObsStreamGuard Guard(
        FakeObs obs,
        AppSettings settings,
        TimeSpan? endLimit = null,
        Func<TimeSpan>? timeAvailable = null) =>
        new(obs, () => settings, NullLogger.Instance, endLimit, timeAvailable);

    private static Task<bool> Commit(
        GateBackedActivity activity,
        UpdateRestartApproval approval,
        Action schedule,
        UpdateObsStreamGuard guard) =>
        UpdateRestartCommit.TryScheduleAsync(activity, approval, schedule, guard.AllowsScheduleAsync);

    private sealed record TestPackage(string Release) : AppUpdatePackage(Release);

    private sealed class FakeObs : IObsController
    {
        private volatile ObsStatus _status = ObsStatus.Disconnected with { State = ObsConnectionState.Connected, Streaming = true };

        public int Stops { get; private set; }
        public bool StopEndsStream { get; set; } = true;
        public Func<CancellationToken, Task>? OnStop { get; set; }

        public ObsStatus Status => _status;
        public bool HasBackup => false;
        public event EventHandler? StatusChanged;

        public void EndStream() => _status = _status with { Streaming = false };

        public void Disconnect() => _status = ObsStatus.Disconnected;

        public async Task StopStreamingAsync(CancellationToken cancellationToken = default)
        {
            Stops++;
            if (OnStop is { } stop) await stop(cancellationToken);
            if (StopEndsStream) EndStream();
        }

        public Task<ObsStatus> ConnectAsync(CancellationToken cancellationToken = default) => Task.FromResult(Status);
        public Task<ObsStatus> TestConnectionAsync(string host, int port, string? password, CancellationToken cancellationToken = default) => Task.FromResult(Status);
        public Task DisconnectAsync() => Task.CompletedTask;
        public Task StartStreamingAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<ObsSetupResult> SetUpAsync(ObsSetupOptions options, IProgress<ObsSetupStep>? progress = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ObsSetupResult(true, [], []));
        public Task<bool> RestoreBackupAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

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
