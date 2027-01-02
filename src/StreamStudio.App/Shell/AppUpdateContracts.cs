using StreamStudio.Core.Common;

namespace StreamStudio.App.Shell;

public enum AppUpdatePhase
{
    Idle,
    Checking,
    UpToDate,
    Downloading,
    Ready,
    Restarting,
    Unavailable,
    Failed,
}

public sealed record AppUpdateState(AppUpdatePhase Phase, string? Version = null, int Progress = 0)
{
    public bool IsBusy => Phase is AppUpdatePhase.Checking or AppUpdatePhase.Downloading or AppUpdatePhase.Restarting;
}

public interface IAppUpdateService : INotifyChanged
{
    AppUpdateState State { get; }

    Task CheckNowAsync(CancellationToken cancellationToken = default);

    Task CheckAutomaticallyAsync(Func<bool> isEligible, CancellationToken cancellationToken = default);

    Task RestartAndUpdateAsync(CancellationToken cancellationToken = default);
}

internal abstract record AppUpdatePackage(string Version);

internal interface IAppUpdateClient
{
    bool IsInstalled { get; }

    AppUpdatePackage? PendingPackage { get; }

    Task<AppUpdatePackage?> CheckForUpdatesAsync(CancellationToken cancellationToken);

    Task DownloadUpdatesAsync(AppUpdatePackage package, Action<int> progress, CancellationToken cancellationToken);

    void ScheduleUpdateAndRestart(AppUpdatePackage package);
}
