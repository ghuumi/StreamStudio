using System.Text;
using StreamStudio.Core.Presentation.Changes;

namespace StreamStudio.Core.Studio;

public sealed record SoundTagChoice(string Key, string Name, string GroupId);

public sealed record SoundTagGroupChoice(string Id, string Name, IReadOnlyList<SoundTagChoice> Tags);

/// <summary>Tag groups are global studio data; the tags themselves live on individual sounds.</summary>
public static class SoundTags
{
    public const int MaxNameLength = 60;
    public const string GroupNameRequired = "Enter a tag group name.";
    public const string GroupNameTaken = "A tag group with that name already exists. Choose another name.";
    public const string TagNameRequired = "Enter a tag name.";
    public const string GroupNotFound = "That tag group is no longer here. Choose another one.";
    public const string SoundNotFound = "That sound is no longer here.";

    public static string? GroupNameProblem(StudioState? state, string? name, string? exceptId = null)
    {
        if (state is null) return GroupNameRequired;
        var clean = CleanName(name);
        if (clean.Length == 0) return GroupNameRequired;
        if (clean.Length > MaxNameLength) return $"Use {MaxNameLength} characters or fewer.";
        return (state.SoundTagGroups ?? []).Any(g =>
            g is not null
            && g.Id != exceptId
            && string.Equals(CleanName(g.Name), clean, StringComparison.OrdinalIgnoreCase))
            ? GroupNameTaken
            : null;
    }

    public static string? TagNameProblem(StudioState? state, string? groupId, string? name)
    {
        var clean = CleanName(name);
        if (clean.Length == 0) return TagNameRequired;
        if (clean.Length > MaxNameLength) return $"Use {MaxNameLength} characters or fewer.";
        if (string.IsNullOrWhiteSpace(groupId) || state?.SoundTagGroups?.Any(g => g?.Id == groupId) != true)
            return GroupNotFound;
        return null;
    }

    public static (SoundTagGroup? Group, string? Problem) CreateGroup(IStudioService studio, string? name)
    {
        ArgumentNullException.ThrowIfNull(studio);
        var problem = GroupNameProblem(studio.Current, name);
        if (problem is not null) return (null, problem);

        SoundTagGroup? created = null;
        studio.Update(StudioAreas.Soundboards, state =>
        {
            state.SoundTagGroups ??= [];
            problem = GroupNameProblem(state, name);
            if (problem is not null) return;
            created = new SoundTagGroup { Name = CleanName(name) };
            state.SoundTagGroups.Add(created);
        }, HistoryWords.AddedSoundTagGroup);
        return (created, problem);
    }

    public static string? AddToSound(IStudioService studio, string soundId, string? groupId, string? name)
    {
        ArgumentNullException.ThrowIfNull(studio);
        var problem = TagNameProblem(studio.Current, groupId, name);
        var sound = FindSound(studio.Current, soundId);
        if (problem is not null) return problem;
        if (sound is null) return SoundNotFound;
        var key = Key(groupId, CleanName(name));
        if ((sound.Tags ?? []).Any(t => t is not null && Key(t) == key)) return null;

        studio.Update(StudioAreas.Soundboards, state =>
        {
            problem = TagNameProblem(state, groupId, name);
            var target = FindSound(state, soundId);
            if (problem is not null) return;
            if (target is null)
            {
                problem = SoundNotFound;
                return;
            }

            target.Tags ??= [];
            if (!target.Tags.Any(t => t is not null && Key(t) == key))
                target.Tags.Add(new SoundTag { Name = CleanName(name), GroupId = groupId! });
        }, HistoryWords.ChangedSoundTags);
        return problem;
    }

    public static void RemoveFromSound(IStudioService studio, string soundId, string tagKey)
    {
        ArgumentNullException.ThrowIfNull(studio);
        if (FindSound(studio.Current, soundId)?.Tags?.Any(t => t is not null && Key(t) == tagKey) != true) return;
        studio.Update(StudioAreas.Soundboards, state =>
        {
            var sound = FindSound(state, soundId);
            sound?.Tags?.RemoveAll(t => t is null || Key(t) == tagKey);
        }, HistoryWords.ChangedSoundTags);
    }

    public static string CleanName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var words = new StringBuilder(Math.Min(name.Length, MaxNameLength + 1));
        var pendingSpace = false;
        foreach (var c in name.Trim())
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                pendingSpace = words.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                words.Append(' ');
                pendingSpace = false;
            }

            words.Append(c);
        }

        return words.ToString();
    }

    public static string Key(SoundTag tag) => Key(tag.GroupId, tag.Name);

    public static string Key(string? groupId, string? name)
    {
        var value = (groupId ?? string.Empty).Trim() + "\n" + CleanName(name).ToUpperInvariant();
        return Convert.ToHexString(Encoding.UTF8.GetBytes(value));
    }

    public static IReadOnlyList<SoundTagGroupChoice> Choices(StudioState state, IEnumerable<SoundItem> sounds)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(sounds);
        var source = sounds.Where(static s => s is not null).ToArray();
        var choices = new List<SoundTagGroupChoice>();
        foreach (var group in state.SoundTagGroups ?? [])
        {
            if (group is null || string.IsNullOrWhiteSpace(group.Id)) continue;
            var tags = source
                .SelectMany(s => s.Tags ?? [])
                .Where(t => t is not null && t.GroupId == group.Id && CleanName(t.Name).Length > 0)
                .Select(t => new SoundTagChoice(Key(t), CleanName(t.Name), group.Id))
                .DistinctBy(t => t.Key, StringComparer.Ordinal)
                .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (tags.Length > 0)
                choices.Add(new(group.Id, CleanName(group.Name), tags));
        }
        return choices;
    }

    public static IReadOnlyList<SoundTagChoice> ChoicesForSound(StudioState state, SoundItem sound) =>
        (sound.Tags ?? [])
            .Where(t => t is not null && state.SoundTagGroups.Any(g => g?.Id == t.GroupId))
            .Select(t => new SoundTagChoice(Key(t), CleanName(t.Name), t.GroupId))
            .Where(t => t.Name.Length > 0)
            .DistinctBy(t => t.Key, StringComparer.Ordinal)
            .OrderBy(t => GroupName(state, t.GroupId), StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public static string GroupName(StudioState state, string groupId) =>
        CleanName(state.SoundTagGroups.FirstOrDefault(g => g?.Id == groupId)?.Name) is { Length: > 0 } name ? name : "Tag group";

    public static IReadOnlyList<SoundItem> Filter(IEnumerable<SoundItem> sounds, IEnumerable<string>? selectedKeys)
    {
        ArgumentNullException.ThrowIfNull(sounds);
        var source = sounds.Where(static s => s is not null).ToArray();
        var available = source.SelectMany(s => s.Tags ?? []).Where(static t => t is not null).Select(Key).ToHashSet(StringComparer.Ordinal);
        var selected = (selectedKeys ?? []).Where(available.Contains).ToHashSet(StringComparer.Ordinal);
        return selected.Count == 0
            ? source
            : source.Where(s => (s.Tags ?? []).Any(t => t is not null && selected.Contains(Key(t)))).ToArray();
    }

    public static bool HasFilter(IEnumerable<SoundItem> sounds, IEnumerable<string>? selectedKeys)
    {
        var source = sounds.Where(static s => s is not null).ToArray();
        var available = source.SelectMany(s => s.Tags ?? []).Where(static t => t is not null).Select(Key).ToHashSet(StringComparer.Ordinal);
        return (selectedKeys ?? []).Any(available.Contains);
    }

    public static HashSet<string> GroupsWithSounds(Soundboard board, IEnumerable<SoundItem> sounds)
    {
        var groups = board.Groups.ToDictionary(g => g.Id, StringComparer.Ordinal);
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sound in sounds)
        {
            var id = sound.GroupId;
            while (id is not null && groups.TryGetValue(id, out var group) && result.Add(id))
                id = group.ParentId;
        }

        return result;
    }

    public static void Normalize(StudioState state)
    {
        state.SoundTagGroups ??= [];
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = state.SoundTagGroups.Count - 1; i >= 0; i--)
        {
            var group = state.SoundTagGroups[i];
            if (group is null)
            {
                state.SoundTagGroups.RemoveAt(i);
                continue;
            }

            var id = group.Id;
            if (string.IsNullOrWhiteSpace(id) || !ids.Add(id))
            {
                do id = StudioIds.New(); while (!ids.Add(id));
                group.Id = id;
            }

            var name = CleanName(group.Name);
            if (name.Length == 0) name = "Tag group";
            if (name.Length > MaxNameLength) name = name[..MaxNameLength].TrimEnd();
            if (!names.Add(name))
            {
                var number = 2;
                var baseName = name;
                do
                {
                    var suffix = $" {number++}";
                    var length = Math.Max(1, MaxNameLength - suffix.Length);
                    name = baseName[..Math.Min(baseName.Length, length)].TrimEnd() + suffix;
                }
                while (!names.Add(name));
            }
            group.Name = name;
        }

        var groupIds = state.SoundTagGroups.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var sound in state.Soundboards.SelectMany(b => b.Sounds ?? []))
        {
            sound.Tags ??= [];
            var cleaned = new List<SoundTag>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var tag in sound.Tags.OfType<SoundTag>())
            {
                var name = CleanName(tag.Name);
                if (name.Length == 0 || name.Length > MaxNameLength || !groupIds.Contains(tag.GroupId)) continue;
                var next = new SoundTag { Name = name, GroupId = tag.GroupId };
                if (keys.Add(Key(next))) cleaned.Add(next);
            }
            sound.Tags = cleaned;
        }
    }

    private static SoundItem? FindSound(StudioState state, string soundId) =>
        string.IsNullOrWhiteSpace(soundId)
            ? null
            : state.Soundboards.SelectMany(b => b.Sounds ?? []).FirstOrDefault(s => s is not null && s.Id == soundId);
}
