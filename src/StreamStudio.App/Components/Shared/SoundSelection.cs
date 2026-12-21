using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.App.Components.Shared;

/// <summary>Soundboard options use button IDs; media IDs are kept only for legacy or imported choices.</summary>
internal static class SoundSelection
{
    public static string? Value(string? soundId, string? mediaId) =>
        !string.IsNullOrWhiteSpace(soundId) ? soundId : string.IsNullOrWhiteSpace(mediaId) ? null : mediaId;

    public static bool HasOption(IEnumerable<SoundItem> sounds, string value) => Find(sounds, value) is not null;

    public static SoundItem? Find(IEnumerable<SoundItem> sounds, string? soundId) =>
        string.IsNullOrWhiteSpace(soundId) ? null : sounds.FirstOrDefault(s => s.Id == soundId);

    public static SoundChoice Pick(IEnumerable<SoundItem> sounds, string? value, string? soundId, string? mediaId, SoundTrim? trim = null, string? name = null)
    {
        if (string.IsNullOrWhiteSpace(value)) return new(null, null, null, null);
        if (Find(sounds, value) is { } sound) return new(sound.MediaId, sound.Id, sound.Trim, sound.Name);

        // A removed button or an old media-only choice must not turn into a different button sharing its file.
        if (value == soundId || (soundId is null && value == mediaId)) return new(mediaId, soundId, trim, name);
        return MediaIds.IsValid(value) ? new(value, null, null, null) : new(mediaId, soundId, trim, name);
    }

    /// <summary>Only legacy media-only choices may fall back to a button sharing their file.</summary>
    public static SoundItem? Preview(IEnumerable<SoundItem> sounds, string? soundId, string? mediaId) =>
        !string.IsNullOrWhiteSpace(soundId) ? Find(sounds, soundId)
        : string.IsNullOrWhiteSpace(mediaId) ? null : sounds.FirstOrDefault(s => s.MediaId == mediaId);
}

internal sealed record SoundChoice(string? MediaId, string? SoundId, SoundTrim? Trim, string? Name);
