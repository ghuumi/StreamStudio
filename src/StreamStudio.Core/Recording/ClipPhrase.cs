using StreamStudio.Core.Settings;

namespace StreamStudio.Core.Recording;

public static class ClipPhrase
{
    public static bool Matches(string? text, float confidence) =>
        Matches(text, StreamRecordingSettings.DefaultVoiceClipPhrase, confidence);

    public static bool Matches(string? text, string? phrase, float confidence) =>
        float.IsFinite(confidence) && confidence >= .7f
        && StreamRecordingSettings.TryNormalizeVoiceClipPhrase(text, out var spoken)
        && StreamRecordingSettings.TryNormalizeVoiceClipPhrase(phrase, out var wanted)
        && string.Equals(spoken, wanted, StringComparison.OrdinalIgnoreCase);
}
