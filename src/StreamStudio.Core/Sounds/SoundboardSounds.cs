using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Sounds;

/// <summary>Defaults shared by the soundboard page and pop-out when a sound is added.</summary>
public static class SoundboardSounds
{
    public static readonly string[] Emojis = ["🔊", "🎵", "🎉", "👏", "😂", "😱", "🔥", "✨", "💅", "👀", "💖", "🚨", "🥁", "🎺", "📣", "💥", "🐱", "🐶", "👑", "🪩", "🍾", "💸", "🫶", "⭐"];

    public static SoundItem New(string name, string mediaId, string originalFileName, int index, string? groupId = null) => new()
    {
        Name = name,
        MediaId = mediaId,
        OriginalFileName = originalFileName,
        Emoji = Emojis[index % Emojis.Length],
        Color = SoundboardGroups.Color(index),
        GroupId = groupId,
        Volume = 0.8,
    };
}
