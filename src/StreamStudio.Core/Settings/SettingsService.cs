using Microsoft.Extensions.Logging;
using StreamStudio.Core.Hotkeys;
using StreamStudio.Core.History;
using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.Settings;

/// <summary>settings.json: each change is written straight away, before listeners hear about it.</summary>
internal sealed class SettingsService : JsonStateStore<AppSettings>, ISettingsService
{
    private static readonly HashSet<string> Recorded = new(StringComparer.Ordinal) { "theme", "closeWindow", "closeToTray", "startWithWindows", "automaticUpdates", "hotkeys", "editor", "sceneGroups", "streamRecording", "chatPanel", "relay", "destinations", "videoEngine", "recorder", "problems" };

    /// <summary>Choices that restart the relay or the video engine when they change, so undo and redo wait until the stream is over.</summary>
    private static readonly string[][] Restarting = [["videoEngine"], ["relay", "ingestPort"], ["relay", "allowLanIngest"]];
    private readonly Func<StudioBusy>? _busy;

    public SettingsService(AppPaths paths, ILogger<SettingsService> logger, IUndoHistory? history = null, Func<StudioBusy>? busy = null)
        : base(new StateFile<AppSettings>(paths.SettingsFile, "settings", AppSettings.CurrentSchemaVersion, CreateDefaultSettings, Normalize), SavePolicy.Immediate, logger, history)
    {
        _busy = busy;
    }

    public override AppSettings Update(Action<AppSettings> mutate) => Update(mutate, null);

    public AppSettings Update(Action<AppSettings> mutate, string? description, string? mergeKey = null)
    {
        ArgumentNullException.ThrowIfNull(mutate);
        return Commit(HistoryAreas.Settings, mutate, StoreRecording.WhenDescribed, description, mergeKey);
    }

    /// <summary>Only settings the user picked on purpose are recorded: never window spots, dismissed notes or account details.</summary>
    internal static bool IsRecorded(IReadOnlyList<string> path) =>
        path.Count > 0 && (Recorded.Contains(path[0]) || (path.Count > 1 && path[0] == "obs" && path[1] == "micInputName")) && !path.Any(s => s.StartsWith("dismissed", StringComparison.OrdinalIgnoreCase) || s.StartsWith("placement", StringComparison.OrdinalIgnoreCase));

    protected override void CheckCanReplay(IReadOnlyList<PropertyChange> changes)
    {
        var busy = _busy?.Invoke() ?? StudioBusy.Nothing;
        if (busy != StudioBusy.Nothing && changes.Any(c => Restarting.Any(r => c.Path.Count >= r.Length && r.Zip(c.Path).All(p => string.Equals(p.First, p.Second, StringComparison.OrdinalIgnoreCase)))))
        {
            throw new HistoryBlockedException(busy == StudioBusy.Recording ? HistoryWords.StopTheRecordingFirst : HistoryWords.StopTheStreamFirst);
        }
    }

    protected override IReadOnlyList<PropertyChange> Diff(AppSettings before, AppSettings after) => PropertyChanges.Diff(before, after, IsRecorded);

    private static AppSettings CreateDefaultSettings() => new() { VideoEngine = VideoEngineKind.BuiltIn };

    internal static AppSettings Normalize(AppSettings settings)
    {
        settings.SchemaVersion = Math.Max(1, settings.SchemaVersion);
        settings.Relay ??= new RelaySettings();
        settings.Overlay ??= new OverlaySettings();
        settings.Obs ??= new ObsSettings();
        settings.Tools ??= new ToolsSettings();
        settings.Hotkeys ??= new HotkeySettings();
        settings.Editor ??= new EditorSettings();
        settings.ChatPanel ??= new ChatPanelSettings();
        settings.ChatPanel.DismissedNotes = (settings.ChatPanel.DismissedNotes ?? []).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.Ordinal).ToList();
        settings.ChatWindow = NormalizeChatWindow(settings.ChatWindow);
        settings.SoundboardWindow = NormalizeSoundboardWindow(settings.SoundboardWindow);
        settings.CameraWindow = NormalizeCameraWindow(settings.CameraWindow);
        settings.Recorder = NormalizeRecorder(settings.Recorder);
        settings.SceneGroups = NormalizeSceneGroups(settings.SceneGroups);
        settings.StreamRecording ??= new StreamRecordingSettings();
        settings.StreamRecording.CleanupAgeDays = SafeLimit(
            settings.StreamRecording.CleanupAgeDays,
            StreamRecordingSettings.MinCleanupAgeDays,
            StreamRecordingSettings.MaxCleanupAgeDays,
            StreamRecordingSettings.DefaultCleanupAgeDays);
        settings.StreamRecording.MaxStorageGb = SafeLimit(
            settings.StreamRecording.MaxStorageGb,
            StreamRecordingSettings.MinMaxStorageGb,
            StreamRecordingSettings.MaxMaxStorageGb,
            StreamRecordingSettings.DefaultMaxStorageGb);
        settings.StreamRecording.VoiceClipPhrase = StreamRecordingSettings.VoiceClipPhraseOrDefault(settings.StreamRecording.VoiceClipPhrase);
        settings.StreamRecording.ClipSecondsBefore = settings.StreamRecording.ClipSecondsBefore is >= 0 and <= StreamRecordingSettings.MaxClipLengthSeconds
            ? settings.StreamRecording.ClipSecondsBefore
            : StreamRecordingSettings.DefaultClipSecondsBefore;
        settings.StreamRecording.ClipSecondsAfter = settings.StreamRecording.ClipSecondsAfter is >= 0 and <= StreamRecordingSettings.MaxClipLengthSeconds
            ? settings.StreamRecording.ClipSecondsAfter
            : StreamRecordingSettings.DefaultClipSecondsAfter;
        if (!StreamRecordingSettings.IsValidClipWindow(settings.StreamRecording.ClipSecondsBefore, settings.StreamRecording.ClipSecondsAfter))
        {
            if (settings.StreamRecording.ClipSecondsBefore == 0 && settings.StreamRecording.ClipSecondsAfter == 0)
            {
                settings.StreamRecording.ClipSecondsBefore = StreamRecordingSettings.DefaultClipSecondsBefore;
                settings.StreamRecording.ClipSecondsAfter = StreamRecordingSettings.DefaultClipSecondsAfter;
            }
            else
            {
                settings.StreamRecording.ClipSecondsAfter =
                    Math.Max(0, StreamRecordingSettings.MaxClipLengthSeconds - settings.StreamRecording.ClipSecondsBefore);
            }
        }
        settings.Hotkeys.Scenes = Shortcuts(settings.Hotkeys.Scenes);
        settings.Hotkeys.Sources = (settings.Hotkeys.Sources ?? [])
            .Where(scene => !string.IsNullOrEmpty(scene.Key))
            .Select(scene => KeyValuePair.Create(scene.Key, Shortcuts(scene.Value)))
            .Where(scene => scene.Value.Count > 0)
            .ToDictionary(StringComparer.Ordinal);
        settings.BuiltInEngine ??= new BuiltInEngineSettings();
        settings.VideoEngine = settings.VideoEngine is { } engine && !Enum.IsDefined(engine) ? null : settings.VideoEngine;

        settings.Theme = Enum.IsDefined(settings.Theme) ? settings.Theme : ThemePreference.System;
        if (settings.CloseToTray == false && settings.CloseWindow == CloseWindowAction.Ask)
        {
            settings.CloseWindow = CloseWindowAction.Quit;
        }

        settings.CloseToTray = null;
        settings.CloseWindow = Enum.IsDefined(settings.CloseWindow) ? settings.CloseWindow : CloseWindowAction.Ask;
        settings.Relay.Encoder = Enum.IsDefined(settings.Relay.Encoder) ? settings.Relay.Encoder : EncoderPreference.Auto;
        settings.Relay.VerticalPreset = Enum.IsDefined(settings.Relay.VerticalPreset) ? settings.Relay.VerticalPreset : VerticalPreset.Best;
        settings.Relay.IngestPort = Clamp(settings.Relay.IngestPort, 1024, 65535, 1935);
        settings.Relay.ObsVideoBitrateKbps = Clamp(settings.Relay.ObsVideoBitrateKbps, 500, 50000, 6000);
        settings.Relay.ObsAudioBitrateKbps = Clamp(settings.Relay.ObsAudioBitrateKbps, 64, 320, 160);
        settings.Relay.LanPublisherAddress = StreamStudio.Core.Relay.LanIngest.NormalizeName(settings.Relay.LanPublisherAddress);
        settings.Overlay.Port = Clamp(settings.Overlay.Port, 1024, 65535, 17645);
        settings.Obs.Port = Clamp(settings.Obs.Port, 1, 65535, 4455);
        settings.Obs.Host = string.IsNullOrWhiteSpace(settings.Obs.Host) ? "127.0.0.1" : settings.Obs.Host.Trim();
        settings.Obs.OverlaySourceName = string.IsNullOrWhiteSpace(settings.Obs.OverlaySourceName) ? "Stream Studio Overlay" : settings.Obs.OverlaySourceName.Trim();
        settings.Obs.ObsPath = string.IsNullOrWhiteSpace(settings.Obs.ObsPath) ? null : settings.Obs.ObsPath.Trim();
        settings.Obs.MicInputName = string.IsNullOrWhiteSpace(settings.Obs.MicInputName) ? null : settings.Obs.MicInputName;
        settings.Twitch = TwitchAccountSettings.Normalize(settings.Twitch);

        var existing = (settings.Destinations ?? [])
            .Where(d => d is not null && !string.IsNullOrWhiteSpace(d.Id))
            .GroupBy(d => d.Id.Trim().ToLowerInvariant(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var defaults = DestinationSettings.CreateDefaults();
        var normalized = new List<DestinationSettings>(defaults.Count);
        foreach (var d in defaults)
        {
            if (existing.TryGetValue(d.Id, out var value))
            {
                value.Id = d.Id;
                value.Kind = d.Kind;
                value.Mode = Enum.IsDefined(value.Mode) ? value.Mode : d.Mode;
                value.ServerUrl = value.ServerUrl?.Trim() ?? string.Empty;
                value.DisplayName = d.Id switch
                {
                    DestinationSettings.TwitchId => "Twitch",
                    DestinationSettings.TikTokId => "TikTok",
                    DestinationSettings.YouTubeId => "YouTube",
                    DestinationSettings.KickId => "Kick",
                    DestinationSettings.Custom1Id => string.IsNullOrWhiteSpace(value.DisplayName) ? "Custom 1" : value.DisplayName.Trim(),
                    DestinationSettings.Custom2Id => string.IsNullOrWhiteSpace(value.DisplayName) ? "Custom 2" : value.DisplayName.Trim(),
                    _ => d.DisplayName,
                };
                normalized.Add(value);
            }
            else
            {
                normalized.Add(d);
            }
        }

        settings.Destinations = normalized;
        ApplySecureServers(settings);
        ApplyChatWindowShortcut(settings);
        return settings;
    }

    /// <summary>The chat window's settings within their limits, so a damaged or hand-edited file can't make it unreadable or lose it.</summary>
    private static ChatWindowSettings NormalizeChatWindow(ChatWindowSettings? window)
    {
        window ??= new ChatWindowSettings();
        window.Background = Limit(window.Background, ChatWindowSettings.MinBackground, ChatWindowSettings.MaxBackground, ChatWindowSettings.DefaultBackground);
        window.TextSize = Limit(window.TextSize, ChatWindowSettings.MinTextSize, ChatWindowSettings.MaxTextSize, ChatWindowSettings.DefaultTextSize);
        KeepPlacementOnADesktop(window);
        return window;
    }

    /// <summary>
    /// A pop-out window's spot or size that isn't a number on a real desktop is dropped, so it opens in its default spot.
    /// A spot that is one is never maximized.
    /// </summary>
    private static void KeepPlacementOnADesktop(IPopOutWindowSettings window)
    {
        if (window.Placement is not { } placement)
        {
            return;
        }

        if (IsCoordinate(placement.Left) && IsCoordinate(placement.Top) && IsSize(placement.Width) && IsSize(placement.Height))
        {
            placement.Maximized = false;
        }
        else
        {
            window.Placement = null;
        }
    }

    /// <summary>
    /// The sound recorder's settings: a device id that can't be one is dropped, so the recorder uses the device Windows
    /// uses instead of looking for something that isn't there.
    /// </summary>
    private static RecorderSettings NormalizeRecorder(RecorderSettings? recorder)
    {
        recorder ??= new RecorderSettings();
        recorder.MicrophoneId = NormalizeDeviceId(recorder.MicrophoneId);
        recorder.SpeakersId = NormalizeDeviceId(recorder.SpeakersId);
        return recorder;
    }

    private static string? NormalizeDeviceId(string? id)
    {
        var trimmed = id?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > RecorderSettings.MaxDeviceIdLength || trimmed.Any(char.IsControl) ? null : trimmed;
    }

    private static List<SceneGroup> NormalizeSceneGroups(List<SceneGroup>? groups)
    {
        var result = new List<SceneGroup>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in groups ?? [])
        {
            var name = group?.Name?.Trim();
            if (group is null || string.IsNullOrEmpty(name) || name.Length > SceneGroup.MaxNameLength || result.Count >= SceneGroup.MaxGroups
                || result.Any(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var id = string.IsNullOrWhiteSpace(group.Id) || !ids.Add(group.Id) ? Guid.NewGuid().ToString("N") : group.Id;
            ids.Add(id);
            result.Add(new SceneGroup
            {
                Id = id,
                Name = name,
                Scenes = (group.Scenes ?? []).Where(s => !string.IsNullOrEmpty(s)).Distinct(StringComparer.Ordinal).ToList(),
            });
        }

        return result;
    }

    /// <summary>
    /// The pop-out soundboard's settings, so a damaged or hand-edited file can't lose it or point it at nonsense: a
    /// damaged spot is dropped (it opens in its default spot), and a board id that can't be one is dropped (it shows the
    /// first board).
    /// </summary>
    private static SoundboardWindowSettings NormalizeSoundboardWindow(SoundboardWindowSettings? window)
    {
        window ??= new SoundboardWindowSettings();
        var board = window.BoardId?.Trim();
        window.BoardId = string.IsNullOrEmpty(board) || board.Length > SoundboardWindowSettings.MaxBoardIdLength || board.Any(char.IsControl) ? null : board;
        KeepPlacementOnADesktop(window);
        return window;
    }

    /// <summary>
    /// The camera window's settings, so a damaged or hand-edited file can't lose it: a damaged spot is dropped (it opens
    /// in its default spot), and a camera name that can't be one is dropped (it shows her first camera).
    /// </summary>
    private static CameraWindowSettings NormalizeCameraWindow(CameraWindowSettings? window)
    {
        window ??= new CameraWindowSettings();
        if (string.IsNullOrWhiteSpace(window.Camera) || window.Camera.Length > CameraWindowSettings.MaxCameraNameLength)
        {
            window.Camera = null;
        }

        KeepPlacementOnADesktop(window);
        return window;
    }

    /// <summary>
    /// Once (0.9.0): the chat window gets its shortcut, Ctrl+Alt+C, unless another of her app-wide shortcuts already uses
    /// those keys. A shortcut she clears or changes afterwards stays the way she left it.
    /// </summary>
    private static void ApplyChatWindowShortcut(AppSettings settings)
    {
        if (settings.ChatWindowShortcutApplied)
        {
            return;
        }

        settings.ChatWindowShortcutApplied = true;
        if (settings.Hotkeys.ChatWindow is not null || !HotkeyGesture.TryParse(HotkeySettings.DefaultChatWindow, out var gesture, out _))
        {
            return;
        }

        var taken = new[] { settings.Hotkeys.StopAllSounds, settings.Hotkeys.ClearScreen, settings.Hotkeys.MuteMic, settings.Hotkeys.GoLive, settings.Hotkeys.StopStreaming, settings.Hotkeys.ToggleRecording, settings.Hotkeys.PauseRecording, settings.Hotkeys.MarkMoment }
            .Concat(settings.Hotkeys.Scenes.Values)
            .Concat(settings.Hotkeys.Sources.Values.SelectMany(shortcuts => shortcuts.Values))
            .Any(text => HotkeyGesture.TryParse(text, out var other, out _) && other == gesture);
        if (!taken)
        {
            settings.Hotkeys.ChatWindow = HotkeySettings.DefaultChatWindow;
        }
    }

    /// <summary>Far beyond any real desktop, in pixels: a saved spot past this is damaged, not a screen.</summary>
    private const double MaxScreenCoordinate = 100_000;

    private static bool IsCoordinate(double value) => double.IsFinite(value) && Math.Abs(value) <= MaxScreenCoordinate;

    private static bool IsSize(double value) => double.IsFinite(value) && value > 0 && value <= MaxScreenCoordinate;

    private static double Limit(double value, double min, double max, double fallback) => double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;

    /// <summary>
    /// Once (0.8.0): Twitch and YouTube servers that are still exactly the old unencrypted defaults move to the secure
    /// defaults. Any other server, including one she typed herself, is left as it is.
    /// </summary>
    private static void ApplySecureServers(AppSettings settings)
    {
        if (settings.SecureServersApplied)
        {
            return;
        }

        foreach (var destination in settings.Destinations)
        {
            if (destination.Id == DestinationSettings.TwitchId && string.Equals(destination.ServerUrl, DestinationSettings.LegacyTwitchDefaultServer, StringComparison.Ordinal))
            {
                destination.ServerUrl = DestinationSettings.TwitchDefaultServer;
            }
            else if (destination.Id == DestinationSettings.YouTubeId && string.Equals(destination.ServerUrl, DestinationSettings.LegacyYouTubeDefaultServer, StringComparison.Ordinal))
            {
                destination.ServerUrl = DestinationSettings.YouTubeDefaultServer;
            }
        }

        settings.SecureServersApplied = true;
    }

    private static int Clamp(int value, int min, int max, int fallback)
    {
        if (value == 0)
        {
            value = fallback;
        }

        return Math.Clamp(value, min, max);
    }

    private static int SafeLimit(int value, int min, int max, int fallback) =>
        value >= min && value <= max ? value : fallback;

    /// <summary>A name → shortcut map without blank names or shortcuts (a cleared shortcut is removed, not kept empty).</summary>
    private static Dictionary<string, string> Shortcuts(Dictionary<string, string>? shortcuts) =>
        (shortcuts ?? [])
            .Where(s => !string.IsNullOrEmpty(s.Key) && !string.IsNullOrWhiteSpace(s.Value))
            .ToDictionary(s => s.Key, s => s.Value.Trim(), StringComparer.Ordinal);
}
