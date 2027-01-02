using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StreamStudio.App.Hosting;
using StreamStudio.App.Shell;
using StreamStudio.Core.Logging;
using StreamStudio.Core.Processes;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tools;

namespace StreamStudio.App;

public sealed partial class App : Application
{
    /// <summary>Windows only waits about five seconds for an answer when it signs out, restarts or shuts down.</summary>
    private static readonly TimeSpan SignOutLimit = TimeSpan.FromSeconds(4.5);

    /// <summary>How long ReelForge gets to save before a quit goes ahead without it (it's stuck, if it hasn't answered).</summary>
    private static readonly TimeSpan EditorAnswerLimit = TimeSpan.FromSeconds(5);

    /// <summary>How long ReelForge's window gets to close when it's closed without saving.</summary>
    private static readonly TimeSpan EditorCloseLimit = TimeSpan.FromSeconds(1);

    /// <summary>After Stream Studio has closed, how long anything left (a stray thread, say) can keep it running.</summary>
    private static readonly TimeSpan LingerLimit = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The end-to-end tests' stand-in for a window that freezes while quitting (Windows has recorded freezes like that).
    /// Only a test copy, with a data folder of its own, ever looks at it.
    /// </summary>
    internal const string StuckQuitTestVariable = "STREAMSTUDIO_TEST_STUCK_QUIT";

    private readonly string[] _args;
    private readonly SingleInstanceSignals _signals;
    private readonly AppPaths _paths;
    private readonly CrashReportWriter _crashes;
    private readonly SessionMarker _marker;
    private readonly ToolDataMigrationResult? _toolsCheck;
    private readonly QuitCoordinator _cleanup;
    private readonly ExitWatchdog _exitWatchdog;
    private readonly CrashReportHooks _crashHooks;
    private WebApplication? _host;
    private ILogger<App>? _logger;
    private CancellationTokenSource? _watchCts;
    private WindowStallLog? _stallLog;
    private Task<bool>? _quit;
    private bool _quitting;
    private bool _signingOut;
    private bool _fatalStartup;

    public App() : this([], SingleInstanceSignals.Unnamed(), AppPaths.FromEnvironment()) { }

    internal App(string[] args, SingleInstanceSignals signals, AppPaths paths, ToolDataMigrationResult? toolsCheck = null)
    {
        _args = args;
        _signals = signals;
        _paths = paths;
        _crashes = CrashReportWriter.CreateStandalone(paths);
        _marker = new SessionMarker(paths);
        _cleanup = new QuitCoordinator(() => MainWindow);
        _crashHooks = new CrashReportHooks(_crashes, _marker, Dispatcher, () => MainWindow, () => _fatalStartup || _quitting);
        _toolsCheck = toolsCheck;
        _exitWatchdog = new ExitWatchdog(OnQuitStuck, ex => _logger?.LogWarning(ex, "The quit timer's last step failed."));
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
    }

    /// <summary>Set when Stream Studio should open again once it has closed (after settings were brought from another PC).</summary>
    internal bool RestartRequested { get; set; }

    /// <summary>Set when the OBS that Stream Studio opened had to stay open. It's said once Stream Studio has closed.</summary>
    internal string? ObsLeftOpenMessage => _cleanup.ObsLeftOpenMessage;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += _crashHooks.OnDispatcherUnhandledException;
        _crashHooks.Install();
        SessionEnding += OnSessionEnding;

        try
        {
            _paths.EnsureCreated();
            _marker.Begin();
            if (SingleInstanceSignals.IsTestCopy && Environment.GetEnvironmentVariable("STREAMSTUDIO_TEST_FAIL_STARTUP") == "1")
            {
                throw new InvalidOperationException("Test startup failure requested.");
            }
            _host = AppHost.Build(_args, _paths, _crashes);
            _cleanup.Host = _host;
            _logger = _host.Services.GetService<ILogger<App>>();
            _cleanup.Logger = _logger;
            _crashHooks.Logger = _logger;
            _crashHooks.Attach(_host.Services);
            if (_logger is not null)
            {
                _stallLog = WindowStallLog.Start(Dispatcher, _logger);
            }

            if (_toolsCheck is not null && _host.Services.GetService<ILoggerFactory>() is { } loggerFactory)
            {
                ToolDataMigration.Log(_toolsCheck, loggerFactory.CreateLogger(typeof(ToolDataMigration)));
            }

            // First, close anything an earlier Stream Studio left running (after Task Manager ended it, say).
            _cleanup.Helpers = _host.Services.GetService<HelperProcesses>();
            await _host.StartAsync();
            if (_quitting)
            {
                // Windows started signing out while Stream Studio was opening.
                return;
            }

            if (!StreamStudio.App.MainWindow.IsWebView2RuntimeAvailable())
            {
                var missing = new WebViewRuntimeWindow();
                missing.Closed += (_, _) => _ = ShutdownGracefullyAsync();
                MainWindow = missing;
                missing.Show();
                WatchOtherCopies();
                return;
            }

            var window = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = window;
            WatchOtherCopies();
            if (!_args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase)))
            {
                window.Show();
            }

            _cleanup.RestorePopOutWindows();
        }
        catch (Exception ex)
        {
            _fatalStartup = true;

            // Opening Stream Studio again now waits for this copy to close, instead of asking it for a window it doesn't have.
            TrySet(_signals.Closing);

            // The note first, as in CrashReportHooks: the log may not exist yet, and a failing log call must not lose it.
            // A start cut short by Windows signing out or by the user quitting isn't a failure, so it leaves no note.
            if (!_quitting)
            {
                _crashes.Write(CrashReportWriter.FatalSource, ex);
            }

            _logger?.LogCritical(ex, "Stream Studio could not start");
            ShowFatalStartupDialog(ex);
            await _cleanup.StopHostBestEffortAsync(TimeSpan.FromSeconds(1));
            Shutdown(-1);
        }
    }

    /// <summary>Quits Stream Studio and closes everything it started.</summary>
    public Task ShutdownGracefullyAsync() => ShutdownGracefullyAsync(QuitReason.User);

    /// <summary>Quits Stream Studio and closes everything it started. Asking again while it's quitting does nothing new.</summary>
    /// <param name="beforeCleanup">Runs as the first normal-cleanup step, ending the stream, for example.</param>
    /// <param name="commitUpdate">Rechecks activity and schedules the update after editor approval.</param>
    internal Task<bool> ShutdownGracefullyAsync(QuitReason reason, Func<Task>? beforeCleanup = null, Func<Task<bool>>? commitUpdate = null)
    {
        if (!Dispatcher.CheckAccess())
        {
            if (Dispatcher.HasShutdownStarted)
            {
                return Task.FromResult(false);
            }

            // The time limit counts from the request (the installer is already waiting), even if the window's thread is busy.
            _exitWatchdog.Arm(QuitPlan.For(reason).EndBy);
            return Dispatcher.InvokeAsync(() => ShutdownGracefullyAsync(reason, beforeCleanup, commitUpdate)).Task.Unwrap();
        }

        if (reason == QuitReason.SignOut) _signingOut = true;
        if (_quitting)
        {
            if (reason == QuitReason.SignOut)
            {
                // Windows won't wait long, so the quit that's under way has to end sooner.
                _exitWatchdog.Arm(QuitPlan.For(QuitReason.SignOut).EndBy);
                if (_host?.Services.GetService<StreamStudio.App.Recording.IReelForgeEditor>() is { } editor)
                    _ = editor.CloseAsync(force: true);
            }

            return commitUpdate is not null ? Task.FromResult(false) : _quit ?? Task.FromResult(false);
        }

        _quitting = true;
        _quit = QuitAsync(reason, beforeCleanup, commitUpdate);
        return _quit;
    }

    /// <summary>
    /// The editor is checked before a user-requested quit commits. Then Stream Studio stops everything it started;
    /// whatever of its own is still running after the plan's time limit is ended. OBS is never ended: it's only asked to close.
    /// If anything is still stuck at the plan's <see cref="QuitPlan.EndBy"/>, counted from when the quit was asked for
    /// (the editor's time included), Stream Studio ends itself.
    /// </summary>
    private async Task<bool> QuitAsync(QuitReason reason, Func<Task>? beforeCleanup, Func<Task<bool>>? commitUpdate)
    {
        var stopwatch = Stopwatch.StartNew();
        var plan = QuitPlan.For(reason);
        _logger?.LogInformation("Quitting ({Reason}): closing everything Stream Studio started.", reason);
        _exitWatchdog.Arm(plan.EndBy);
        var recorder = commitUpdate is not null && !_signingOut
            ? _host?.Services.GetService<SoundRecorder>()
            : null;
        if (recorder is not null && !recorder.TryHoldForUpdate())
        {
            _exitWatchdog.Disarm();
            _quitting = false;
            _quit = null;
            MessageBox.Show("Save or discard your sound recording before restarting to update.", "Sound recorder is open", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        if (!await EditorAllowsQuitAsync(reason))
        {
            recorder?.ReleaseUpdateHold();
            _exitWatchdog.Disarm();
            _logger?.LogInformation("Stream Studio stayed open because ReelForge could not close safely.");
            _quitting = false;
            _quit = null;
            RestartRequested = false;
            return false;
        }

        var updateScheduled = false;
        if (commitUpdate is not null && !_signingOut)
        {
            try
            {
                updateScheduled = await commitUpdate();
            }
            catch
            {
                recorder?.ReleaseUpdateHold();
                _exitWatchdog.Disarm();
                _quitting = false;
                _quit = null;
                throw;
            }

            if (!updateScheduled)
            {
                recorder?.ReleaseUpdateHold();
                _exitWatchdog.Disarm();
                _logger?.LogInformation("Stream Studio stayed open because the update is no longer safe to start.");
                _quitting = false;
                _quit = null;
                RestartRequested = false;
                return false;
            }
        }

        if (_signingOut)
        {
            reason = QuitReason.SignOut;
            plan = QuitPlan.For(reason);
        }

        TrySet(_signals.Closing);
        _marker.End();
        _watchCts?.Cancel();
        _cleanup.HideWindowForQuit();
        _host?.Services.GetService<CloseQuestions>()?.CancelPending();
        await _cleanup.DisposeTrayIconAsync(CancellationToken.None);
        FreezeIfATestAsks();

        var cleanup = _cleanup.CleanUpAsync(plan, beforeCleanup);

        // Shorter when ReelForge took a while, so the last steps below still finish before the time limit.
        var cleanupWait = plan.CleanUpWait(_exitWatchdog.TimeLeft ?? plan.EndBy);
        if (await Task.WhenAny(cleanup, Task.Delay(cleanupWait)) != cleanup)
        {
            _logger?.LogWarning("Closing everything took longer than {Seconds} seconds, so Stream Studio stopped waiting.", Math.Round(cleanupWait.TotalSeconds, 1));
        }

        if (_cleanup.Helpers is { } helpers)
        {
            try
            {
                if (helpers.RunningCount > 0)
                {
                    helpers.EndAll();
                    await helpers.WaitUntilAllClosedAsync(TimeSpan.FromMilliseconds(500));
                }

                helpers.CompleteQuit();
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Couldn't check that all of Stream Studio's helper programs have closed");
            }
        }

        _logger?.LogInformation("Shutdown cleanup completed in {ElapsedMilliseconds} ms ({Steps}).", stopwatch.ElapsedMilliseconds, _cleanup.QuitStepsSoFar());
        await _cleanup.FlushLogsBestEffortAsync(TimeSpan.FromMilliseconds(reason == QuitReason.SignOut ? 250 : 500));
        Shutdown();
        return commitUpdate is null || updateScheduled;
    }

    /// <summary>
    /// ReelForge saves before Stream Studio quits, and can hold a quit she asked for: when it's still opening a recording,
    /// or its save failed. If it doesn't answer at all (its page is stuck), it's closed without saving rather than holding
    /// the quit up forever. Signing out never waits for it.
    /// </summary>
    private async Task<bool> EditorAllowsQuitAsync(QuitReason reason)
    {
        if (_host?.Services.GetService<StreamStudio.App.Recording.IReelForgeEditor>() is not { } editor)
        {
            return true;
        }

        var force = reason == QuitReason.SignOut;
        var limit = force ? EditorCloseLimit : EditorAnswerLimit;
        Task<bool> close;
        try
        {
            close = editor.CloseAsync(force);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "ReelForge could not save before Stream Studio quit");
            return _signingOut;
        }

        if (await Task.WhenAny(close, Task.Delay(limit)) == close)
        {
            try
            {
                return await close || _signingOut;
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "ReelForge could not save before Stream Studio quit");
                return _signingOut;
            }
        }

        _ = close.ContinueWith(static t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        _logger?.LogWarning("ReelForge didn't answer within {Seconds} seconds, so it was closed without saving.", limit.TotalSeconds);
        if (!force)
        {
            try
            {
                await editor.CloseAsync(force: true).WaitAsync(EditorCloseLimit);
            }
            catch (Exception ex)
            {
                _logger?.LogDebug(ex, "ReelForge's window didn't close in time; it closes with Stream Studio");
            }
        }

        return true;
    }

    /// <summary>
    /// The quit's <see cref="QuitPlan.EndBy"/> passed and something is still stuck (on the exit watchdog's thread):
    /// Stream Studio ends itself, and its helper programs end with it. OBS isn't one of them.
    /// </summary>
    private void OnQuitStuck(TimeSpan limit)
    {
        try
        {
            var steps = _cleanup.QuitStepsSoFar();
            _logger?.LogWarning("Closing took longer than {Seconds} seconds (finished: {Steps}), so Stream Studio ended itself; its helper programs ended with it.", limit.TotalSeconds, steps.Length == 0 ? "none" : steps);
            _cleanup.FlushLogsBestEffortAsync(TimeSpan.FromMilliseconds(500)).Wait(TimeSpan.FromMilliseconds(750));
        }
        finally
        {
            ExitWatchdog.EndThisProcess(ExitWatchdog.StuckExitCode);
        }
    }

    /// <summary>Called once the window and everything Stream Studio started have closed: the quit finished in time.</summary>
    internal void QuitFinished()
    {
        _exitWatchdog.Dispose();
        _stallLog?.Dispose();
    }

    private static void FreezeIfATestAsks()
    {
        if (SingleInstanceSignals.IsTestCopy && Environment.GetEnvironmentVariable(StuckQuitTestVariable) == "1")
        {
            Thread.Sleep(Timeout.Infinite);
        }
    }

    /// <summary>
    /// The last thing before Stream Studio's Main returns: if anything (a stray thread, say) keeps the process running
    /// after that, it ends a few seconds later anyway, so no Stream Studio is ever left running without its window.
    /// </summary>
    internal void EndSoonIfStillRunning(int exitCode)
    {
        var last = new ExitWatchdog(_ =>
        {
            try
            {
                _logger?.LogWarning("Something kept Stream Studio running after it had closed, so it ended itself.");
                _cleanup.FlushLogsBestEffortAsync(TimeSpan.FromMilliseconds(250)).Wait(TimeSpan.FromMilliseconds(500));
            }
            finally
            {
                ExitWatchdog.EndThisProcess(exitCode);
            }
        });
        last.Arm(LingerLimit);
    }

    /// <summary>Listens for another copy of Stream Studio (asking to see the window) and for the installer (asking to quit).</summary>
    private void WatchOtherCopies()
    {
        if (_watchCts is not null)
        {
            return;
        }

        _watchCts = new CancellationTokenSource();
        var token = _watchCts.Token;
        new Thread(() => WatchOtherCopies(token)) { IsBackground = true, Name = "Stream Studio other copies" }.Start();
    }

    private void WatchOtherCopies(CancellationToken token)
    {
        List<WaitHandle> handles = [token.WaitHandle, _signals.Show, _signals.Quit, _signals.Uninstall];
        if (_signals.TrayQuit is { } trayQuit)
        {
            handles.Add(trayQuit);
        }

        var waitOn = handles.ToArray();
        while (true)
        {
            int signal;
            try
            {
                signal = WaitHandle.WaitAny(waitOn);
            }
            catch (ObjectDisposedException)
            {
                return;
            }

            if (signal == 0 || token.IsCancellationRequested)
            {
                return;
            }

            switch (signal)
            {
                case 1:
                    _ = Dispatcher.InvokeAsync(ShowForAnotherCopy);
                    break;
                case 2:
                    _logger?.LogInformation("An update is being installed, so Stream Studio is quitting.");
                    _ = ShutdownGracefullyAsync(QuitReason.Update);
                    break;
                case 3:
                    _logger?.LogInformation("Stream Studio is being uninstalled, so it's quitting.");
                    _ = ShutdownGracefullyAsync(QuitReason.Uninstall);
                    break;
                case 4:
                    // The end-to-end tests' stand-in for clicking Quit on the tray icon.
                    _ = Dispatcher.InvokeAsync(() => _host?.Services.GetService<IShellService>()?.RequestQuit());
                    break;
            }
        }
    }

    private void ShowForAnotherCopy()
    {
        if (_quitting)
        {
            // It can't show a window any more; the other copy waits for this one to finish closing and then opens.
            return;
        }

        _logger?.LogDebug("Another copy was started, so the window is being shown.");
        switch (MainWindow)
        {
            case IMainWindowController controller:
                controller.ShowAndActivate();
                break;
            case { } window:
                window.Show();
                window.Activate();
                break;
        }

        _logger?.LogDebug("The window was shown for another copy.");
        TrySet(_signals.Shown);
    }

    private static void TrySet(EventWaitHandle signal)
    {
        try
        {
            signal.Set();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _watchCts?.Cancel();
        _marker.End();
        _stallLog?.Dispose();
        if (!_quitting && _host is not null && !_cleanup.HostStopped)
        {
            try
            {
                var task = Task.Run(async () =>
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await _host.StopAsync(cts.Token);
                    await _host.DisposeAsync();
                });
                task.Wait(TimeSpan.FromSeconds(2));
            }
            catch (Exception ex) { _logger?.LogWarning(ex, "Final shutdown cleanup did not finish cleanly"); }
        }
        base.OnExit(e);
    }

    private void ShowFatalStartupDialog(Exception exception)
    {
        if (SingleInstanceSignals.IsTestCopy)
        {
            // A test copy only logs it: a message box plays a Windows sound, which could be heard on a live stream.
            return;
        }

        var message = $"Stream Studio couldn't start.\n\nLogs: {_paths.LogsDir}";
        MessageBox.Show(message, "Stream Studio couldn't start", MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK, MessageBoxOptions.DefaultDesktopOnly);
    }

    /// <summary>
    /// Windows is signing out, restarting or shutting down. It only waits a few seconds for an answer, so Stream Studio
    /// closes everything here, quickly, before answering. OBS is left to Windows, which closes it too.
    /// </summary>
    private void OnSessionEnding(object sender, SessionEndingCancelEventArgs e)
    {
        // Windows may end the process before OnExit runs; that is a normal way out, not a crash.
        _marker.End();
        _logger?.LogInformation("Windows is {What}, so Stream Studio is quitting.", e.ReasonSessionEnding == ReasonSessionEnding.Logoff ? "signing out" : "shutting down or restarting");
        var quit = ShutdownGracefullyAsync(QuitReason.SignOut);
        if (quit.IsCompleted)
        {
            return;
        }

        var frame = new DispatcherFrame();
        var limit = new DispatcherTimer(SignOutLimit, DispatcherPriority.Send, (_, _) => frame.Continue = false, Dispatcher);
        _ = quit.ContinueWith(_ => frame.Continue = false, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        try
        {
            Dispatcher.PushFrame(frame);
        }
        catch (InvalidOperationException ex)
        {
            _logger?.LogDebug(ex, "Couldn't wait for the clean-up while Windows signs out");
        }
        finally
        {
            limit.Stop();
        }
    }
}
