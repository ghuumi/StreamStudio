using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;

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
    }

    public AppUpdateState State => _state.Current;

    public event EventHandler? Changed
    {
        add => _state.Changed += value;
        remove => _state.Changed -= value;
    }

    public async Task CheckNowAsync(CancellationToken cancellationToken = default)
    {
        await _operation.WaitAsync(cancellationToken);
        try
        {
            if (State.Phase == AppUpdatePhase.Restarting)
            {
                return;
            }

            if (!_client.IsInstalled)
            {
                SetState(AppUpdatePhase.Unavailable);
                return;
            }

            if ((_downloaded ??= _client.PendingPackage) is { } pending)
            {
                SetReady(pending);
                return;
            }

            SetState(AppUpdatePhase.Checking);
            var package = await _client.CheckForUpdatesAsync(cancellationToken);
            if (package is null)
            {
                SetState(AppUpdatePhase.UpToDate);
                return;
            }

            SetState(AppUpdatePhase.Downloading, package.Version);
            await _client.DownloadUpdatesAsync(
                package,
                progress => SetState(AppUpdatePhase.Downloading, package.Version, Math.Clamp(progress, 0, 100)),
                cancellationToken);
            _downloaded = package;
            SetReady(package);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _downloaded = null;
            SetState(AppUpdatePhase.Idle);
            throw;
        }
        catch (Exception ex)
        {
            _downloaded = null;
            _logger.LogWarning(ex, "Could not check or download the latest Stream Studio release.");
            SetState(AppUpdatePhase.Failed);
        }
        finally
        {
            _operation.Release();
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
            _client.ScheduleUpdateAndRestart(package);
            _shell.RequestUpdateRestart();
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

    private void SetState(AppUpdatePhase phase, string? version = null, int progress = 0) =>
        _state.Update(_ => new AppUpdateState(phase, version, progress));
}
