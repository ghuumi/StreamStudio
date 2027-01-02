using StreamStudio.App.Shell;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Tests.Storage;

namespace StreamStudio.IntegrationTests.Updates;

public sealed class AppUpdateWorkerTests
{
    [Fact]
    public async Task Starting_a_stream_quietly_cancels_the_automatic_check()
    {
        var updates = new BlockingUpdateService();
        var activity = new FakeStudioActivity();
        var worker = Worker(updates, activity);

        var check = worker.CheckAutomaticallyWhenNotStreamingAsync(CancellationToken.None);
        await updates.Started.Task;

        activity.SetBusy(StudioBusy.Streaming);

        Assert.True(await check);
        Assert.True(updates.CheckToken.IsCancellationRequested);
        Assert.True(updates.EligibleWhenStarted);
        Assert.False(updates.IsEligibleNow!());
        Assert.Equal(0, activity.ListenerCount);
    }

    [Fact]
    public async Task Stopping_the_host_still_cancels_the_worker_check()
    {
        var updates = new BlockingUpdateService();
        var activity = new FakeStudioActivity();
        var worker = Worker(updates, activity);
        using var stopping = new CancellationTokenSource();

        var check = worker.CheckAutomaticallyWhenNotStreamingAsync(stopping.Token);
        await updates.Started.Task;
        stopping.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => check);
        Assert.Equal(0, activity.ListenerCount);
    }

    [Fact]
    public async Task Recording_alone_keeps_the_automatic_check_eligible()
    {
        var updates = new BlockingUpdateService { CompleteImmediately = true };
        var activity = new FakeStudioActivity();
        activity.SetBusy(StudioBusy.Recording);
        var worker = Worker(updates, activity);

        var pausedForStreaming = await worker.CheckAutomaticallyWhenNotStreamingAsync(CancellationToken.None);

        Assert.False(pausedForStreaming);
        Assert.True(updates.EligibleWhenStarted);
        Assert.False(updates.CheckToken.IsCancellationRequested);
    }

    [Theory]
    [InlineData(StudioBusy.Nothing, false, 24)]
    [InlineData(StudioBusy.Streaming, false, 0)]
    [InlineData(StudioBusy.Recording, false, 24)]
    [InlineData(StudioBusy.Streaming, true, 0)]
    public void Streaming_or_streaming_cancellation_uses_the_short_retry(
        StudioBusy busy,
        bool pausedForStreaming,
        int expectedHours)
    {
        var interval = AppUpdateWorker.NextCheckInterval(busy, pausedForStreaming);

        Assert.Equal(
            expectedHours == 0 ? AppUpdateWorker.LiveRetryInterval : TimeSpan.FromHours(expectedHours),
            interval);
    }

    private static AppUpdateWorker Worker(BlockingUpdateService updates, FakeStudioActivity activity) =>
        new(
            updates,
            new InMemorySettings(new AppSettings { AutomaticUpdates = true }),
            activity,
            TimeProvider.System);

    private sealed class BlockingUpdateService : IAppUpdateService
    {
        public event EventHandler? Changed;
        public AppUpdateState State { get; } = new(AppUpdatePhase.Idle);
        public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool EligibleWhenStarted { get; private set; }
        public bool CompleteImmediately { get; init; }
        public Func<bool>? IsEligibleNow { get; private set; }
        public CancellationToken CheckToken { get; private set; }

        public Task CheckNowAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public async Task CheckAutomaticallyAsync(Func<bool> isEligible, CancellationToken cancellationToken = default)
        {
            IsEligibleNow = isEligible;
            EligibleWhenStarted = isEligible();
            CheckToken = cancellationToken;
            Started.TrySetResult(true);
            if (CompleteImmediately) return;
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        public Task RestartAndUpdateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeStudioActivity : IStudioActivity
    {
        private EventHandler? _changed;

        public StudioBusy Busy { get; private set; }
        public int ListenerCount { get; private set; }

        public event EventHandler? Changed
        {
            add
            {
                _changed += value;
                ListenerCount++;
            }
            remove
            {
                _changed -= value;
                ListenerCount--;
            }
        }

        public void SetBusy(StudioBusy busy)
        {
            Busy = busy;
            _changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
