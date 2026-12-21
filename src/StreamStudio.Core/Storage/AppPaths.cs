namespace StreamStudio.Core.Storage;

/// <summary>
/// Where Stream Studio keeps its files.
/// Roaming (%APPDATA%\StreamStudio): settings.json, studio.json, shallot.json, layouts.json, face-looks.json, secrets.dat, media\, recordings\, obs-backups\, obs-pictures\, engine\, settings-backups\, settings-restore\ (kept on uninstall).
/// Local (%LOCALAPPDATA%\StreamStudioData): tools\, logs\, runtime\, webview\, engine\ (machine-specific, removed on uninstall).
/// Set STREAMSTUDIO_DATA_ROOT to redirect both (tests, portable use): roaming = root\roaming, local = root\local.
/// </summary>
public sealed class AppPaths
{
    public const string DataRootVariable = "STREAMSTUDIO_DATA_ROOT";
    public const string AppFolderName = "StreamStudio";
    public const string LocalDataFolderName = "StreamStudioData";

    public AppPaths(string roamingRoot, string localRoot, IReadOnlyList<string>? legacyLocalRoots = null, string? recordingsDir = null, string? emotesDir = null)
    {
        RoamingRoot = roamingRoot;
        LocalRoot = localRoot;
        LegacyLocalRoots = legacyLocalRoots ?? [];
        StreamRecordingsDir = recordingsDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Stream Studio");
        EmotesDir = emotesDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Stream Studio emotes");
    }

    public string RoamingRoot { get; }
    public string LocalRoot { get; }
    public IReadOnlyList<string> LegacyLocalRoots { get; }

    public string SettingsFile => Path.Combine(RoamingRoot, "settings.json");
    public string StudioFile => Path.Combine(RoamingRoot, "studio.json");

    /// <summary>Private News rundown, scripts and segment editing state; never part of the overlay payload.</summary>
    public string ShallotFile => Path.Combine(RoamingRoot, "shallot.json");

    /// <summary>"My layouts": arrangements saved in the layout editor, reusable in any scene.</summary>
    public string LayoutsFile => Path.Combine(RoamingRoot, "layouts.json");

    /// <summary>"My looks": makeup and touch-up looks saved from the Effects window, reusable on any camera.</summary>
    public string FaceLooksFile => Path.Combine(RoamingRoot, "face-looks.json");
    public string SecretsFile => Path.Combine(RoamingRoot, "secrets.dat");
    public string MediaDir => Path.Combine(RoamingRoot, "media");

    /// <summary>Which local files have been sent to the cloud library, and which stay on this PC only.</summary>
    public string CloudLibraryFile => Path.Combine(RoamingRoot, "cloud-library.json");

    /// <summary>Which cloud library to use: its web address and the Microsoft sign-in it expects. Nothing in it is secret.</summary>
    public string CloudAccountFile => Path.Combine(RoamingRoot, "cloud-account.json");

    /// <summary>Where cloud downloads wait until they've been checked and imported.</summary>
    public string CloudDownloadsDir => Path.Combine(LocalRoot, "runtime", "cloud");

    /// <summary>Settings brought from another PC, waiting to replace this PC's when Stream Studio next opens. Beside the files they
    /// replace, so swapping them in is a quick move.</summary>
    public string SettingsRestoreDir => Path.Combine(RoamingRoot, "settings-restore");

    /// <summary>The settings this PC had before others were brought here, newest first by name. Kept so nothing is lost.</summary>
    public string SettingsSafetyCopiesDir => Path.Combine(RoamingRoot, "settings-backups");

    /// <summary>A locked settings copy while it's made or opened. Emptied when the work finishes.</summary>
    public string SettingsTransferDir => Path.Combine(LocalRoot, "runtime", "settings-transfer");

    /// <summary>How the last bringing-over of settings went, said once on the Cloud library page.</summary>
    public string SettingsRestoreResultFile => Path.Combine(LocalRoot, "runtime", "settings-restore-result.json");

    /// <summary>Where a file waits while it's turned into a format the cloud library keeps, until it has been sent. Emptied at the start of every send.</summary>
    public string CloudConvertDir => Path.Combine(LocalRoot, "runtime", "cloud-convert");

    /// <summary>"My recordings": every sound recorded in the app, kept until she deletes it (never cleaned up automatically, unlike media\ and runtime\).</summary>
    public string RecordingLibraryDir => Path.Combine(RoamingRoot, "recordings");
    public string RecordingLibraryIndexFile => Path.Combine(RecordingLibraryDir, "library.json");

    /// <summary>Copies of OBS's settings made before Stream Studio changes them (kept on uninstall, so they can always be restored).</summary>
    public string ObsBackupsDir => Path.Combine(RoamingRoot, "obs-backups");

    /// <summary>Copies of pictures put into OBS scenes from the media library, so deleting a sticker never breaks a scene.</summary>
    public string ObsPicturesDir => Path.Combine(RoamingRoot, "obs-pictures");

    /// <summary>The built-in video engine's scenes (in OBS's own JSON format), its settings and rolling backups.</summary>
    public string EngineDir => Path.Combine(RoamingRoot, "engine");
    public string EngineScenesFile => Path.Combine(EngineDir, "scenes.json");
    public string EngineSettingsFile => Path.Combine(EngineDir, "engine-settings.json");
    public string EngineBackupsDir => Path.Combine(EngineDir, "backups");

    /// <summary>The engine's machine-specific working files: plugin settings and the browser sources' cache.</summary>
    public string EngineCacheDir => Path.Combine(LocalRoot, "engine");
    public string ToolsDir => Path.Combine(LocalRoot, "tools");
    public string LogsDir => Path.Combine(LocalRoot, "logs");
    public string RuntimeDir => Path.Combine(LocalRoot, "runtime");

    /// <summary>Short-lived WAV files: what the recorder just made, and the copies "My recordings" hands to a page. Cleaned up after a day.</summary>
    public string RecordingTempDir => Path.Combine(RuntimeDir, "recordings");
    public string WebViewDataDir => Path.Combine(LocalRoot, "webview");

    /// <summary>User videos stay outside the installer's disposable data. Portable/test roots stay self-contained.</summary>
    public string StreamRecordingsDir { get; }

    /// <summary>Where saved emote files go. Test and portable roots keep it inside the root.</summary>
    public string EmotesDir { get; }

    /// <summary>Where saved stream clips go, inside the recordings folder.</summary>
    public string StreamClipsDir => Path.Combine(StreamRecordingsDir, "Clips");

    public static AppPaths FromEnvironment()
    {
        var root = Environment.GetEnvironmentVariable(DataRootVariable);
        if (!string.IsNullOrWhiteSpace(root))
        {
            return ForRoot(root);
        }

        return new AppPaths(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LocalDataFolderName),
            [Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolderName)]);
    }

    public static AppPaths ForRoot(string root) =>
        new(Path.Combine(root, "roaming"), Path.Combine(root, "local"), recordingsDir: Path.Combine(root, "recordings"), emotesDir: Path.Combine(root, "emotes"));

    public static AppPaths ForVelopackRoot(string velopackRoot, string roamingRoot)
    {
        var fullRoot = Path.GetFullPath(velopackRoot);
        var parent = Path.GetDirectoryName(fullRoot) ?? fullRoot;
        var dataName = Path.GetFileName(fullRoot) + "Data";
        return new AppPaths(roamingRoot, Path.Combine(parent, dataName), [fullRoot]);
    }

    public void EnsureCreated()
    {
        foreach (var dir in new[] { RoamingRoot, LocalRoot, MediaDir, RecordingLibraryDir, EngineCacheDir, ToolsDir, LogsDir, RuntimeDir, WebViewDataDir })
        {
            Directory.CreateDirectory(dir);
        }
    }
}
