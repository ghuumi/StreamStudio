using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using System.Windows.Automation;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tools;
using StreamStudio.Core.Sounds.Recorder;

namespace StreamStudio.App.Recording;

public interface IReelForgeEditor
{
    /// <param name="segments">Pieces of the video to keep (jump cuts); null opens the whole video.</param>
    Task OpenAsync(
        string? filePath = null,
        IReadOnlyList<Core.Recording.EditSegment>? segments = null,
        string? projectName = null);
    Task<bool> CloseAsync(bool force = false);
}

internal sealed class ReelForgeEditor(AppPaths paths, IStudioStateProvider studio, ILogger<ReelForgeEditor> logger, IToolLocator? tools = null) : IReelForgeEditor
{
    private EditorWindow? _window;

    public Task OpenAsync(
        string? filePath = null,
        IReadOnlyList<Core.Recording.EditSegment>? segments = null,
        string? projectName = null) => Application.Current.Dispatcher.InvokeAsync(async () =>
    {
        if (_window is null)
        {
            _window = new EditorWindow(paths, studio, logger, tools) { Owner = Application.Current.MainWindow };
            _window.Closed += (_, _) => _window = null;
        }
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
        try { await _window.OpenAsync(filePath, segments, projectName); }
        catch (COMException ex) { throw new InvalidOperationException("ReelForge could not open. Close its window and try again.", ex); }
    }).Task.Unwrap();

    public Task<bool> CloseAsync(bool force = false) => Application.Current.Dispatcher.InvokeAsync(async () =>
    {
        if (_window is { } window) return await window.SaveAndCloseAsync(force);
        return true;
    }).Task.Unwrap();

    private sealed class EditorWindow : Window
    {
        private const string Host = "reelforge.streamstudio.local";

        /// <summary>How long ReelForge's page gets to run a request before it's taken to be busy (or stuck).</summary>
        private static readonly TimeSpan PageAnswerLimit = TimeSpan.FromSeconds(8);

        /// <summary>How long ReelForge gets to save its changes.</summary>
        private static readonly TimeSpan SaveLimit = TimeSpan.FromSeconds(3);

        /// <summary>Giving her back the editor doesn't wait long: a busy page picks it up when it can.</summary>
        private static readonly TimeSpan RestoreLimit = TimeSpan.FromSeconds(1);

        private readonly WebView2 _view = new();
        private readonly TextBlock _status = new()
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 4, 0, 4),
            MaxWidth = 360,
            TextWrapping = TextWrapping.Wrap,
        };
        private readonly Button _open = new() { Content = "Open a recording or clip", Padding = new Thickness(12, 6, 12, 6) };
        private readonly Button _studioSounds = new()
        {
            Content = "Add Stream Studio sounds",
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(8, 0, 0, 0),
            IsEnabled = false,
            ToolTip = "Add the sounds on your Stream Studio soundboards to the current ReelForge project.",
        };
        private readonly Button _soundboardBackup = new()
        {
            Content = "Add Soundboard backup",
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(8, 0, 0, 0),
            IsEnabled = false,
            ToolTip = "Choose a Soundboard app backup from this computer or a phone.",
        };
        private readonly ILogger _logger;
        private readonly AppPaths _paths;
        private readonly IStudioStateProvider _studio;
        private readonly IToolLocator? _tools;
        private Task? _initializing;
        private bool _ready;
        private bool _importing;
        private string? _pending;
        private IReadOnlyList<Core.Recording.EditSegment>? _pendingSegments;
        private string? _pendingProjectName;
        private bool _closed;
        private bool _allowClose;
        private bool _closing;
        private TaskCompletionSource<bool>? _save;
        private string? _saveRequestId;
        private Task<bool>? _closeAttempt;
        private string? _soundImportDirectory;
        private int _soundImportSkipped;

        public EditorWindow(AppPaths paths, IStudioStateProvider studio, ILogger logger, IToolLocator? tools)
        {
            _paths = paths;
            _studio = studio;
            _logger = logger;
            _tools = tools;
            Title = "ReelForge - Stream Studio";
            Width = 1200;
            Height = 850;
            MinWidth = 720;
            MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var layout = new DockPanel();
            var bar = new WrapPanel { Margin = new Thickness(12) };
            bar.Children.Add(_open);
            bar.Children.Add(_studioSounds);
            bar.Children.Add(_soundboardBackup);
            bar.Children.Add(_status);
            DockPanel.SetDock(bar, Dock.Top);
            layout.Children.Add(bar);
            layout.Children.Add(_view);
            Content = layout;
            AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
            _open.Click += async (_, _) => await PickAsync();
            _studioSounds.Click += async (_, _) => await ImportStudioSoundsAsync();
            _soundboardBackup.Click += async (_, _) => await PickSoundboardBackupAsync();
            Closing += async (_, e) =>
            {
                if (_allowClose) return;
                e.Cancel = true;
                if (_closing) return;
                _closing = true;
                try { await SaveAndCloseAsync(force: false); }
                finally { _closing = false; }
            };
            Closed += (_, _) =>
            {
                _closed = true;
                CleanupSoundImport();
                _view.Dispose();
            };
        }

        public async Task<bool> SaveAndCloseAsync(bool force)
        {
            if (_closed) return true;
            if (force)
            {
                _save?.TrySetResult(true);
                _allowClose = true;
                await Dispatcher.InvokeAsync(() => { if (!_closed) Close(); });
                return true;
            }
            if (_closeAttempt is { } pending) return await pending;
            var attempt = SaveAndCloseCoreAsync();
            _closeAttempt = attempt;
            try { return await attempt; }
            finally { if (_closeAttempt == attempt) _closeAttempt = null; }
        }

        private async Task<bool> SaveAndCloseCoreAsync()
        {
            if (_importing)
            {
                _status.Text = "Wait for the recording or soundboard sounds to finish opening.";
                return false;
            }
            var saved = !_ready;
            var busy = false;
            if (_ready)
            {
                _open.IsEnabled = false;
                _studioSounds.IsEnabled = false;
                _soundboardBackup.IsEnabled = false;
                _view.IsEnabled = false;
                _status.Text = "Saving changes...";
                var requestId = Guid.NewGuid().ToString("N");
                try
                {
                    await _view.CoreWebView2.ExecuteScriptAsync("window.streamstudioSetInteractionEnabled(false)").WaitAsync(PageAnswerLimit);
                    var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _save = completion;
                    _saveRequestId = requestId;
                    await _view.CoreWebView2.ExecuteScriptAsync($"void window.streamstudioSave({JsonSerializer.Serialize(requestId)})").WaitAsync(PageAnswerLimit);
                    saved = await completion.Task.WaitAsync(SaveLimit);
                }
                catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or COMException)
                {
                    busy = ex is TimeoutException;
                    _logger.LogWarning(ex, "ReelForge could not finish saving before close");
                }
                finally
                {
                    if (requestId == _saveRequestId)
                    {
                        _save = null;
                        _saveRequestId = null;
                    }
                }
            }
            if (!saved)
            {
                if (!_closed)
                {
                    try { await _view.CoreWebView2.ExecuteScriptAsync("window.streamstudioSetInteractionEnabled(true)").WaitAsync(RestoreLimit); }
                    catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or COMException)
                    {
                        _logger.LogDebug(ex, "ReelForge interaction could not be restored after its save failed");
                    }
                    _view.IsEnabled = true;
                }
                _logger.LogWarning("ReelForge editing changes could not be saved before close");
                _status.Text = busy
                    ? "ReelForge is busy, so your changes aren't saved yet. Try closing again in a moment."
                    : "Changes could not be saved. Check free space and try closing again.";
                SetImportButtons();
            }
            if (saved && !_closed)
            {
                _allowClose = true;
                await Dispatcher.InvokeAsync(() => { if (!_closed) Close(); });
            }
            return saved;
        }

        public async Task OpenAsync(
            string? file,
            IReadOnlyList<Core.Recording.EditSegment>? segments = null,
            string? projectName = null)
        {
            if (_closeAttempt is not null)
                throw new InvalidOperationException("Wait for ReelForge to finish saving before opening another recording.");
            if (_importing) throw new InvalidOperationException("Wait for the current recording to open before choosing another.");
            if (file is not null)
            {
                if (!File.Exists(file) || !string.Equals(Path.GetExtension(file), ".mp4", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Choose an MP4 recording that is still on this PC.");
                _pending = Path.GetFullPath(file);
                _pendingSegments = segments;
                _pendingProjectName = projectName?.Trim();
            }
            CleanStaleSoundImports();
            _initializing ??= InitializeAsync();
            await _initializing;
            if (_ready) await ImportPendingAsync();
        }

        private async Task InitializeAsync()
        {
            var assets = Path.Combine(AppContext.BaseDirectory, "reelforge");
            if (!File.Exists(Path.Combine(assets, "index.html")))
                throw new FileNotFoundException("ReelForge is missing from this installation. Reinstall Stream Studio.");
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(_paths.RoamingRoot, "reelforge"));
            if (_closed) return;
            try { await _view.EnsureCoreWebView2Async(environment); }
            catch (COMException ex) when (_closed && ex.HResult == unchecked((int)0x80004004))
            {
                _logger.LogDebug("ReelForge was closed while its view was starting");
                return;
            }
            if (_closed) return;
            var core = _view.CoreWebView2;
            core.SetVirtualHostNameToFolderMapping(Host, assets, CoreWebView2HostResourceAccessKind.DenyCors);
            core.Settings.AreHostObjectsAllowed = false;
            core.NavigationStarting += (_, e) =>
            {
                if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != Host)
                    e.Cancel = true;
            };
            core.NewWindowRequested += (_, e) => e.Handled = true;
            core.PermissionRequested += (_, e) =>
            {
                if (e.PermissionKind != CoreWebView2PermissionKind.Microphone)
                    e.State = CoreWebView2PermissionState.Deny;
            };
            core.WebMessageReceived += OnMessage;
            core.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess) _status.Text = "ReelForge could not open. Close it and try again.";
            };
            core.Navigate($"https://{Host}/index.html");
            _status.Text = "Your editing projects stay on this PC.";
        }

        private async void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!Uri.TryCreate(e.Source, UriKind.Absolute, out var uri) || uri.Host != Host) return;
            try
            {
                using var message = JsonDocument.Parse(e.WebMessageAsJson);
                var type = message.RootElement.GetProperty("type").GetString();
                if (type is "saved" or "save-failed")
                {
                    if (_save is { } save
                        && message.RootElement.TryGetProperty("requestId", out var requestId)
                        && requestId.GetString() == _saveRequestId)
                    {
                        save.TrySetResult(type == "saved");
                    }
                }
                else if (type == "ready")
                {
                    _ready = true;
                    SetImportButtons();
                    await ImportPendingAsync();
                }
                else if (type is "imported" or "import-failed")
                {
                    _importing = false;
                    SetImportButtons();
                    _status.Text = type == "imported" ? "Recording opened. Your original video is unchanged." : "Recording could not open. Check free space and try again.";
                    if (type == "imported") _logger.LogInformation("ReelForge opened a local recording for editing");
                }
                else if (type == "sounds-imported")
                {
                    var added = SoundCount(message.RootElement, "added");
                    var skipped = _soundImportSkipped + SoundCount(message.RootElement, "skipped");
                    FinishSoundImport();
                    _status.Text = added == 0
                        ? "No soundboard sounds could be added. Check the files and try again."
                        : skipped == 0
                            ? $"Added {added} soundboard sound{(added == 1 ? "" : "s")} to the timeline."
                            : $"Added {added} soundboard sound{(added == 1 ? "" : "s")}. {skipped} couldn't be read and {(skipped == 1 ? "was" : "were")} skipped.";
                    _logger.LogInformation("ReelForge added {Added} soundboard sounds; {Skipped} were skipped", added, skipped);
                }
                else if (type == "sounds-import-failed")
                {
                    var reason = message.RootElement.TryGetProperty("reason", out var value) ? value.GetString() : null;
                    FinishSoundImport();
                    _status.Text = reason switch
                    {
                        "no-project" => "Open a ReelForge project, then add the soundboard sounds.",
                        "unreadable" => "No soundboard sounds could be read. Check the files and try again.",
                        _ => "The soundboard sounds couldn't be added. Check free space and try again.",
                    };
                }
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IOException or COMException)
            {
                _importing = false;
                CleanupSoundImport();
                SetImportButtons();
                _logger.LogWarning(ex, "ReelForge could not handle an import message");
                _status.Text = "The import could not finish. Close ReelForge and try again.";
            }
        }

        private async Task ImportPendingAsync()
        {
            if (!_ready || _pending is not { } file || _closed) return;
            var segments = _pendingSegments;
            var projectName = _pendingProjectName;
            _pending = null;
            _pendingSegments = null;
            _pendingProjectName = null;
            _importing = true;
            SetImportButtons();
            _status.Text = segments is null ? "Opening your recording..." : "Opening your recording with your pauses cut...";
            try
            {
                var core = _view.CoreWebView2;
                var plan = segments is null && projectName is null
                    ? "null"
                    : JsonSerializer.Serialize(new
                    {
                        name = projectName,
                        segments = segments?.Select(s => new { start = s.Start, end = s.End }),
                    });
                await core.ExecuteScriptAsync($"window.streamstudioSetPlan && window.streamstudioSetPlan({plan})").WaitAsync(PageAnswerLimit);
                var node = await FileInputNodeAsync("#streamstudio-recording");
                await core.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles", JsonSerializer.Serialize(new { nodeId = node, files = new[] { file } }));
            }
            catch
            {
                _importing = false;
                SetImportButtons();
                _status.Text = "The recording could not open. Close ReelForge and try again.";
                throw;
            }
        }

        private void SetImportButtons()
        {
            _open.IsEnabled = !_importing;
            _studioSounds.IsEnabled = _ready && !_importing;
            _soundboardBackup.IsEnabled = _ready && !_importing;
        }

        private async Task ImportStudioSoundsAsync()
        {
            if (!_ready || _importing) return;
            _importing = true;
            SetImportButtons();
            _status.Text = "Finding your Stream Studio soundboard sounds...";
            string? directory = null;
            try
            {
                var state = _studio.Current;
                directory = NewSoundImportDirectory();
                var batch = await Task.Run(() => ReelForgeSoundboardImport.FromStreamStudio(state, _paths.MediaDir, directory,
                    _tools?.FfmpegPath ?? SoundboardSoundFiles.FindFfmpeg(_paths.ToolsDir)));
                if (batch.Sounds.Count == 0)
                {
                    DeleteSoundImportDirectory(directory);
                    _importing = false;
                    SetImportButtons();
                    _status.Text = batch.Skipped > 0
                        ? "No Stream Studio soundboard sounds could be read."
                        : "Your Stream Studio soundboard doesn't have any sounds yet.";
                    return;
                }

                await SendSoundBatchAsync(batch);
            }
            catch (Exception ex)
            {
                if (directory is not null) DeleteSoundImportDirectory(directory);
                _importing = false;
                SetImportButtons();
                _logger.LogWarning("ReelForge could not read the Stream Studio soundboard ({ErrorType})", ex.GetType().Name);
                _status.Text = "The Stream Studio soundboard sounds couldn't be added. Try again.";
            }
        }

        private async Task PickSoundboardBackupAsync()
        {
            if (!_ready || _importing) return;
            var picker = new OpenFileDialog
            {
                Title = "Choose a Soundboard backup",
                Filter = "Soundboard backups (*.zip)|*.zip",
                CheckFileExists = true,
            };
            if (picker.ShowDialog(this) != true) return;

            _importing = true;
            SetImportButtons();
            _status.Text = "Opening the Soundboard backup...";
            string? directory = null;
            try
            {
                directory = NewSoundImportDirectory();
                var batch = await ReelForgeSoundboardImport.FromBackupAsync(picker.FileName, directory);
                if (batch.Sounds.Count == 0)
                {
                    DeleteSoundImportDirectory(directory);
                    _importing = false;
                    SetImportButtons();
                    _status.Text = batch.Skipped > 0
                        ? "No sounds in that backup could be read."
                        : "That Soundboard backup doesn't have any sounds.";
                    return;
                }

                await SendSoundBatchAsync(batch);
            }
            catch (ReelForgeSoundboardProblem ex)
            {
                if (directory is not null) DeleteSoundImportDirectory(directory);
                _importing = false;
                SetImportButtons();
                _logger.LogWarning("A Soundboard backup could not be read ({Problem})", ex.Message);
                _status.Text = ex.Message;
            }
            catch (Exception ex)
            {
                if (directory is not null) DeleteSoundImportDirectory(directory);
                _importing = false;
                SetImportButtons();
                _logger.LogWarning("A Soundboard backup could not be sent to ReelForge ({ErrorType})", ex.GetType().Name);
                _status.Text = "That Soundboard backup couldn't be opened. Try making a new backup.";
            }
        }

        private async Task SendSoundBatchAsync(ReelForgeSoundboardBatch batch)
        {
            var core = _view.CoreWebView2;
            _soundImportDirectory = batch.TemporaryDirectory;
            _soundImportSkipped = batch.Skipped;
            try
            {
                var plan = JsonSerializer.Serialize(new { names = batch.Sounds.Select(sound => sound.Name) });
                await core.ExecuteScriptAsync($"window.streamstudioSetSoundPlan && window.streamstudioSetSoundPlan({plan})").WaitAsync(PageAnswerLimit);
                var node = await FileInputNodeAsync("#streamstudio-sounds");
                await core.CallDevToolsProtocolMethodAsync(
                    "DOM.setFileInputFiles",
                    JsonSerializer.Serialize(new { nodeId = node, files = batch.Sounds.Select(sound => sound.Path) }))
                    .WaitAsync(PageAnswerLimit);
            }
            catch
            {
                CleanupSoundImport();
                _importing = false;
                SetImportButtons();
                throw;
            }
        }

        private async Task<int> FileInputNodeAsync(string selector)
        {
            using var document = JsonDocument.Parse(await _view.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.getDocument", "{}"));
            var root = document.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32();
            using var query = JsonDocument.Parse(await _view.CoreWebView2.CallDevToolsProtocolMethodAsync(
                "DOM.querySelector",
                JsonSerializer.Serialize(new { nodeId = root, selector })));
            var node = query.RootElement.GetProperty("nodeId").GetInt32();
            if (node == 0)
            {
                throw new InvalidOperationException("The ReelForge import bridge is missing.");
            }
            return node;
        }

        private static int SoundCount(JsonElement message, string property)
        {
            if (!message.TryGetProperty(property, out var count)
                || !count.TryGetInt32(out var value)
                || value < 0
                || value > 5000)
            {
                throw new InvalidOperationException("ReelForge returned an invalid sound import result.");
            }
            return value;
        }

        private void FinishSoundImport()
        {
            CleanupSoundImport();
            _importing = false;
            SetImportButtons();
        }

        private void CleanupSoundImport()
        {
            var directory = _soundImportDirectory;
            _soundImportDirectory = null;
            _soundImportSkipped = 0;
            if (directory is not null) DeleteSoundImportDirectory(directory);
        }

        private string NewSoundImportDirectory()
        {
            var root = SoundImportRoot;
            Directory.CreateDirectory(root);
            var directory = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        private string SoundImportRoot => Path.Combine(_paths.RuntimeDir, "reelforge-sound-imports");

        private void CleanStaleSoundImports()
        {
            try
            {
                if (!Directory.Exists(SoundImportRoot)) return;
                foreach (var directory in Directory.EnumerateDirectories(SoundImportRoot))
                {
                    var name = Path.GetFileName(directory);
                    if (Guid.TryParseExact(name, "N", out _)
                        && new DirectoryInfo(directory).LinkTarget is null)
                    {
                        DeleteSoundImportDirectory(directory);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogDebug("Old ReelForge sound imports could not be cleaned up ({ErrorType})", ex.GetType().Name);
            }
        }

        private void DeleteSoundImportDirectory(string directory)
        {
            try
            {
                if (!PathGuard.IsUnder(directory, SoundImportRoot)
                    || !Guid.TryParseExact(Path.GetFileName(directory), "N", out _)
                    || !Directory.Exists(directory)
                    || new DirectoryInfo(directory).LinkTarget is not null)
                {
                    return;
                }

                Directory.Delete(directory, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                _logger.LogDebug("A temporary ReelForge sound import could not be removed ({ErrorType})", ex.GetType().Name);
            }
        }

        private async Task PickAsync()
        {
            var picker = new OpenFileDialog
            {
                Title = "Open a recording or clip in ReelForge",
                Filter = "MP4 recordings (*.mp4)|*.mp4",
                InitialDirectory = Directory.Exists(_paths.StreamRecordingsDir) ? _paths.StreamRecordingsDir : null,
            };
            if (picker.ShowDialog(this) != true) return;
            try { await OpenAsync(picker.FileName); }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or COMException
                or TimeoutException or JsonException or KeyNotFoundException)
            {
                _logger.LogWarning(ex, "ReelForge could not open a recording");
                _status.Text = "The recording could not open. Check that it is still on this PC and try again.";
            }
        }
    }
}
