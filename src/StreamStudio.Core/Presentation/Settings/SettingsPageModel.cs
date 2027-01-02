using System.Reflection;
using System.Globalization;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Branding;
using StreamStudio.Core.Engine;
using StreamStudio.Core.Engine.Import;
using StreamStudio.Core.Engine.Import.Reimport;
using StreamStudio.Core.History;
using StreamStudio.Core.Logging;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Presentation.Engine;
using StreamStudio.Core.Presentation.Logging;
using StreamStudio.Core.Presentation.Studio;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Security;
using StreamStudio.Core.Shallot;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tools;

namespace StreamStudio.Core.Presentation.Settings;

/// <summary>What the Settings page remembers between renders (the rest it reads live from the services).</summary>
public sealed record SettingsPageState(
    ToolInstallProgress? Progress,
    string? Message,
    string EncoderAuto,
    string? LanNameProblem,
    bool Switching,
    bool ObsOpen,
    string ClipSecondsBeforeDraft,
    string ClipSecondsAfterDraft,
    ProblemsNote? Problems = null,
    bool SavingReport = false,
    string? ClipWindowProblem = null,
    string? ClipPhraseProblem = null);

/// <summary>What happened after she pressed a button in the Problems and logs card, and whether it went wrong.</summary>
public sealed record ProblemsNote(string Text, bool IsProblem);

/// <summary>What the page does after she picks a video engine.</summary>
public enum EngineChoiceOutcome
{
    Nothing,
    SwitchedToOwnObs,
    SwitchedToBuiltIn,
    OpenEngineSetup,
}

/// <summary>
/// The Settings page's logic: the video engine card, streaming tools, streaming and app options, and the problem
/// reports. The page only draws it and handles files, confirmations and navigation. Once the page has gone, changes
/// to its own state are dropped.
/// </summary>
public sealed class SettingsPageModel : PageModel<SettingsPageState>, IDisposable
{
    private readonly ISettingsService _settings;
    private readonly IStudioActivity _activity;
    private readonly ISecretStore _secrets;
    private readonly IStudioService _studio;
    private readonly IToolsManager _tools;
    private readonly IRelayEngine _relay;
    private readonly IObsController _obs;
    private readonly IEngineSupervisor _engine;
    private readonly IObsImport _import;
    private readonly ISceneImportBringOver _bringOver;
    private readonly IObsProcess _obsProcess;
    private readonly AppPaths _paths;
    private readonly IOverlayInfo _overlay;
    private readonly ILogHistory _logs;
    private readonly ICrashReportWriter _crashes;
    private readonly ISecretMasker _masker;
    private readonly IShallotService? _shallot;
    private readonly IUndoHistory? _history;
    private readonly ILogger<SettingsPageModel> _logger;
    private readonly TimeProvider _time;
    private readonly IDisposable _obsWatch;
    private int _savedClipSecondsBefore;
    private int _savedClipSecondsAfter;
    private string _brandKey;

    public SettingsPageModel(
        ISettingsService settings,
        IStudioActivity activity,
        ISecretStore secrets,
        IStudioService studio,
        IToolsManager tools,
        IRelayEngine relay,
        IObsController obs,
        IEngineSupervisor engine,
        IObsImport import,
        ISceneImportBringOver bringOver,
        IObsProcess obsProcess,
        AppPaths paths,
        IOverlayInfo overlay,
        ILogHistory logs,
        ICrashReportWriter crashes,
        ISecretMasker masker,
        ILogger<SettingsPageModel> logger,
        TimeProvider? time = null,
        IShallotService? shallot = null,
        IUndoHistory? history = null)
        : base(new SettingsPageState(
            null,
            null,
            SettingsPageWords.EncoderChecking,
            null,
            false,
            obsProcess.Status.IsRunning,
            settings.Current.StreamRecording.ClipSecondsBefore.ToString(CultureInfo.InvariantCulture),
            settings.Current.StreamRecording.ClipSecondsAfter.ToString(CultureInfo.InvariantCulture)))
    {
        _time = time ?? TimeProvider.System;
        _settings = settings;
        _activity = activity;
        _secrets = secrets;
        _studio = studio;
        _tools = tools;
        _relay = relay;
        _obs = obs;
        _engine = engine;
        _import = import;
        _bringOver = bringOver;
        _obsProcess = obsProcess;
        _paths = paths;
        _overlay = overlay;
        _logs = logs;
        _crashes = crashes;
        _masker = masker;
        _shallot = shallot;
        _history = history;
        _logger = logger;
        _savedClipSecondsBefore = settings.Current.StreamRecording.ClipSecondsBefore;
        _savedClipSecondsAfter = settings.Current.StreamRecording.ClipSecondsAfter;
        _brandKey = BrandKey(studio.Current.Brand);

        settings.Changed += OnSettingsChanged;
        studio.Changed += OnStudioChanged;
        tools.Changed += OnAnyChanged;
        relay.StatusChanged += OnAnyChanged;
        activity.Changed += OnAnyChanged;
        obs.StatusChanged += OnAnyChanged;
        engine.StatusChanged += OnAnyChanged;
        obsProcess.StatusChanged += OnObsProcessChanged;
        _obsWatch = obsProcess.Watch();
    }

    public AppSettings Current => _settings.Current;
    public BrandForgeKit? Brand => _studio.Current.Brand;
    public string? LoadWarning => _settings.LoadWarning ?? _secrets.LoadWarning ?? _studio.LoadWarning;
    public bool BuiltIn => _settings.Current.UsesBuiltInEngine();
    public bool Live => _activity.Busy != StudioBusy.Nothing;
    public bool Recording => _activity.Busy == StudioBusy.Recording;
    public BuiltInEngineStatus EngineStatus => _engine.Status;
    public LanIngestStatus LanStatus => _relay.LanStatus;
    public bool HasStreamlabsCollections => _bringOver.ListStreamlabsCollections().Count > 0;
    public int? ProgressPercent => State.Progress?.Fraction is double fraction ? (int)Math.Round(fraction * 100) : null;
    public VideoEngineCardView Card => VideoEnginePresenter.Card(_settings.Current, _engine.Status, _obs.Status, _tools.Status, _import.LastReport is not null, Live, recording: Recording);
    public string ToolsSummary => VideoEnginePresenter.ToolsSummary(_tools.Status, BuiltIn);
    public int ReportCount => _crashes.List().Count;
    public string ReportsDirectory => _crashes.Directory;
    public string LogDirectory => _logs.LogDirectory;
    public string ClipLength => SettingsPageWords.ClipLength(_settings.Current.StreamRecording.ClipSecondsBefore, _settings.Current.StreamRecording.ClipSecondsAfter);
    public string ClipWindowHint => SettingsPageWords.ClipWindowHint(_settings.Current.StreamRecording.ClipSecondsBefore, _settings.Current.StreamRecording.ClipSecondsAfter);

    public string CloseWindowHint => _settings.Current.CloseWindow switch
    {
        CloseWindowAction.Quit => SettingsPageWords.CloseQuitHint,
        CloseWindowAction.Tray => SettingsPageWords.CloseTrayHint,
        _ => SettingsPageWords.CloseAskHint,
    };

    public string LanNameHint => !LanIngest.ObsIsOnAnotherPc(_settings.Current)
        ? SettingsPageWords.LanNameHintOtherPc
        : SettingsPageWords.LanNameHintSamePc;

    public void RetryEngine() => _engine.Retry();

    public Task StartAsync() => DetectAutoEncoderAsync();

    public async Task<EngineChoiceOutcome> ChooseEngineAsync(VideoEngineKind kind, Func<ConfirmView, Task<bool>> confirm)
    {
        if (State.Switching || Live || kind == (_settings.Current.VideoEngine ?? VideoEngineKind.OwnObs)) return EngineChoiceOutcome.Nothing;
        UpdateWhileOpen(s => s with { Switching = true });
        try
        {
            if (kind == VideoEngineKind.OwnObs)
            {
                if (!await confirm(VideoEnginePresenter.SwitchToOwnObs(Live, Recording)) || Live) return EngineChoiceOutcome.Nothing;
                _settings.Update(s => s.VideoEngine = VideoEngineKind.OwnObs, HistoryWords.SwitchedVideoEngine);
                return EngineChoiceOutcome.SwitchedToOwnObs;
            }

            // The first time, the setup page offers to copy her OBS scenes and downloads the engine.
            var hasScenes = System.IO.File.Exists(_paths.EngineScenesFile);
            if (!hasScenes || _tools.EngineRuntimeDirectory is null) return EngineChoiceOutcome.OpenEngineSetup;

            _settings.Update(s =>
            {
                s.VideoEngine = VideoEngineKind.BuiltIn;
                s.BuiltInEngine.SetupOfferDismissed = true;
            }, HistoryWords.SwitchedVideoEngine);
            return EngineChoiceOutcome.SwitchedToBuiltIn;
        }
        finally
        {
            UpdateWhileOpen(s => s with { Switching = false });
        }
    }

    public async Task RepairToolsAsync()
    {
        try
        {
            await _tools.InstallAsync(new InOrderProgress<ToolInstallProgress>(p => UpdateWhileOpen(s => s with { Progress = p })));
            UpdateWhileOpen(s => s with { Message = SettingsPageWords.ToolsReady });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Checking and repairing the streaming tools failed");
            UpdateWhileOpen(s => s with { Message = _masker.Mask(ex.Message) });
        }
        finally
        {
            UpdateWhileOpen(s => s with { Progress = null });
        }
    }

    public async Task ImportZipsAsync(IReadOnlyList<string> paths)
    {
        foreach (var path in paths) await _tools.ImportZipAsync(path, new InOrderProgress<ToolInstallProgress>(p => UpdateWhileOpen(s => s with { Progress = p })));
        UpdateWhileOpen(s => s with { Progress = null, Message = paths.Count == 0 ? null : SettingsPageWords.ToolsImported });
    }

    public async Task UseFfmpegAsync(string? path)
    {
        var result = await _tools.SetCustomFfmpegAsync(path);
        var ok = path is null ? SettingsPageWords.UsingDownloadedFfmpeg : SettingsPageWords.UsingFfmpeg(result.Version);
        UpdateWhileOpen(s => s with { Message = result.Ok ? ok : string.Join(" ", result.Problems) });
    }

    public void SetBitrate(string? value) { if (int.TryParse(value, out var kbps)) _settings.Update(s => s.Relay.ObsVideoBitrateKbps = Math.Clamp(kbps, 500, 20000), HistoryWords.ChangedVideoQuality, "relay.bitrate"); }

    public void SetVerticalPreset(string? value) { if (Enum.TryParse<VerticalPreset>(value, out var preset)) _settings.Update(s => s.Relay.VerticalPreset = preset, HistoryWords.ChangedVerticalLook); }

    public void SetEncoder(string? value)
    {
        if (Enum.TryParse<EncoderPreference>(value, out var encoder)) _settings.Update(s => s.Relay.Encoder = encoder, HistoryWords.ChangedEncoder);
        _ = DetectAutoEncoderAsync();
    }

    public void SetTheme(string? value) { if (Enum.TryParse<ThemePreference>(value, out var theme)) _settings.Update(s => s.Theme = theme, HistoryWords.ChangedTheme); }

    public async Task ImportBrandForgeKitAsync(string path)
    {
        try
        {
            if (new FileInfo(path).Length > BrandForgeKit.MaxJsonBytes)
            {
                UpdateWhileOpen(s => s with { Message = SettingsPageWords.BrandForgeKitTooLarge });
                return;
            }

            var json = await File.ReadAllBytesAsync(path);
            if (!BrandForgeKit.TryRead(json, out var kit, out var problem) || kit is null)
            {
                UpdateWhileOpen(s => s with { Message = problem?.Message ?? SettingsPageWords.BrandForgeKitInvalid });
                return;
            }

            using (var group = _history?.BeginGroup(HistoryAreas.Branding, HistoryWords.AppliedBrandForgeKit))
            {
                _studio.Update(StudioAreas.All, state => kit.ApplyTo(state), HistoryWords.AppliedBrandForgeKit);
                _shallot?.Edit(state => state.Graphics.Theme = ShallotThemes.BrandForgeId);
            }
            UpdateWhileOpen(s => s with { Message = SettingsPageWords.AppliedBrandForgeKit(kit.Name) });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "The BrandForge kit could not be read");
            UpdateWhileOpen(s => s with { Message = SettingsPageWords.BrandForgeKitReadFailed });
        }
    }

    public void ApplyBrandForgeKit()
    {
        var brand = _studio.Current.Brand;
        if (brand is null) return;
        _studio.Update(StudioAreas.All, brand.ApplyTo, HistoryWords.ReappliedBrandForgeKit);
        UpdateWhileOpen(s => s with { Message = SettingsPageWords.AppliedBrandForgeKit(brand.Name) });
    }

    public void RemoveBrandForgeKit()
    {
        if (_studio.Current.Brand is null) return;
        using (var group = _history?.BeginGroup(HistoryAreas.Branding, HistoryWords.RemovedBrandForgeKit))
        {
            _studio.Update(StudioAreas.All, state => state.Brand = null, HistoryWords.RemovedBrandForgeKit);
            _shallot?.Edit(state =>
            {
                if (state.Graphics.Theme == ShallotThemes.BrandForgeId)
                    state.Graphics.Theme = ShallotThemes.Default.Id;
            });
        }
        UpdateWhileOpen(s => s with { Message = SettingsPageWords.BrandForgeKitRemoved });
    }

    public void SetCloseWindow(string? value) { if (Enum.TryParse<CloseWindowAction>(value, out var action)) _settings.Update(s => s.CloseWindow = action, HistoryWords.ChangedCloseBehaviour); }

    public void SetBool(Action<AppSettings> mutate) => _settings.Update(mutate, HistoryWords.ChangedSetting);

    public static bool ToBool(object? value) => value as bool? ?? string.Equals(value?.ToString(), "true", StringComparison.OrdinalIgnoreCase);

    public void SetVoiceClips(object? value) =>
        _settings.Update(s => s.StreamRecording.VoiceClips = ToBool(value), HistoryWords.ChangedRecordingVoiceClips);

    public void SetClipSecondsBefore(string? value) => SetClipSeconds(value, before: true);

    public void SetClipSecondsAfter(string? value) => SetClipSeconds(value, before: false);

    private void SetClipSeconds(string? value, bool before)
    {
        var state = State;
        var beforeDraft = before ? value ?? string.Empty : state.ClipSecondsBeforeDraft;
        var afterDraft = before ? state.ClipSecondsAfterDraft : value ?? string.Empty;
        if (!int.TryParse(beforeDraft, NumberStyles.Integer, CultureInfo.InvariantCulture, out var clipBefore)
            || !int.TryParse(afterDraft, NumberStyles.Integer, CultureInfo.InvariantCulture, out var clipAfter)
            || clipBefore < 0 || clipAfter < 0
            || clipBefore > StreamRecordingSettings.MaxClipLengthSeconds
            || clipAfter > StreamRecordingSettings.MaxClipLengthSeconds)
        {
            UpdateWhileOpen(s => s with
            {
                ClipSecondsBeforeDraft = beforeDraft,
                ClipSecondsAfterDraft = afterDraft,
                ClipWindowProblem = SettingsPageWords.ClipSecondsProblem,
            });
            return;
        }

        if (!StreamRecordingSettings.IsValidClipWindow(clipBefore, clipAfter))
        {
            UpdateWhileOpen(s => s with
            {
                ClipSecondsBeforeDraft = beforeDraft,
                ClipSecondsAfterDraft = afterDraft,
                ClipWindowProblem = clipBefore + clipAfter == 0
                    ? SettingsPageWords.ClipWindowEmpty
                    : SettingsPageWords.ClipWindowTooLong,
            });
            return;
        }

        UpdateWhileOpen(s => s with
        {
            ClipSecondsBeforeDraft = beforeDraft,
            ClipSecondsAfterDraft = afterDraft,
            ClipWindowProblem = null,
        });
        var current = _settings.Current.StreamRecording;
        if (current.ClipSecondsBefore == clipBefore && current.ClipSecondsAfter == clipAfter) return;

        _settings.Update(s =>
        {
            s.StreamRecording.ClipSecondsBefore = clipBefore;
            s.StreamRecording.ClipSecondsAfter = clipAfter;
        }, HistoryWords.ChangedClipWindow, before ? "clip.secondsBefore" : "clip.secondsAfter");
    }

    public void SetVoiceClipPhrase(string? value)
    {
        if (!StreamRecordingSettings.TryNormalizeVoiceClipPhrase(value, out var phrase))
        {
            UpdateWhileOpen(s => s with { ClipPhraseProblem = SettingsPageWords.ClipPhraseProblem });
            return;
        }

        UpdateWhileOpen(s => s with { ClipPhraseProblem = null });
        _settings.Update(s => s.StreamRecording.VoiceClipPhrase = phrase, HistoryWords.ChangedClipPhrase, "clip.phrase");
    }

    public void SetKeepDays(string? value)
    {
        if (int.TryParse(value, out var days) && ProblemReportSettings.KeepDaysChoices.Contains(days)) _settings.Update(s => s.Problems.KeepDays = days, HistoryWords.ChangedSetting);
    }

    public async Task SetPortAsync(string? value)
    {
        if (!int.TryParse(value, out var port)) return;
        _settings.Update(s => s.Relay.IngestPort = Math.Clamp(port, 1024, 65535), HistoryWords.ChangedPort, "relay.port");
        await RestartRelayIfSafeAsync(BuiltIn ? SettingsPageWords.PortSavedBuiltIn : SettingsPageWords.PortSavedOwnObs);
    }

    public async Task SetLanAsync(object? value)
    {
        UpdateWhileOpen(s => s with { LanNameProblem = null });
        _settings.Update(s => s.Relay.AllowLanIngest = ToBool(value), HistoryWords.ChangedOtherPc);
        await RestartRelayIfSafeAsync(_settings.Current.Relay.AllowLanIngest ? SettingsPageWords.LanAllowed : SettingsPageWords.LanOnlyThisPc);
    }

    /// <summary>Her other PC, as she typed it. The relay looks it up and lets it in by itself (no restart needed).</summary>
    public void SetLanPublisher(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value) && !LanIngest.IsValidName(value))
        {
            UpdateWhileOpen(s => s with { LanNameProblem = SettingsPageWords.LanNameProblem });
            return;
        }

        UpdateWhileOpen(s => s with { LanNameProblem = null });
        _settings.Update(s => s.Relay.LanPublisherAddress = LanIngest.NormalizeName(value), HistoryWords.ChangedOtherPc, "relay.lan");
    }

    /// <summary>The text she copies to send with a question, with keys and her profile folder masked.</summary>
    public string BuildDiagnostics()
    {
        var version = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
        return DiagnosticsBuilder.Build(new DiagnosticsSnapshot(version, Environment.OSVersion.VersionString, _tools.Status, _relay.Status, _obs.Status, _overlay.ObsClientCount, _overlay.BrowserClientCount, _settings.Current, _logs.Recent(300)), _masker.Mask);
    }

    public void NoteDiagnosticsCopied() => UpdateWhileOpen(s => s with { Problems = new ProblemsNote(ProblemsWords.CopiedHelpInfo, false) });

    /// <summary>
    /// Saves a zip of the notes and logs where she picks. Not an undoable change, like Copy help info. A cancelled picker
    /// does nothing; a failure says so plainly and the button is offered again.
    /// </summary>
    public async Task SaveProblemReportAsync(Func<string, string, string, Task<string?>> pickSaveFile)
    {
        ArgumentNullException.ThrowIfNull(pickSaveFile);
        lock (Gate)
        {
            if (IsClosed || State.SavingReport) return;
            UpdateQuietly(s => s with { SavingReport = true });
        }
        RaiseChanged();

        try
        {
            var now = _time.GetUtcNow();
            var path = await pickSaveFile(ProblemsWords.SaveReportTitle, ProblemsWords.ReportFilter, ProblemsWords.ReportFileName(now.ToLocalTime())).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(path)) return;

            var help = BuildDiagnostics();
            var days = _settings.Current.Problems.KeepDaysOrDefault;
            var logs = _paths.LogsDir;
            var mask = _masker.Mask;
            await Task.Run(() => ProblemReportBuilder.Write(logs, days, now, help, mask, path)).ConfigureAwait(false);
            UpdateWhileOpen(s => s with { Problems = new ProblemsNote(ProblemsWords.SavedReport, false) });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            _logger.LogWarning(ex, "The problem report couldn't be saved.");
            UpdateWhileOpen(s => s with { Problems = new ProblemsNote(ProblemsWords.ReportFailed, true) });
        }
        finally
        {
            UpdateWhileOpen(s => s with { SavingReport = false });
        }
    }

    public void DeleteReports()
    {
        var deleted = _crashes.DeleteAll();
        UpdateWhileOpen(s => s with { Problems = new ProblemsNote(ProblemsWords.Deleted(deleted), false) });
    }

    public void RunSetupAgain() => _settings.Update(s => s.FirstRunCompleted = false);

    public void Dispose()
    {
        if (!Close()) return;
        _settings.Changed -= OnSettingsChanged;
        _studio.Changed -= OnStudioChanged;
        _tools.Changed -= OnAnyChanged;
        _relay.StatusChanged -= OnAnyChanged;
        _activity.Changed -= OnAnyChanged;
        _obs.StatusChanged -= OnAnyChanged;
        _engine.StatusChanged -= OnAnyChanged;
        _obsProcess.StatusChanged -= OnObsProcessChanged;
        _obsWatch.Dispose();
    }

    private async Task RestartRelayIfSafeAsync(string savedMessage)
    {
        if (_relay.Status.Phase == RelayPhase.Live)
        {
            UpdateWhileOpen(s => s with { Message = SettingsPageWords.AppliesAfterStop(savedMessage) });
            return;
        }

        try
        {
            await _relay.StartAsync();
            UpdateWhileOpen(s => s with { Message = savedMessage });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Restarting the relay after a settings change failed");
            UpdateWhileOpen(s => s with { Message = _masker.Mask(ex.Message) });
        }
    }

    private async Task DetectAutoEncoderAsync()
    {
        try
        {
            var info = await _relay.DetectVerticalEncoderAsync();
            UpdateWhileOpen(s => s with { EncoderAuto = info.DisplayName });
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not tell which encoder Auto would pick");
            UpdateWhileOpen(s => s with { EncoderAuto = SettingsPageWords.EncoderAutoLater });
        }
    }

    private void OnObsProcessChanged(object? sender, EventArgs e) => UpdateWhileOpen(s => s with { ObsOpen = _obsProcess.Status.IsRunning });

    private void OnStudioChanged(object? sender, StudioChangedEventArgs e)
    {
        var key = BrandKey(_studio.Current.Brand);
        if (string.Equals(key, _brandKey, StringComparison.Ordinal)) return;
        _brandKey = key;
        RaiseChanged();
    }

    private static string BrandKey(BrandForgeKit? brand) =>
        brand is null ? "" : brand.Name + "\n" + brand.SourceId + "\n" + brand.CssVariables();

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        var recording = _settings.Current.StreamRecording;
        lock (Gate)
        {
            if (IsClosed) return;
            var changed = recording.ClipSecondsBefore != _savedClipSecondsBefore
                || recording.ClipSecondsAfter != _savedClipSecondsAfter;
            if (changed)
            {
                _savedClipSecondsBefore = recording.ClipSecondsBefore;
                _savedClipSecondsAfter = recording.ClipSecondsAfter;
                UpdateQuietly(s => s with
                {
                    ClipSecondsBeforeDraft = recording.ClipSecondsBefore.ToString(CultureInfo.InvariantCulture),
                    ClipSecondsAfterDraft = recording.ClipSecondsAfter.ToString(CultureInfo.InvariantCulture),
                    ClipWindowProblem = null,
                });
            }
        }
        RaiseChanged();
    }

    private void OnAnyChanged(object? sender, EventArgs e) => RaiseChanged();
}
