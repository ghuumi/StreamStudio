using Microsoft.Extensions.Hosting;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Settings;

namespace StreamStudio.App.Shell;

internal sealed class AppUpdateWorker(
    IAppUpdateService updates,
    ISettingsService settings,
    IStudioActivity activity,
    TimeProvider time)
    : BackgroundService
{
    internal static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(5);
    internal static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);
    internal static readonly TimeSpan LiveRetryInterval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(StartupDelay, time, stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            if (settings.Current.AutomaticUpdates)
            {
                var pausedForStreaming = await CheckAutomaticallyWhenNotStreamingAsync(stoppingToken);
                var retryInterval = NextCheckInterval(activity.Busy, pausedForStreaming);
                await Task.Delay(retryInterval, time, stoppingToken);
                continue;
            }

            await Task.Delay(NextCheckInterval(activity.Busy, pausedForStreaming: false), time, stoppingToken);
        }
    }

    internal async Task<bool> CheckAutomaticallyWhenNotStreamingAsync(CancellationToken stoppingToken)
    {
        using var checkCancellation = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var pausedForStreaming = 0;

        void OnActivity(object? sender, EventArgs e)
        {
            if (activity.Busy != StudioBusy.Streaming) return;

            Interlocked.Exchange(ref pausedForStreaming, 1);
            try
            {
                checkCancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The check has already ended.
            }
        }

        activity.Changed += OnActivity;
        try
        {
            // Catch a stream that began after the worker's previous check.
            OnActivity(this, EventArgs.Empty);
            await updates.CheckAutomaticallyAsync(
                () => settings.Current.AutomaticUpdates && activity.Busy != StudioBusy.Streaming,
                checkCancellation.Token);
        }
        catch (OperationCanceledException) when (
            Volatile.Read(ref pausedForStreaming) != 0 && !stoppingToken.IsCancellationRequested)
        {
            // Activity-triggered cancellation is expected; host shutdown still propagates.
        }
        finally
        {
            activity.Changed -= OnActivity;
        }

        return Volatile.Read(ref pausedForStreaming) != 0;
    }

    internal static TimeSpan NextCheckInterval(StudioBusy busy, bool pausedForStreaming) =>
        busy == StudioBusy.Streaming || pausedForStreaming ? LiveRetryInterval : CheckInterval;
}
