using System.Globalization;

namespace StreamStudio.Core.Presentation.Settings;

/// <summary>Words the Settings page builds in code, kept in one place.</summary>
public static class SettingsPageWords
{
    public const string ToolsReady = "Streaming tools are ready.";
    public const string ToolsImported = "Imported and checked the tools.";
    public const string UsingDownloadedFfmpeg = "Using the downloaded FFmpeg.";
    public const string EncoderChecking = "Checking…";
    public const string EncoderAutoLater = "Auto will choose when you go live.";
    public const string LanNameProblem = "Type the PC's name (letters, numbers and dashes) or its address, like 192.168.1.20.";
    public const string LanAllowed = "OBS on another PC is allowed. If Windows asks, allow Stream Studio through the firewall.";
    public const string LanOnlyThisPc = "Only OBS on this PC can send to Stream Studio.";
    public const string PortSavedBuiltIn = "Port saved.";
    public const string PortSavedOwnObs = "Port saved. OBS must use the new server.";
    public const string LanNameHintOtherPc = "On that PC, its name is in Windows Settings → System → About (Device name).";
    public const string LanNameHintSamePc = "Stream Studio already allows the PC where it controls OBS. Add a name here only for a different PC.";
    public const string CloseQuitHint = "Closes Stream Studio and everything it started.";
    public const string CloseTrayHint = "Shortcuts, alerts and overlays keep working. To quit, right-click the Stream Studio icon next to the clock and choose Quit.";
    public const string CloseAskHint = "Stream Studio asks the next time you close the window.";
    public const string ClipSecondsProblem = "Enter a whole number from 0 to 300 seconds.";
    public const string ClipWindowEmpty = "Keep at least 1 second in the clip.";
    public const string ClipWindowTooLong = "Keep the whole clip at 5 minutes or less.";
    public const string ClipPhraseProblem = "Use a short phrase, 48 characters or fewer.";
    public const string BrandForgeKitTooLarge = "That BrandForge kit is too large.";
    public const string BrandForgeKitInvalid = "That file is not a BrandForge v1 kit.";
    public const string BrandForgeKitReadFailed = "The BrandForge kit could not be read. Choose it again.";
    public const string BrandForgeKitRemoved = "The BrandForge kit was removed from the app. Current stream graphics keep their colours until you change them.";

    public static string UsingFfmpeg(string? version) => $"Using FFmpeg {version}.";

    public static string AppliedBrandForgeKit(string name) =>
        $"Applied the “{name}” BrandForge kit. The stream changes can be undone.";

    public static string AppliesAfterStop(string saved) => saved + " It applies after you stop.";

    public static string ClipLength(int before, int after) => SpokenLength(before + after);

    public static string ClipWindowHint(int before, int after) =>
        $"{SpokenLength(before)} before the button or words, and {SpokenLength(after)} after.";

    private static string SpokenLength(int seconds)
    {
        var minutes = seconds / 60;
        var remainder = seconds % 60;
        if (minutes == 0) return string.Create(CultureInfo.InvariantCulture, $"{seconds} {(seconds == 1 ? "second" : "seconds")}");
        var minuteText = $"{minutes} {(minutes == 1 ? "minute" : "minutes")}";
        return remainder == 0 ? minuteText : $"{minuteText} {remainder} {(remainder == 1 ? "second" : "seconds")}";
    }
}
