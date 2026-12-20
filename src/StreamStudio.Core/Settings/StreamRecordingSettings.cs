namespace StreamStudio.Core.Settings;

public sealed class StreamRecordingSettings
{
    public const int DefaultCleanupAgeDays = 30;
    public const int MinCleanupAgeDays = 1;
    public const int MaxCleanupAgeDays = 3650;
    public const int DefaultMaxStorageGb = 100;
    public const int MinMaxStorageGb = 1;
    public const int MaxMaxStorageGb = 10000;
    public const int DefaultClipSecondsBefore = 60;
    public const int DefaultClipSecondsAfter = 60;
    public const int MaxClipLengthSeconds = 300;
    public const int MaxVoiceClipPhraseLength = 48;
    public const string DefaultVoiceClipPhrase = "clip that";

    public bool AutoRecord { get; set; } = true;
    public bool VoiceClips { get; set; }
    public string VoiceClipPhrase { get; set; } = DefaultVoiceClipPhrase;
    public int ClipSecondsBefore { get; set; } = DefaultClipSecondsBefore;
    public int ClipSecondsAfter { get; set; } = DefaultClipSecondsAfter;
    public bool AutoCleanup { get; set; }
    public int CleanupAgeDays { get; set; } = DefaultCleanupAgeDays;
    public int MaxStorageGb { get; set; } = DefaultMaxStorageGb;

    public static bool IsValidClipWindow(int before, int after) =>
        before is >= 0 and <= MaxClipLengthSeconds
        && after >= 0 && after <= MaxClipLengthSeconds - before
        && (before > 0 || after > 0);

    public static bool TryNormalizeVoiceClipPhrase(string? value, out string phrase)
    {
        phrase = string.Join(' ', (value ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return phrase.Length is > 0 and <= MaxVoiceClipPhraseLength && !phrase.Any(char.IsControl);
    }

    public static string VoiceClipPhraseOrDefault(string? value) =>
        TryNormalizeVoiceClipPhrase(value, out var phrase) ? phrase : DefaultVoiceClipPhrase;
}
