using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using StreamStudio.Core.Shell;

namespace StreamStudio.App.Shell;

internal sealed class WpfFilePickerService : IFilePickerService
{
    public Task<IReadOnlyList<string>> PickFilesAsync(string title, string filter, bool multiple, CancellationToken cancellationToken = default)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = NormalizeFilter(filter), Multiselect = multiple, CheckFileExists = true };
        var result = dialog.ShowDialog(Application.Current.MainWindow) == true ? (IReadOnlyList<string>)dialog.FileNames : [];
        return Task.FromResult(result);
    }

    internal const string TestSavePathVariable = "STREAMSTUDIO_TEST_SAVE_PATH";

    public Task<string?> PickSaveFileAsync(string title, string filter, string? defaultName, CancellationToken cancellationToken = default)
    {
        // A test copy of the app (own data folder) has no one to click a dialog, so a test names the file instead.
        if (SingleInstanceSignals.IsTestCopy && Environment.GetEnvironmentVariable(TestSavePathVariable) is { Length: > 0 } testPath)
        {
            return Task.FromResult<string?>(testPath);
        }

        var dialog = new SaveFileDialog { Title = title, Filter = NormalizeFilter(filter), FileName = defaultName ?? string.Empty, AddExtension = true };
        return Task.FromResult(dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null);
    }

    private static string NormalizeFilter(string filter) => string.IsNullOrWhiteSpace(filter) ? "All files (*.*)|*.*" : filter;
}

internal sealed class WpfClipboardService : IClipboardService
{
    public async Task SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        await RetryAsync(() => { Clipboard.SetText(text); return true; }, cancellationToken);
    }

    public async Task<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        string? value = null;
        await RetryAsync(() => { value = Clipboard.ContainsText() ? Clipboard.GetText() : null; return true; }, cancellationToken);
        return value;
    }

    private static async Task RetryAsync(Func<bool> action, CancellationToken cancellationToken)
    {
        Exception? last = null;
        for (var i = 0; i < 8; i++)
        {
            try { if (action()) return; }
            catch (ExternalException ex) { last = ex; }
            await Task.Delay(50, cancellationToken);
        }
        if (last is not null) throw last;
    }
}

internal sealed class ShellService(ILogger<ShellService> logger) : IShellService, IShellNavigationRegistry
{
    private NavigationManager? _navigation;

    public void SetNavigationManager(NavigationManager navigationManager) => _navigation = navigationManager;

    public void ShowMainWindow() => (Application.Current.MainWindow as IMainWindowController)?.ShowAndActivate();

    public void NavigateTo(string route)
    {
        if (_navigation is not null) _navigation.NavigateTo(route);
        else ShowMainWindow();
    }

    public void OpenExternal(string url)
    {
        if (ExternalUrlPolicy.ParseAllowed(url) is not { } uri) return;

        // The browser isn't Stream Studio's to watch: holding on to it would keep its record in Windows after it closes.
        try { Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { logger.LogWarning(ex, "Could not open external URL"); }
    }

    public void OpenFolder(string path)
    {
        try
        {
            if (Directory.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) { logger.LogWarning(ex, "Could not open folder {Path}", path); }
    }

    public void RequestQuit()
    {
        if (Application.Current.MainWindow is IMainWindowController controller) controller.RequestQuit();
        else if (Application.Current is App app) _ = app.ShutdownGracefullyAsync();
        else Application.Current.Shutdown();
    }

    public void RequestRestart()
    {
        if (Application.Current is App app) app.RestartRequested = true;
        RequestQuit();
    }

    public Task<bool> RequestUpdateRestartAsync(Action scheduleUpdate)
    {
        var application = Application.Current;
        if (!application.Dispatcher.CheckAccess())
        {
            return application.Dispatcher.InvokeAsync(() => RequestUpdateRestartAsync(scheduleUpdate)).Task.Unwrap();
        }

        return application.MainWindow is IMainWindowController controller
            ? controller.RequestUpdateRestartAsync(scheduleUpdate)
            : Task.FromResult(false);
    }
}

