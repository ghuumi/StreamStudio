using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using StreamStudio.App.Shell;
using StreamStudio.Core.Engine;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using Forms = System.Windows.Forms;

namespace StreamStudio.App;

public sealed partial class MainWindow : Window, IMainWindowController
{
    public const string DevToolsPortVariable = "STREAMSTUDIO_DEVTOOLS_PORT";
    private static readonly TimeSpan PageCleanupWait = TimeSpan.FromMilliseconds(250);


    private readonly AppPaths _paths;
    private readonly IStudioService _studio;
    private readonly ISettingsService _settings;
    private readonly IRelayEngine _relay;
    private readonly IStudioActivityGate _activity;
    private readonly IObsController? _obs;
    private readonly IOfflineRecording? _recording;
    private readonly IEnginePreview? _enginePreview;
    private readonly TrayIconService? _tray;
    private readonly FileDropService _dropService;
    private readonly WpfAppVisibility? _visibility;
    private readonly CloseQuestions _closeQuestions;
    private readonly ILogger<MainWindow> _logger;
    private WebViewPreviewBridge? _previewBridge;
    private BlazorPageGuard? _guard;
    private bool _quitting;
    private readonly NewsCaptureProtection _newsCaptureProtection;
    private ThemePreference _currentTheme;
    private string _brandKey = "";

    public bool IsForeground => IsActive;

    internal IDisposable? ProtectNewsFromCapture()
    {
        return _newsCaptureProtection.Acquire();
    }

    private bool KeepNewsOutOfCaptures()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == 0) return false;
        var exclusion = User32.KeepOutOfCaptures(handle);
        if (!exclusion.Asked || !exclusion.KeptOut)
        {
            _logger.LogWarning("Windows could not protect News from capture (error {Error}, affinity {Affinity}).", exclusion.Error, exclusion.ReadBack);
            return false;
        }
        return true;
    }

    private void RestoreNewsCaptureVisibility()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle != 0 && !User32.AllowCaptures(handle))
            _logger.LogWarning("Windows could not restore capture of the Stream Studio window.");
    }

    /// <param name="services">The window's page (BlazorWebView) resolves its own components from these.</param>
    internal MainWindow(
        IServiceProvider services,
        AppPaths paths,
        IStudioService studio,
        ISettingsService settings,
        IRelayEngine relay,
        IStudioActivityGate activity,
        IFileDropService dropService,
        CloseQuestions closeQuestions,
        ILogger<MainWindow> logger,
        IObsController? obs = null,
        WpfAppVisibility? visibility = null,
        IOfflineRecording? recording = null,
        IEnginePreview? enginePreview = null,
        TrayIconService? tray = null)
    {
        _paths = paths;
        _studio = studio;
        _settings = settings;
        _relay = relay;
        _activity = activity;
        _obs = obs;
        _recording = recording;
        _enginePreview = enginePreview;
        _tray = tray;
        _dropService = (FileDropService)dropService;
        _visibility = visibility;
        _closeQuestions = closeQuestions;
        _logger = logger;
        _newsCaptureProtection = new NewsCaptureProtection(
            KeepNewsOutOfCaptures,
            RestoreNewsCaptureVisibility,
            RunNewsCaptureOperationOnDispatcher);
        _currentTheme = _settings.Current.Theme;
        Components.Studio.StudioUi.BuiltInEngine = () => settings.Current.UsesBuiltInEngine();
        InitializeComponent();
        RestorePlacement();
        BlazorView.Services = services;
        BlazorView.BlazorWebViewInitializing += OnWebViewInitializing;
        BlazorView.BlazorWebViewInitialized += OnWebViewInitialized;
        _guard = new BlazorPageGuard(BlazorView, services, Dispatcher, _logger);
        SourceInitialized += OnSourceInitialized;
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            _previewBridge?.Dispose();
            _studio.Changed -= OnStudioChanged;
        };
        StateChanged += (_, _) => UpdateVisibility();
        IsVisibleChanged += (_, _) => UpdateVisibility();
        _settings.Changed += OnSettingsChanged;
        _studio.Changed += OnStudioChanged;
        UpdateVisibility();
    }

    private void UpdateVisibility() => _visibility?.Update(IsVisible && WindowState != WindowState.Minimized);

    public static bool IsWebView2RuntimeAvailable()
    {
        return WebViewRuntimeAvailability.IsAvailable(() => CoreWebView2Environment.GetAvailableBrowserVersionString());
    }

    public void ShowAndActivate()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    public void RequestQuit() => BeginQuit();

    public void ApplyTheme(ThemePreference theme)
    {
        _currentTheme = theme;
        var dark = ResolveDark(theme);
        var brand = _studio.Current.Brand;
        _brandKey = BrandKey(brand);
        var background = dark ? brand?.Dark.Surface ?? "#111018" : brand?.Light.Surface ?? "#F7F4FF";
        Background = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(background));
        if (PresentationSource.FromVisual(this) is HwndSource source) SetDarkTitleBar(source.Handle, dark);
        if (BlazorView.WebView?.CoreWebView2 is { } core)
            core.Profile.PreferredColorScheme = dark ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        ApplyTheme(_settings.Current.Theme);
        if (PresentationSource.FromVisual(this) is HwndSource hwnd)
        {
            hwnd.AddHook((nint _, int msg, nint wParam, nint _, ref bool _) =>
            {
                const int wmClose = 0x0010, wmSysCommand = 0x0112, scClose = 0xF060;
                if (msg == wmClose || (msg == wmSysCommand && (wParam.ToInt64() & 0xFFF0) == scClose))
                    _logger.LogDebug("The window was asked to close ({Message}); visible: {Visible}, enabled: {Enabled}.", msg == wmClose ? "close" : "system menu", IsVisible, IsEnabled);
                return 0;
            });
        }
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        var nextTheme = _settings.Current.Theme;
        if (nextTheme == _currentTheme || Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.BeginInvoke(() => ApplyTheme(nextTheme));
    }

    private void OnStudioChanged(object? sender, StudioChangedEventArgs e)
    {
        if (string.Equals(BrandKey(_studio.Current.Brand), _brandKey, StringComparison.Ordinal) || Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.BeginInvoke(() => ApplyTheme(_currentTheme));
    }

    private static string BrandKey(StreamStudio.Core.Branding.BrandForgeKit? brand) =>
        brand is null ? "" : brand.SourceId + "\n" + brand.Light.Surface + "\n" + brand.Dark.Surface;

    private void RestorePlacement()
    {
        var screens = Forms.Screen.AllScreens.Select(s => new ScreenBounds(s.WorkingArea.Left, s.WorkingArea.Top, s.WorkingArea.Width, s.WorkingArea.Height)).ToList();
        var placement = WindowPlacementMath.Clamp(_settings.Current.Window, screens);
        Left = placement.Left;
        Top = placement.Top;
        Width = placement.Width;
        Height = placement.Height;
        if (placement.Maximized) WindowState = WindowState.Maximized;
    }

    private void PersistPlacement()
    {
        // A window that was never shown (Stream Studio started in the tray) has no position to keep.
        if (RestoreBounds.IsEmpty) return;
        if (_settings.Current.Window is { } old && Math.Abs(old.Left - RestoreBounds.Left) < .5 && Math.Abs(old.Top - RestoreBounds.Top) < .5 && Math.Abs(old.Width - RestoreBounds.Width) < .5 && Math.Abs(old.Height - RestoreBounds.Height) < .5 && old.Maximized == (WindowState == WindowState.Maximized)) return;
        _settings.Update(s => s.Window = new WindowPlacement { Left = RestoreBounds.Left, Top = RestoreBounds.Top, Width = RestoreBounds.Width, Height = RestoreBounds.Height, Maximized = WindowState == WindowState.Maximized });
    }

    /// <summary>The X, Alt+F4 and the taskbar's "Close window": quit, keep running in the tray, or ask.</summary>
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        try
        {
            PersistPlacement();
            if (_quitting) return;
            e.Cancel = true;
            var live = _relay.Status.Phase == RelayPhase.Live;
            StreamStudio.Core.Logging.AppEvents.CloseButtonPressed(_logger, live, _closeQuestions.IsAsking);
            if (_closeQuestions.IsAsking)
            {
                // A question that is already open (or never reached the screen) is brought back, so the X is never dead.
                await Task.Yield();
                if (!_quitting) ShowAndActivate();
                _closeQuestions.AskAgain();
                return;
            }

            var step = CloseButtonPolicy.Decide(_settings.Current.CloseWindow, live);
            StreamStudio.Core.Logging.AppEvents.CloseButtonChose(_logger, step.ToString(), step is CloseButtonStep.AskQuitOrTray or CloseButtonStep.AskLive ? (_closeQuestions.HasHost ? "question in the window" : "Windows message box") : "no question");
            switch (step)
            {
                case CloseButtonStep.HideToTray:
                    HideToTray();
                    return;
                case CloseButtonStep.Quit:
                    await QuitAsync(endStream: false);
                    return;
            }

            // Asked straight away, so a second click on the X can't ask twice. The window can only be brought forward once
            // this Closing event is over: WPF refuses to show a window while it's closing.
            var question = _closeQuestions.AskAsync(step, step == CloseButtonStep.AskLive ? TrayIconService.LivePlatformTextForQuit(_relay.Status) : null);
            await Task.Yield();
            if (!_quitting && !question.IsCompleted) ShowAndActivate();
            var (answer, remember) = await question;
            StreamStudio.Core.Logging.AppEvents.CloseQuestionAnswered(_logger, answer.ToString());
            if (_quitting) return;
            if (CloseButtonPolicy.ToRemember(step, answer, remember) is { } choice)
            {
                _settings.Update(s => s.CloseWindow = choice);
                _logger.LogInformation("The window's X now {Choice}.", choice == CloseWindowAction.Quit ? "quits Stream Studio" : "keeps Stream Studio running in the tray");
            }

            switch (answer)
            {
                case CloseButtonAnswer.Quit:
                    await QuitAsync(endStream: step == CloseButtonStep.AskLive);
                    break;
                case CloseButtonAnswer.KeepInTray:
                    HideToTray();
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The window's X couldn't be handled");
        }
    }

    private void HideToTray()
    {
        Hide();
        if (!_settings.Current.CloseToTrayHintShown)
        {
            _settings.Update(s => s.CloseToTrayHintShown = true);
            _tray?.ShowBalloon("Stream Studio is still running", "Right-click the tray icon to quit.");
        }
    }

    private void BeginQuit() => _ = QuitWithGuardAsync();

    /// <summary>The tray's Quit: while live it asks first, like it always has.</summary>
    private async Task<bool> QuitWithGuardAsync(QuitReason reason = QuitReason.User, Action? scheduleUpdate = null)
    {
        if (_quitting) return false;
        UpdateRestartApproval? updateApproval = scheduleUpdate is null ? null : new(_activity.StartVersion);
        if (UpdateRequiresObsStop(reason, _obs?.Status.Streaming == true,
                _settings.Current.UsesBuiltInEngine(), _settings.Current.Obs.ControlStreaming))
        {
            TellToStopStreamingInObs();
            return false;
        }

        var live = _relay.Status.Phase == RelayPhase.Live
            || (reason == QuitReason.Update && _obs?.Status.Streaming == true);
        if (live)
        {
            var result = MessageBox.Show(TrayIconService.LivePlatformTextForQuit(_relay.Status), "End stream and quit?", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
            if (result != MessageBoxResult.OK) return false;
            updateApproval = updateApproval?.Approve(StudioBusy.Streaming);
        }

        return await QuitAsync(endStream: live, reason, scheduleUpdate, updateApproval);
    }

    public Task<bool> RequestUpdateRestartAsync(Action scheduleUpdate) =>
        QuitWithGuardAsync(QuitReason.Update, scheduleUpdate);

    internal static bool UpdateRequiresObsStop(QuitReason reason, bool streaming, bool builtIn, bool controlStreaming) =>
        reason == QuitReason.Update && streaming && !builtIn && !controlStreaming;

    internal static bool StopsStreamBeforeQuit(QuitReason reason, bool endStream, bool commitsUpdate) =>
        endStream || (reason == QuitReason.Update && commitsUpdate);

    private async Task<bool> QuitAsync(
        bool endStream,
        QuitReason reason = QuitReason.User,
        Action? scheduleUpdate = null,
        UpdateRestartApproval? updateApproval = null)
    {
        var recording = _recording?.Status.Phase;
        if (recording is StreamRecordingPhase.Starting or StreamRecordingPhase.Recording or StreamRecordingPhase.Finishing)
        {
            var answer = MessageBox.Show("Your recording will stop and be saved when Stream Studio closes.", "Stop recording and quit?", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
            if (answer != MessageBoxResult.OK) return false;
            updateApproval = updateApproval?.Approve(StudioBusy.Recording);
        }

        UpdateObsStreamGuard? obsStream = null;
        Func<Task<bool>>? commitUpdate = null;
        if (scheduleUpdate is { } schedule && updateApproval is { } approval)
        {
            // The quit's time limit counts from the request, which is now, so ending the stream only gets what's left of it.
            var plan = QuitPlan.For(reason);
            var asked = System.Diagnostics.Stopwatch.GetTimestamp();
            var guard = new UpdateObsStreamGuard(_obs, () => _settings.Current, _logger,
                timeAvailable: () => plan.CleanUpWait(plan.EndBy - System.Diagnostics.Stopwatch.GetElapsedTime(asked)));
            obsStream = guard;
            commitUpdate = () => CommitUpdateAsync(approval, schedule, guard);
        }

        Func<Task>? beforeCleanup = StopsStreamBeforeQuit(reason, endStream, commitUpdate is not null) ? StopStreamBeforeQuitAsync : null;
        var quit = await ((App)Application.Current).ShutdownGracefullyAsync(reason, beforeCleanup, commitUpdate);

        // Only now, with the quit's time limit and the block on new starts gone.
        if (!quit && obsStream is not null) ExplainWhyUpdateWaited(obsStream.Result);
        return quit;
    }

    private async Task<bool> CommitUpdateAsync(UpdateRestartApproval approval, Action schedule, UpdateObsStreamGuard obsStream)
    {
        try
        {
            return await UpdateRestartCommit.TryScheduleAsync(_activity, approval, schedule, obsStream.AllowsScheduleAsync);
        }
        catch (Exception) when (obsStream.EndedStream)
        {
            _logger.LogWarning("The stream in OBS had already ended when the updater couldn't be started.");
            throw;
        }
    }

    private static void ExplainWhyUpdateWaited(UpdateObsStreamCheck check)
    {
        switch (check)
        {
            case UpdateObsStreamCheck.NeedsStopInObs:
                TellToStopStreamingInObs();
                break;
            case UpdateObsStreamCheck.CouldNotEndStream:
                MessageBox.Show("Stream Studio couldn't end your stream in OBS, so it didn't restart to update. Stop streaming in OBS, then try again.", "Couldn't end your stream", MessageBoxButton.OK, MessageBoxImage.Information);
                break;
        }
    }

    private static void TellToStopStreamingInObs() =>
        MessageBox.Show("Stop streaming in OBS before restarting Stream Studio to update.", "Stop streaming in OBS", MessageBoxButton.OK, MessageBoxImage.Information);

    private async Task StopStreamBeforeQuitAsync()
    {
        if ((_settings.Current.UsesBuiltInEngine() || _settings.Current.Obs.ControlStreaming) && _obs?.Status.State == StreamStudio.Core.Obs.ObsConnectionState.Connected && _obs.Status.Streaming)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                await _obs.StopStreamingAsync(cts.Token);
            }
            catch (Exception ex) { _logger.LogWarning(ex, "Could not stop the stream before quit"); }
        }
    }

    /// <summary>Quitting: the window goes straight away, while Stream Studio closes everything it started.</summary>
    internal void PrepareForQuit()
    {
        _quitting = true;
        try { PersistPlacement(); }
        catch (Exception ex) { _logger.LogWarning(ex, "Couldn't save the window's position"); }
        Hide();
    }

    /// <summary>Closes the window's browser (WebView2), so its helper programs end now rather than after Stream Studio.</summary>
    internal async Task ReleaseWebViewAsync()
    {
        _previewBridge?.Dispose();
        _previewBridge = null;
        var webView = BlazorView.WebView;

        // BlazorWebView stops sending messages to the page as soon as its disposal starts, so page parts that tidy up
        // through JavaScript never finish (and neither does DisposeAsync, which would close the browser last). Their
        // other clean-up has already run by the time DisposeAsync returns, so after a short wait the browser is closed here.
        Task pageCleanup;
        try
        {
            pageCleanup = BlazorView.DisposeAsync().AsTask();
        }
        catch (Exception ex)
        {
            pageCleanup = Task.FromException(ex);
        }

        if (await Task.WhenAny(pageCleanup, Task.Delay(PageCleanupWait)) == pageCleanup)
        {
            if (pageCleanup.IsFaulted)
                _logger.LogDebug(pageCleanup.Exception, "The page didn't close cleanly while quitting");
        }
        else
        {
            _ = pageCleanup.ContinueWith(static t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        try { webView?.Dispose(); }
        catch (Exception ex) { _logger.LogDebug(ex, "The window's browser didn't close cleanly while quitting"); }
    }

    private void OnWebViewInitializing(object? sender, BlazorWebViewInitializingEventArgs e)
    {
        var args = WebViewBrowserArguments.Build(
            SingleInstanceSignals.IsTestCopy,
            Environment.GetEnvironmentVariable(DevToolsPortVariable));
        e.UserDataFolder = _paths.WebViewDataDir;
        e.EnvironmentOptions = new CoreWebView2EnvironmentOptions { AdditionalBrowserArguments = args };
    }

    private void OnWebViewInitialized(object? sender, BlazorWebViewInitializedEventArgs e)
    {
        var core = e.WebView.CoreWebView2;
        core.Settings.IsWebMessageEnabled = true;
        core.SetVirtualHostNameToFolderMapping(MediaUrls.PreviewHost, _paths.MediaDir, CoreWebView2HostResourceAccessKind.Allow);
#if !DEBUG
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
#endif
        _guard?.Attach(core);
        core.NavigationStarting += OnNewsProtectionNavigationStarting;
        core.NavigationCompleted += OnNewsProtectionNavigationCompleted;
        core.SourceChanged += OnNewsProtectionSourceChanged;
        e.WebView.WebMessageReceived += OnWebMessageReceived;
        if (_enginePreview is { } preview)
        {
            _previewBridge = new WebViewPreviewBridge(preview, _logger);
            _previewBridge.Attach(core);
        }

        ApplyTheme(_currentTheme);
    }

    private void OnNewsProtectionNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
        => _newsCaptureProtection.NavigationStarting(e.NavigationId);

    private void OnNewsProtectionNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        => _newsCaptureProtection.NavigationCompleted(e.NavigationId, e.IsSuccess);

    private void OnNewsProtectionSourceChanged(object? sender, CoreWebView2SourceChangedEventArgs e)
        => _newsCaptureProtection.SourceChanged(e.IsNewDocument);

    private void RunNewsCaptureOperationOnDispatcher(Action operation)
    {
        if (Dispatcher.CheckAccess()) operation();
        else Dispatcher.Invoke(operation);
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        string? message;
        try { message = e.TryGetWebMessageAsString(); }
        catch
        {
            try { message = JsonSerializer.Deserialize<string>(e.WebMessageAsJson); }
            catch { return; }
        }
        if (message is not null && _previewBridge?.TryHandle(message) == true) return;
        if (message is null || !message.StartsWith("ss-drop:", StringComparison.Ordinal)) return;
        var zone = message[8..];
        var paths = new List<string>();
        foreach (var obj in e.AdditionalObjects)
        {
            if (obj is CoreWebView2File file && !string.IsNullOrWhiteSpace(file.Path)) paths.Add(file.Path);
        }
        _logger.LogInformation("Files dropped into {Zone}: {Count}", zone, paths.Count);
        _dropService.Raise(zone, paths);
    }

    internal static bool ResolveDark(ThemePreference preference)
    {
        if (preference == ThemePreference.Dark) return true;
        if (preference == ThemePreference.Light) return false;
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
            return (key?.GetValue("AppsUseLightTheme") as int? ?? 1) == 0;
        }
        catch { return true; }
    }

    internal static void SetDarkTitleBar(IntPtr hwnd, bool dark)
    {
        var value = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, 20, ref value, sizeof(int));
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);
}
