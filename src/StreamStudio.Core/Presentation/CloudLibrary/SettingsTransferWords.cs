using System.Globalization;
using StreamStudio.CloudLibrary;
using StreamStudio.Core.Presentation.Recording;
using StreamStudio.Core.SettingsTransfer;

namespace StreamStudio.Core.Presentation.CloudLibrary;

/// <summary>Every line the "Your settings on another PC" card says, in plain words.</summary>
public static class SettingsTransferWords
{
    public const string Title = "Your settings on another PC";

    public const string Intro = "Save a copy of your settings, scenes, sounds, pictures, stream keys and sign-ins in your library, locked with a password you choose. On another PC, connect the same library, sign in, and bring them over.";

    public const string Experimental = "Experimental";

    public const string WhatStaysHere = "Each PC keeps its own window places, microphone and speakers, programs it uses, and whether it opens with Windows. Your recorded streams and clips aren't included: send them with Send my files.";

    public const string SaveHeading = "Save this PC's settings";

    public const string PasswordLabel = "Password for this copy";

    public const string ConfirmLabel = "Type the password again";

    public const string PasswordHint = "You'll need it on the other PC. Stream Studio can't get it back for you if it's forgotten.";

    public const string Save = "Save my settings to the library";

    public const string Saved = "Your settings are saved in your library. Bring them over from the other PC.";

    public const string BringHeading = "Bring settings to this PC";

    public const string Look = "Look for saved settings";

    public const string Looking = "Looking in your library…";

    public const string NoneSaved = "No settings are saved in your library yet. Save them from your other PC first.";

    public const string CopiesLabel = "Saved settings";

    public const string OpenPasswordLabel = "Password for the copy you pick";

    public const string Bring = "Bring these settings here";

    public const string Remove = "Remove";

    public const string ConfirmBringTitle = "Replace this PC's settings?";

    public const string ConfirmBringBody = "Your settings, scenes, sounds, pictures, stream keys and sign-ins on this PC are replaced by the copy. This PC's current ones are kept in a safety copy first. Stream Studio restarts to finish.";

    public const string Waiting = "Settings from another PC are ready. Restart Stream Studio to start using them.";

    public const string Restart = "Restart now";

    public const string KeepMine = "Keep this PC's settings";

    public const string Kept = "This PC keeps its own settings.";

    public const string Stop = "Stop";

    public const string DidNotWork = "That didn't work. Try again in a moment.";

    public const string Failed = "Your settings couldn't be brought over, so this PC still has its own. Try again.";

    public static string? PasswordProblem(string password, string confirm) =>
        password.Length < SettingsCipher.MinPasswordLength ? $"Use a password of at least {SettingsCipher.MinPasswordLength} characters."
        : password != confirm ? "The two passwords aren't the same."
        : null;

    /// <summary>How a saved copy is listed: its name without the file ending, and its size.</summary>
    public static string Describe(CloudAsset copy)
    {
        var name = copy.Name.EndsWith(CloudFileFormats.SettingsBackupExtension, StringComparison.OrdinalIgnoreCase)
            ? copy.Name[..^CloudFileFormats.SettingsBackupExtension.Length]
            : copy.Name;
        return $"{name} ({RecordingsPickerPresenter.Size(copy.Bytes)})";
    }

    public static string Ready(SettingsManifest manifest) =>
        $"Settings from {manifest.PcName} are ready. Restart Stream Studio to start using them.";

    public static string Brought(SettingsRestoreResult result) => result.Succeeded
        ? $"These are now your settings from {result.PcName}, saved {result.CreatedAt.ToLocalTime().ToString("MMMM d 'at' h:mm tt", CultureInfo.CurrentCulture)}. This PC's old ones are in the settings-backups folder."
        : Failed;

    public static string Working(SettingsTransferStatus status) => status.Total > 0
        ? $"{status.Work} {Math.Min(100, status.Done * 100 / status.Total)}%"
        : status.Work ?? "";
}
