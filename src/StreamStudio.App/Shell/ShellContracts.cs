namespace StreamStudio.App.Shell;

public sealed class FilesDroppedEventArgs(string zoneId, IReadOnlyList<string> paths) : EventArgs
{
    public string ZoneId { get; } = zoneId;
    public IReadOnlyList<string> Paths { get; } = paths;
}

public interface IFileDropService
{
    event EventHandler<FilesDroppedEventArgs>? FilesDropped;
}

public interface IFilePickerService
{
    Task<IReadOnlyList<string>> PickFilesAsync(string title, string filter, bool multiple, CancellationToken cancellationToken = default);
    Task<string?> PickSaveFileAsync(string title, string filter, string? defaultName, CancellationToken cancellationToken = default);
}

public interface IClipboardService
{
    Task SetTextAsync(string text, CancellationToken cancellationToken = default);
    Task<string?> GetTextAsync(CancellationToken cancellationToken = default);
}

public interface IShellService
{
    void ShowMainWindow();
    void NavigateTo(string route);
    void OpenExternal(string url);
    void OpenFolder(string path);
    void RequestQuit();

    /// <summary>Quits like <see cref="RequestQuit"/>, then opens Stream Studio again.</summary>
    void RequestRestart();

    /// <summary>Schedules the updater only after quit is approved, then closes the app. Returns false if quit is refused.</summary>
    Task<bool> RequestUpdateRestartAsync(Action scheduleUpdate);
}

public interface IShellNavigationRegistry
{
    void SetNavigationManager(Microsoft.AspNetCore.Components.NavigationManager navigationManager);
}

internal interface IMainWindowController
{
    bool IsForeground { get; }
    void ShowAndActivate();
    void RequestQuit();
    Task<bool> RequestUpdateRestartAsync(Action scheduleUpdate);
    void ApplyTheme(StreamStudio.Core.Settings.ThemePreference theme);
}

internal sealed class FileDropService : IFileDropService
{
    public event EventHandler<FilesDroppedEventArgs>? FilesDropped;

    public void Raise(string zoneId, IReadOnlyList<string> paths) => FilesDropped?.Invoke(this, new FilesDroppedEventArgs(zoneId, paths));
}
