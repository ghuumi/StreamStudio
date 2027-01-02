using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Velopack;
using Velopack.Locators;
using StreamStudio.App.Shell;
using StreamStudio.Core.SettingsTransfer;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tools;

namespace StreamStudio.App;

public static partial class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var paths = AppPaths.FromEnvironment();
        var testLocator = SingleInstanceSignals.IsTestCopy ? TestCopyLocator(paths) : null;
        var velopack = VelopackApp.Build()
            .SetAutoApplyOnStartup(false)
            .OnAfterInstallFastCallback(_ => { ToolDataMigration.MigrateAfterInstall(paths); })
            // Before an update replaces the app, the open copy quits cleanly, so nothing it started still holds files.
            .OnBeforeUpdateFastCallback(_ => SingleInstanceHandoff.AskRunningCopyToQuit(uninstall: false, SingleInstanceHandoff.DefaultWait))
            .OnBeforeUninstallFastCallback(_ =>
            {
                SingleInstanceHandoff.AskRunningCopyToQuit(uninstall: true, SingleInstanceHandoff.DefaultWait);
                StartupRunKeyService.RemoveForUninstall(Environment.ProcessPath);
                ToolDataMigration.RemoveLocalDataForUninstall(paths);
            });
        if (testLocator is not null)
        {
            velopack = velopack.SetLocator(testLocator);
        }

        velopack.Run();
        if (testLocator?.ExitCode is { } hookExitCode)
        {
            // An installer hook ran. An installed copy exits inside Run(); the stand-in only records the exit code.
            return hookExitCode;
        }

        var mutexName = SingleInstanceNames.ForRoamingRoot(paths.RoamingRoot);
        using var signals = SingleInstanceSignals.Create(mutexName, SingleInstanceSignals.IsTestCopy);
        using var mutex = new Mutex(initiallyOwned: true, mutexName, out var createdNew);
        if (!createdNew && !WaitForOpenCopy(mutex, signals))
        {
            return 0;
        }

        signals.ResetForNewOwner();

        // Settings brought from another PC replace this PC's now, before anything reads them.
        PendingSettingsRestore.ApplyIfWaiting(paths);

        // Only the copy that's opening checks the tools, and before it starts any. Opening Stream Studio again while
        // it's open (in the tray, live, or still closing) never gets here, so it can't touch tools that are in use.
        var toolsCheck = ToolDataMigration.CheckAtStartup(paths, mutex);
        var app = new App(args, signals, paths, toolsCheck);
        int exitCode;
        try
        {
            app.InitializeComponent();
            exitCode = app.Run();
        }
        finally
        {
            try
            {
                mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }
        }

        // The window and everything Stream Studio started have closed, so the quit's time limit is off: the note below
        // waits for her.
        app.QuitFinished();

        // Asked for after bringing settings from another PC: the new copy opens with them. It waits for this one's lock.
        if (app.RestartRequested && Environment.ProcessPath is { } exe)
        {
            try
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false })?.Dispose();
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                // She can open Stream Studio herself; the settings are swapped in whenever it next opens.
            }
        }

        // Said once Stream Studio has gone, so opening it again isn't held up by the message. A test copy only logs it:
        // a message box plays a Windows sound, and that could be heard on a stream that's live on the same PC.
        if (app.ObsLeftOpenMessage is { } message && !SingleInstanceSignals.IsTestCopy)
        {
            MessageBox.Show(message, "OBS is still open", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        app.EndSoonIfStillRunning(exitCode);
        return exitCode;
    }

    /// <summary>
    /// Stream Studio is already open, so it's asked to show its window. If it's still closing it can't, so this copy
    /// waits until it has closed and then opens. Returns true when this copy should open.
    /// </summary>
    private static bool WaitForOpenCopy(Mutex mutex, SingleInstanceSignals signals)
    {
        signals.Shown.Reset();
        AllowSetForegroundWindow(ASFW_ANY);
        signals.Show.Set();
        var outcome = RelaunchWait.Run(
            timeout => WaitForLockOrShown(mutex, signals.Shown, timeout),
            () => signals.Closing.WaitOne(0),
            AskToKeepWaiting,
            RelaunchWait.DefaultTimeout);
        return outcome == RelaunchOutcome.OpenHere;
    }

    private static SingleInstanceSignal WaitForLockOrShown(Mutex mutex, WaitHandle shown, TimeSpan timeout)
    {
        try
        {
            return WaitHandle.WaitAny([mutex, shown], timeout) switch
            {
                0 => SingleInstanceSignal.Acquired,
                1 => SingleInstanceSignal.Shown,
                _ => SingleInstanceSignal.TimedOut,
            };
        }
        catch (AbandonedMutexException ex) when (ex.MutexIndex <= 0)
        {
            // The open copy ended without letting go (Task Manager, a crash), so the lock is now this copy's.
            return SingleInstanceSignal.Acquired;
        }
    }

    /// <summary>
    /// A copy with its own data folder (tests, development) isn't installed. Velopack would otherwise log into the
    /// shared %LOCALAPPDATA%\velopack folder that the installed Stream Studio uses, so it gets a stand-in that keeps
    /// to this copy's folder. Installer hooks (--veloapp-obsolete and so on) still run through it.
    /// </summary>
    private static TestVelopackLocator TestCopyLocator(AppPaths paths)
    {
        var packagesDir = Path.Combine(paths.LocalRoot, "velopack");
        Directory.CreateDirectory(packagesDir);
        var version = typeof(Program).Assembly.GetName().Version ?? new Version(0, 0, 0);
        return new TestVelopackLocator("StreamStudio", version.ToString(3), packagesDir, logger: null);
    }

    // A test copy gives up quietly: a message box plays a Windows sound, which could be heard on a live stream.
    private static bool AskToKeepWaiting() => !SingleInstanceSignals.IsTestCopy && MessageBox.Show(
        "Stream Studio is still closing from last time, and it's taking longer than usual.\n\nKeep waiting? Stream Studio opens as soon as it has finished closing.",
        "Stream Studio is still closing",
        MessageBoxButton.YesNo,
        MessageBoxImage.Information,
        MessageBoxResult.Yes) == MessageBoxResult.Yes;

    private const uint ASFW_ANY = 0xFFFFFFFF;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(uint dwProcessId);
}
