using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using Velopack;

namespace StreamStudio.App.Shell;

internal sealed class AppUpdateService : IAppUpdateService
{
    private readonly IAppUpdateClient _client;
    private readonly IShellService _shell;
    private readonly ILogger<AppUpdateService> _logger;
    private readonly SemaphoreSlim _operation = new(1, 1);
    private readonly ObservableState<AppUpdateState> _state;
    private AppUpdatePackage? _downloaded;

    public AppUpdateService(IAppUpdateClient client, IShellService shell, ILogger<AppUpdateService> logger)
    {
        _client = client;
        _shell = shell;
        _logger = logger;
        _state = new ObservableState<AppUpdateState>(
            new AppUpdateState(AppUpdatePhase.Idle),
            this,
            listenerFailed: ex => logger.LogWarning(ex, "An app update listener could not draw the change."));
        try
        {
            if ((_downloaded = client.PendingPackage) is { } pending)
            {
                SetReady(pending);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the downloaded Stream Studio update.");
        }
    }

    public AppUpdateState State => _state.Current;

    public event EventHandler? Changed
    {
        add => _state.Changed += value;
        remove => _state.Changed -= value;
    }

    public Task CheckNowAsync(CancellationToken cancellationToken = default) =>
        CheckAsync(isEligible: null, cancellationToken);

    public Task CheckAutomaticallyAsync(Func<bool> isEligible, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(isEligible);
        return CheckAsync(isEligible, cancellationToken);
    }

    private async Task CheckAsync(Func<bool>? isEligible, CancellationToken cancellationToken)
    {
        await _operation.WaitAsync(cancellationToken);
        try
        {
            if (State.Phase == AppUpdatePhase.Restarting)
            {
                return;
            }

            if (isEligible is not null && !isEligible())
            {
                return;
            }

            if (!_client.IsInstalled)
            {
                SetState(AppUpdatePhase.Unavailable);
                return;
            }

            var fallback = _downloaded ??= _client.PendingPackage;

            SetState(AppUpdatePhase.Checking);
            if (isEligible is not null && !isEligible())
            {
                RestoreFallback(fallback);
                return;
            }

            var package = await _client.CheckForUpdatesAsync(cancellationToken);

            if (isEligible is not null && !isEligible())
            {
                RestoreFallback(fallback);
                return;
            }

            if (package is null)
            {
                if (fallback is null)
                {
                    SetState(AppUpdatePhase.UpToDate);
                }
                else
                {
                    SetReady(fallback);
                }

                return;
            }

            if (fallback is not null && !IsNewerVersion(package.Version, fallback.Version))
            {
                SetReady(fallback);
                return;
            }

            SetState(AppUpdatePhase.Downloading, package.Version);
            if (isEligible is not null && !isEligible())
            {
                RestoreFallback(fallback);
                return;
            }

            try
            {
                await _client.DownloadUpdatesAsync(
                    package,
                    progress => SetState(AppUpdatePhase.Downloading, package.Version, Math.Clamp(progress, 0, 100)),
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                RestoreFallback(RefreshPendingPackage());
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not download the Stream Studio update.");
                var remaining = RefreshPendingPackage();
                if (remaining is null)
                {
                    SetState(AppUpdatePhase.Failed);
                }
                else
                {
                    SetReady(remaining);
                }

                return;
            }

            _downloaded = package;
            SetReady(package);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            RestoreFallback(_downloaded);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not prepare the Stream Studio update check.");
            if (_downloaded is { } fallback)
            {
                RestoreFallback(fallback);
            }
            else
            {
                SetState(AppUpdatePhase.Failed);
            }
        }
        finally
        {
            _operation.Release();
        }
    }

    private AppUpdatePackage? RefreshPendingPackage()
    {
        try
        {
            return _downloaded = _client.PendingPackage;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read the downloaded Stream Studio update.");
            _downloaded = null;
            return null;
        }
    }

    public async Task RestartAndUpdateAsync(CancellationToken cancellationToken = default)
    {
        await _operation.WaitAsync(cancellationToken);
        try
        {
            if (State.Phase == AppUpdatePhase.Restarting)
            {
                return;
            }

            var package = _downloaded ??= _client.PendingPackage;
            if (package is null)
            {
                SetState(AppUpdatePhase.Failed);
                return;
            }

            SetState(AppUpdatePhase.Restarting, package.Version);
            var approved = await _shell.RequestUpdateRestartAsync(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                _client.ScheduleUpdateAndRestart(package);
            });
            if (!approved)
            {
                SetReady(package);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not start the Stream Studio update.");
            SetState(AppUpdatePhase.Failed, _downloaded?.Version);
        }
        finally
        {
            _operation.Release();
        }
    }

    private void SetReady(AppUpdatePackage package) => SetState(AppUpdatePhase.Ready, package.Version, 100);

    private void RestoreFallback(AppUpdatePackage? fallback)
    {
        _downloaded = fallback;
        if (fallback is null)
        {
            SetState(AppUpdatePhase.Idle);
        }
        else
        {
            SetReady(fallback);
        }
    }

    private static bool IsNewerVersion(string candidate, string current) =>
        SemanticVersion.TryParse(candidate, out var candidateVersion)
        && SemanticVersion.TryParse(current, out var currentVersion)
        && candidateVersion > currentVersion;

    private void SetState(AppUpdatePhase phase, string? version = null, int progress = 0) =>
        _state.Update(_ => new AppUpdateState(phase, version, progress));
}
