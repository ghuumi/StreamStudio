using Microsoft.Extensions.Hosting;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Settings;

namespace StreamStudio.App.Shell;

internal sealed class AppUpdateWorker(IAppUpdateService updates, ISettingsService settings, IRelayEngine relay, TimeProvider time)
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
            var live = relay.Status.LiveSince is not null;
            if (settings.Current.AutomaticUpdates && !live)
            {
                await updates.CheckNowAsync(stoppingToken);
            }

            await Task.Delay(live ? LiveRetryInterval : CheckInterval, time, stoppingToken);
        }
    }
}
