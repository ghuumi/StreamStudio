using System.Text.Json.Serialization;

namespace StreamStudio.Core.Settings;

public enum ThemePreference { System, Light, Dark }

/// <summary>What the main window's X (close) button does.</summary>
public enum CloseWindowAction
{
    /// <summary>Not chosen yet: the next X asks (Quit Stream Studio or Keep it running in the tray).</summary>
    Ask,

    /// <summary>X quits Stream Studio and closes everything it started.</summary>
    Quit,

    /// <summary>X hides the window and Stream Studio keeps running in the tray.</summary>
    Tray,
}

/// <summary>What kind of platform a destination is. Custom covers any other RTMP/RTMPS service.</summary>
public enum DestinationKind { Twitch, TikTok, YouTube, Kick, Custom }

/// <summary>
/// How the relay sends the OBS stream to a destination.
/// Copy = as-is (landscape, no re-encode). Vertical = centre crop to 9:16 (re-encode).
/// VerticalFit = whole picture scaled into 9:16 over a blurred copy of itself (re-encode).
/// </summary>
public enum DestinationMode { Copy, Vertical, VerticalFit }

/// <summary>Vertical re-encode quality. Best = 1080x1920 at up to 6000 kbps, Light = 720x1280 at 30 fps, about 3000 kbps.</summary>
public enum VerticalPreset { Best, Light }

public enum EncoderPreference { Auto, Nvenc, Qsv, Amf, X264 }

/// <summary>What makes the picture and sends it to the relay.</summary>
public enum VideoEngineKind
{
    /// <summary>OBS's engine (libobs) running invisibly inside Stream Studio; no OBS install needed.</summary>
    BuiltIn,

    /// <summary>"My own OBS (advanced)": the owner's OBS Studio, controlled over obs-websocket.</summary>
    OwnObs,
}

public static class VideoEngineSettings
{
    /// <summary>True when Stream Studio's built-in engine makes the picture (rather than the owner's own OBS).</summary>
    public static bool UsesBuiltInEngine(this AppSettings settings) =>
        settings is not null && settings.VideoEngine == VideoEngineKind.BuiltIn;
}

/// <summary>Everything in settings.json. Stream keys and passwords are NOT stored here (see <see cref="SecretNames"/>).</summary>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public bool FirstRunCompleted { get; set; }
    public ThemePreference Theme { get; set; } = ThemePreference.System;
    public bool StartWithWindows { get; set; }
    public bool AutomaticUpdates { get; set; } = true;

    /// <summary>What the window's X button does. <see cref="CloseWindowAction.Ask"/> until chosen: the next X asks once.</summary>
    public CloseWindowAction CloseWindow { get; set; } = CloseWindowAction.Ask;

    /// <summary>
    /// The old (0.3.0 and earlier) "Close to tray" switch. It's read once when upgrading and then dropped:
    /// off becomes <see cref="CloseWindowAction.Quit"/>. On (the old default) becomes <see cref="CloseWindowAction.Ask"/>,
    /// so people who never really chose are asked once.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? CloseToTray { get; set; }

    /// <summary>The one-time "Stream Studio is still running" tray balloon was shown.</summary>
    public bool CloseToTrayHintShown { get; set; }

    /// <summary>Cameras or capture cards whose "this is added several times" note was dismissed (each copy's name, joined). Not part of any undo.</summary>
    public List<string> DismissedDeviceShares { get; set; } = [];

    /// <summary>
    /// Twitch and YouTube servers that still had the old unencrypted defaults were moved to the secure ones (0.8.0).
    /// It happens once, so a server she types herself afterwards is never changed.
    /// </summary>
    public bool SecureServersApplied { get; set; }

    /// <summary>
    /// The chat window's shortcut (Ctrl+Alt+C) was set up (0.9.0). It happens once, so a shortcut she clears or changes
    /// afterwards stays the way she left it.
    /// </summary>
    public bool ChatWindowShortcutApplied { get; set; }

    /// <summary>
    /// Built-in engine or the owner's own OBS. Null until chosen, which behaves like <see cref="VideoEngineKind.OwnObs"/>
    /// so people upgrading from 0.2 keep streaming the way they did until the built-in engine is set up.
    /// </summary>
    public VideoEngineKind? VideoEngine { get; set; }

    public BuiltInEngineSettings BuiltInEngine { get; set; } = new();
    public RelaySettings Relay { get; set; } = new();
    public StreamRecordingSettings StreamRecording { get; set; } = new();
    public List<DestinationSettings> Destinations { get; set; } = DestinationSettings.CreateDefaults();
    public OverlaySettings Overlay { get; set; } = new();

    /// <summary>Her Twitch connection for the viewer count and stream title (0.11.0). The tokens are in secrets.dat.</summary>
    public TwitchAccountSettings Twitch { get; set; } = new();

    public ObsSettings Obs { get; set; } = new();
    public ToolsSettings Tools { get; set; } = new();
    public HotkeySettings Hotkeys { get; set; } = new();
    public EditorSettings Editor { get; set; } = new();
    public ChatPanelSettings ChatPanel { get; set; } = new();
    public ChatWindowSettings ChatWindow { get; set; } = new();
    public SoundboardWindowSettings SoundboardWindow { get; set; } = new();
    public CameraWindowSettings CameraWindow { get; set; } = new();
    public RecorderSettings Recorder { get; set; } = new();

    /// <summary>How much Stream Studio writes down about itself, and how long it keeps it. Everything stays on this PC.</summary>
    public ProblemReportSettings Problems { get; set; } = new();
    /// <summary>Her scene groups ("YouTube videos", "Reels", "Shorts"): named lists of scenes to show together.</summary>
    public List<SceneGroup> SceneGroups { get; set; } = [];

    /// <summary>Private, randomly named empty scene used when no scene is showing.</summary>
    public string? BlankSceneName { get; set; }

    /// <summary>Last main window position/size (restored on start), or null for the default.</summary>
    public WindowPlacement? Window { get; set; }
}

/// <summary>Settings → Help → Problems and logs. Nothing here makes anything leave this PC.</summary>
public sealed class ProblemReportSettings
{
    public static readonly int[] KeepDaysChoices = [7, 14, 30];

    /// <summary>Save a report in the logs folder when Stream Studio or its video engine stops unexpectedly.</summary>
    public bool KeepReports { get; set; } = true;

    /// <summary>How long logs and reports are kept: 7, 14 or 30 days.</summary>
    public int KeepDays { get; set; } = 14;

    /// <summary>Write much more detail to the log (for finding a problem). Off normally.</summary>
    public bool DetailedLog { get; set; }

    public int KeepDaysOrDefault => KeepDaysChoices.Contains(KeepDays) ? KeepDays : 14;
}

/// <summary>
/// A named set of scenes for one purpose. Scenes are listed by name; a name whose scene no longer exists is simply not
/// shown, so a deleted scene that comes back with Undo is still in its groups. A scene can be in several groups.
/// </summary>
public sealed class SceneGroup
{
    public const int MaxNameLength = 60;
    public const int MaxGroups = 50;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public List<string> Scenes { get; set; } = [];

    /// <summary>The problem with a group name (empty, too long, or already used by another group), or null when it's fine.</summary>
    public static string? NameProblem(string? name, IEnumerable<string> otherNames)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0) return "Type a name for the group.";
        if (trimmed.Length > MaxNameLength) return $"Use {MaxNameLength} letters or fewer.";
        if (otherNames.Any(n => string.Equals(n, trimmed, StringComparison.OrdinalIgnoreCase))) return "You already have a group with that name.";
        return null;
    }
}

/// <summary>How "Move and resize" behaves. Remembered between runs.</summary>
public sealed class EditorSettings
{
    /// <summary>Dragged things snap to the picture's edges and middle and to each other. Holding Ctrl turns it off for one drag.</summary>
    public bool Snap { get; set; } = true;

    /// <summary>Resizing keeps the shape (dragging a corner and the exact size boxes). Holding Shift does the opposite for one drag.</summary>
    public bool KeepShape { get; set; } = true;
}

/// <summary>The chat panel on the Studio page. Remembered between runs.</summary>
public sealed class ChatPanelSettings
{
    /// <summary>The panel is folded away. Chat isn't read for it while it's folded.</summary>
    public bool Collapsed { get; set; }

    /// <summary>Notes she has dismissed (e.g. that TikTok comments can't show), by destination id.</summary>
    public List<string> DismissedNotes { get; set; } = [];
}

/// <summary>What every pop-out window remembers between runs: whether it was open, and where it was.</summary>
public interface IPopOutWindowSettings
{
    /// <summary>It was open when Stream Studio closed, so it opens again next time. Closing it herself turns this off.</summary>
    bool Open { get; set; }

    /// <summary>Where it was, in screen pixels, or null for the default spot on the main screen.</summary>
    WindowPlacement? Placement { get; set; }
}

/// <summary>
/// The chat window she can put over a game (0.9.0). Remembered between runs: whether it's open, whether clicks go
/// through it, how see-through it is, the text size and where it is.
/// </summary>
public sealed class ChatWindowSettings : IPopOutWindowSettings
{
    public const double DefaultBackground = 0.4;
    public const double MinBackground = 0;
    public const double MaxBackground = 0.9;
    public const double DefaultTextSize = 16;
    public const double MinTextSize = 12;
    public const double MaxTextSize = 32;

    public bool Open { get; set; }

    /// <summary>Clicks and the mouse wheel go straight through it to the game. Unlocked, she can move, resize and scroll it.</summary>
    public bool Locked { get; set; } = true;

    /// <summary>How dark the see-through background is: 0 is clear, <see cref="MaxBackground"/> is nearly solid.</summary>
    public double Background { get; set; } = DefaultBackground;

    /// <summary>The size of the chat text, in pixels at 100% scaling.</summary>
    public double TextSize { get; set; } = DefaultTextSize;

    public WindowPlacement? Placement { get; set; }
}

/// <summary>
/// The pop-out soundboard she can put over a game (0.10.0). Remembered between runs: whether it's open, which board it
/// shows and where it is. Whether she's testing her sound keys is never saved.
/// </summary>
public sealed class SoundboardWindowSettings : IPopOutWindowSettings
{
    /// <summary>Board ids are short; a longer one in the file is damage, and the first board shows instead.</summary>
    public const int MaxBoardIdLength = 128;

    public bool Open { get; set; }

    /// <summary>The board it shows, or null for the first. A board that's been deleted shows the first one instead.</summary>
    public string? BoardId { get; set; }

    public WindowPlacement? Placement { get; set; }
}

/// <summary>
/// The camera window: her camera, or the whole picture, in a window another app (TikTok LIVE Studio) can
/// capture, so two apps can use one camera. Remembered between runs: whether it's open, what it shows and where it is.
/// </summary>
public sealed class CameraWindowSettings : IPopOutWindowSettings
{
    /// <summary>Source names are short; a longer one in the file is damage, and her first camera shows instead.</summary>
    public const int MaxCameraNameLength = 1024;

    public bool Open { get; set; }

    /// <summary>The camera it shows (its source name), or null for her first camera. Follows renames.</summary>
    public string? Camera { get; set; }

    /// <summary>It shows the whole picture viewers see, instead of one camera.</summary>
    public bool WholePicture { get; set; }

    public WindowPlacement? Placement { get; set; }
}

/// <summary>
/// The sound recorder (0.13.0). Remembered between runs: which microphone and which speakers it listens to, and whether
/// each is on. What she recorded is never saved here.
/// </summary>
public sealed class RecorderSettings
{
    /// <summary>Device ids from Windows are long, but a longer one in the file is damage, and the default device is used.</summary>
    public const int MaxDeviceIdLength = 512;

    /// <summary>The microphone to listen to, or null for the one Windows uses.</summary>
    public string? MicrophoneId { get; set; }

    /// <summary>The speakers or headphones to listen to, or null for the ones Windows plays on.</summary>
    public string? SpeakersId { get; set; }

    public bool UseMicrophone { get; set; } = true;

    public bool UseSpeakers { get; set; } = true;
}

/// <summary>App-wide global hotkeys ("Ctrl+Alt+S" style), or null for none. Per-item hotkeys live on the studio items.</summary>
public sealed class HotkeySettings
{
    /// <summary>The chat window's shortcut until she changes it: Ctrl+Alt+C.</summary>
    public const string DefaultChatWindow = "Ctrl+Alt+KeyC";

    public string? StopAllSounds { get; set; }

    /// <summary>Hides the active full-screen screen (Starting soon / BRB / Ending).</summary>
    public string? ClearScreen { get; set; }

    /// <summary>Mutes or unmutes the microphone.</summary>
    public string? MuteMic { get; set; }

    /// <summary>Goes live, the same as the Go live button.</summary>
    public string? GoLive { get; set; }

    /// <summary>Stops streaming straight away: a shortcut can't ask first, so it's a separate key from <see cref="GoLive"/>.</summary>
    public string? StopStreaming { get; set; }

    /// <summary>Starts a recording without going live, or stops the one in progress.</summary>
    public string? ToggleRecording { get; set; }

    /// <summary>Pauses or resumes the recording.</summary>
    public string? PauseRecording { get; set; }

    /// <summary>Marks this moment in the recording, to find it when editing.</summary>
    public string? MarkMoment { get; set; }

    /// <summary>
    /// Locks or unlocks the chat window over a game while it's open (it does nothing while the window is closed, and is
    /// only registered while it's open). Ctrl+Alt+C unless she changed or cleared it (see
    /// <see cref="AppSettings.ChatWindowShortcutApplied"/>).
    /// </summary>
    public string? ChatWindow { get; set; }

    /// <summary>Switches viewers to a scene: scene name → shortcut. Follows renames made while Stream Studio is open.</summary>
    public Dictionary<string, string> Scenes { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Shows or hides a source in one scene: scene name → source name → shortcut.</summary>
    public Dictionary<string, Dictionary<string, string>> Sources { get; set; } = new(StringComparer.Ordinal);
}

public sealed class WindowPlacement
{
    public double Left { get; set; }
    public double Top { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public bool Maximized { get; set; }
}

public sealed class RelaySettings
{
    /// <summary>Local RTMP port OBS publishes to. 1936 is offered when 1935 is taken (e.g. by the Docker relay).</summary>
    public int IngestPort { get; set; } = 1935;

    /// <summary>
    /// "Allow OBS on another PC": accept her own OBS from her other PC on the home network (listens on every network
    /// instead of 127.0.0.1). Only that PC and this one may send. Has no effect with the built-in engine.
    /// </summary>
    public bool AllowLanIngest { get; set; }

    /// <summary>
    /// With <see cref="AllowLanIngest"/>: the name or address of her other PC, which may send besides this PC. The PC
    /// Stream Studio controls OBS on is let in too. Null when she hasn't typed one.
    /// </summary>
    public string? LanPublisherAddress { get; set; }

    public EncoderPreference Encoder { get; set; } = EncoderPreference.Auto;
    public VerticalPreset VerticalPreset { get; set; } = VerticalPreset.Best;

    /// <summary>The video bitrate OBS sends, in kbps. Used for the upload estimate and the Twitch quality guard.</summary>
    public int ObsVideoBitrateKbps { get; set; } = 6000;

    public int ObsAudioBitrateKbps { get; set; } = 160;
}

public sealed class DestinationSettings
{
    public const string TwitchId = "twitch";
    public const string TikTokId = "tiktok";
    public const string YouTubeId = "youtube";
    public const string KickId = "kick";
    public const string Custom1Id = "custom1";
    public const string Custom2Id = "custom2";

    /// <summary>Twitch's secure (RTMPS) "Default" ingest, which picks the nearest server (https://ingest.twitch.tv/ingests).</summary>
    public const string TwitchDefaultServer = "rtmps://ingest.global-contribute.live-video.net/app";

    /// <summary>YouTube's secure (RTMPS) primary ingest (https://support.google.com/youtube/answer/10364924).</summary>
    public const string YouTubeDefaultServer = "rtmps://a.rtmps.youtube.com/live2";

    /// <summary>The unencrypted Twitch default used before 0.8.0; settings that still have it move to <see cref="TwitchDefaultServer"/> once.</summary>
    public const string LegacyTwitchDefaultServer = "rtmp://live.twitch.tv/app";

    /// <summary>The unencrypted YouTube default used before 0.8.0; settings that still have it move to <see cref="YouTubeDefaultServer"/> once.</summary>
    public const string LegacyYouTubeDefaultServer = "rtmp://a.rtmp.youtube.com/live2";

    /// <summary>Stable id: twitch, tiktok, youtube, kick, custom1, custom2.</summary>
    public string Id { get; set; } = "";
    public DestinationKind Kind { get; set; }
    public string DisplayName { get; set; } = "";
    public bool Enabled { get; set; }

    /// <summary>RTMP/RTMPS server URL without the key, e.g. rtmps://ingest.global-contribute.live-video.net/app.</summary>
    public string ServerUrl { get; set; } = "";

    public DestinationMode Mode { get; set; } = DestinationMode.Copy;

    /// <summary>When the stream key was last changed. The key itself is in secrets.dat under <see cref="SecretNames.DestinationKey"/>.</summary>
    public DateTimeOffset? KeyUpdatedAt { get; set; }

    public static List<DestinationSettings> CreateDefaults() =>
    [
        new() { Id = TwitchId, Kind = DestinationKind.Twitch, DisplayName = "Twitch", ServerUrl = TwitchDefaultServer, Mode = DestinationMode.Copy },
        new() { Id = TikTokId, Kind = DestinationKind.TikTok, DisplayName = "TikTok", ServerUrl = "", Mode = DestinationMode.Vertical },
        new() { Id = YouTubeId, Kind = DestinationKind.YouTube, DisplayName = "YouTube", ServerUrl = YouTubeDefaultServer, Mode = DestinationMode.Copy },
        new() { Id = KickId, Kind = DestinationKind.Kick, DisplayName = "Kick", ServerUrl = "", Mode = DestinationMode.Copy },
        new() { Id = Custom1Id, Kind = DestinationKind.Custom, DisplayName = "Custom 1", ServerUrl = "", Mode = DestinationMode.Copy },
        new() { Id = Custom2Id, Kind = DestinationKind.Custom, DisplayName = "Custom 2", ServerUrl = "", Mode = DestinationMode.Copy },
    ];
}

public sealed class OverlaySettings
{
    /// <summary>Port of the local overlay server (OBS Browser Source). Persisted so the OBS URL keeps working.</summary>
    public int Port { get; set; } = 17645;
}

public sealed class ObsSettings
{
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 4455;
    public bool AutoConnect { get; set; } = true;

    /// <summary>Go Live / Stop in the app also starts / stops streaming in OBS.</summary>
    public bool ControlStreaming { get; set; } = true;

    public string OverlaySourceName { get; set; } = "Stream Studio Overlay";

    /// <summary>Open OBS (minimized to the tray) when Stream Studio starts, so OBS runs in the background.</summary>
    public bool LaunchObsOnStart { get; set; } = true;

    /// <summary>
    /// Quitting Stream Studio also closes OBS (gracefully, the way its own X does), but only the OBS that Stream Studio
    /// opened. An OBS she opened herself is never touched.
    /// </summary>
    public bool CloseObsOnQuit { get; set; } = true;

    /// <summary>Optional OBS install folder (the one containing bin\64bit\obs64.exe). Empty = find it automatically.</summary>
    public string? ObsPath { get; set; }

    /// <summary>The OBS audio source the "Mute/unmute mic" button and hotkey control. Empty = OBS's Mic/Aux, else the first microphone.</summary>
    public string? MicInputName { get; set; }

    /// <summary>Show the live OBS picture behind the overlay editors (Stickers, Goals, Timers, Text, Screens).</summary>
    public bool ShowObsPictureInEditors { get; set; } = true;

    /// <summary>The one-time "OBS now opens in the background" notice was shown (for people upgrading from 0.1).</summary>
    public bool BackgroundObsNoticeShown { get; set; }
}

/// <summary>The built-in video engine. Its scenes and its own settings live in <c>engine\</c> next to settings.json.</summary>
public sealed class BuiltInEngineSettings
{
    /// <summary>The "Stream Studio can run OBS's engine itself" offer was dismissed (shown to people upgrading from 0.2).</summary>
    public bool SetupOfferDismissed { get; set; }

    /// <summary>When the scenes were copied from the owner's OBS, or null when they never were.</summary>
    public DateTimeOffset? ImportedFromObsAt { get; set; }
}

public sealed class ToolsSettings
{
    /// <summary>Optional path to the user's own ffmpeg.exe (instead of the downloaded one).</summary>
    public string? CustomFfmpegPath { get; set; }
}

/// <summary>Names of the values kept (DPAPI-encrypted) in secrets.dat.</summary>
public static class SecretNames
{
    public const string PublishKey = "publish-key";
    public const string ObsPassword = "obs-password";
    public const string ObsBackup = "obs-stream-settings-backup";
    public const string OverlayToken = "overlay-token";

    public static string DestinationKey(string destinationId) => "destination-key:" + destinationId;
}
