using StreamStudio.Core.Presentation.Changes;

namespace StreamStudio.Core.Studio;

/// <summary>One group in a picker. The name includes its parents; the new choice is always last.</summary>
public sealed record SoundboardGroupChoice(string? Id, string Name, int Depth = 0, bool IsNew = false);

/// <summary>The flat group list is the saved order; a parent id gives it a folder hierarchy.</summary>
public static class SoundboardGroups
{
    public const int MaxNameLength = 120;
    public const string NewGroupId = "!new-group";
    public const string NewGroupLabel = "New group";
    public const string UnassignedLabel = "Unassigned";
    public const string GroupNameRequired = "Enter a group name.";
    public const string GroupNameTaken = "A group with that name already exists. Choose another name.";
    public const string GroupNotFound = "That group is no longer here. Choose another group.";
    public const string BoardNotFound = "That soundboard is no longer here.";

    private static readonly string[] Palette = ["#7C3AED", "#DB2777", "#2563EB", "#059669", "#EA580C", "#DC2626", "#0891B2", "#9333EA"];

    public static string Color(int index) => Palette[index % Palette.Length];

    public static IEnumerable<SoundGroup> Children(Soundboard board, string? parentId) =>
        board.Groups.Where(g => g.ParentId == parentId);

    /// <summary>Groups in display order, with their depth, including a safe root for any broken hierarchy.</summary>
    public static IEnumerable<(SoundGroup Group, int Depth)> Ordered(Soundboard board)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var ids = board.Groups.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var root in board.Groups.Where(g => g.ParentId is null || !ids.Contains(g.ParentId)))
            foreach (var item in Walk(root, 0)) yield return item;

        // A saved cycle is never allowed to hide groups or recurse forever.
        foreach (var remaining in board.Groups)
            if (!visited.Contains(remaining.Id))
                foreach (var item in Walk(remaining, 0)) yield return item;

        IEnumerable<(SoundGroup Group, int Depth)> Walk(SoundGroup group, int depth)
        {
            if (!visited.Add(group.Id)) yield break;
            yield return (group, depth);
            foreach (var child in Children(board, group.Id))
                foreach (var item in Walk(child, depth + 1)) yield return item;
        }
    }

    public static string Label(Soundboard board, string groupId)
    {
        var byId = board.Groups.ToDictionary(g => g.Id, StringComparer.Ordinal);
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var id = groupId;
        while (seen.Add(id) && byId.TryGetValue(id, out var group))
        {
            names.Add(group.Name);
            if (group.ParentId is null) break;
            id = group.ParentId;
        }

        names.Reverse();
        return string.Join(" / ", names);
    }

    public static IReadOnlyList<SoundboardGroupChoice> Choices(Soundboard board, string? excludedId = null) =>
        Ordered(board).Where(item => excludedId is null || !IsWithin(board, item.Group.Id, excludedId))
            .Select(item => new SoundboardGroupChoice(item.Group.Id, Label(board, item.Group.Id), item.Depth)).ToArray();

    /// <summary>Whether a group is the candidate itself or is inside it, however far down.</summary>
    public static bool IsWithin(Soundboard board, string groupId, string ancestorId)
    {
        var groups = board.Groups.ToDictionary(g => g.Id, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var id = groupId;
        while (seen.Add(id) && groups.TryGetValue(id, out var group))
        {
            if (id == ancestorId) return true;
            if (group.ParentId is null) return false;
            id = group.ParentId;
        }

        return false;
    }

    public static string? NameProblem(Soundboard? board, string? name, string? exceptId = null)
    {
        if (board is null) return BoardNotFound;
        if (string.IsNullOrWhiteSpace(name)) return GroupNameRequired;
        var clean = name.Trim();
        if (clean.Length > MaxNameLength) return $"Use {MaxNameLength} characters or fewer.";
        return board.Groups.Any(g => g.Id != exceptId && string.Equals(g.Name.Trim(), clean, StringComparison.OrdinalIgnoreCase))
            ? GroupNameTaken : null;
    }

    public static (SoundGroup? Group, string? Problem) Create(IStudioService studio, string boardId, string? name, string? parentId = null)
    {
        ArgumentNullException.ThrowIfNull(studio);
        var board = studio.Current.Soundboards.FirstOrDefault(b => b.Id == boardId);
        var problem = NameProblem(board, name) ?? (parentId is not null && board?.Groups.Any(g => g.Id == parentId) != true ? GroupNotFound : null);
        if (problem is not null) return (null, problem);

        SoundGroup? created = null;
        studio.Update(StudioAreas.Soundboards, state =>
        {
            var target = state.Soundboards.FirstOrDefault(b => b.Id == boardId);
            problem = NameProblem(target, name) ?? (parentId is not null && target?.Groups.Any(g => g.Id == parentId) != true ? GroupNotFound : null);
            if (problem is not null || target is null) return;
            created = new SoundGroup { Name = name!.Trim(), ParentId = parentId, Color = Color(target.Groups.Count) };
            target.Groups.Add(created);
        }, parentId is null ? HistoryWords.AddedGroup : HistoryWords.AddedSubgroup);
        return (created, problem);
    }

    public static string? Rename(IStudioService studio, string boardId, string groupId, string? name)
    {
        ArgumentNullException.ThrowIfNull(studio);
        var problem = NameProblem(studio.Current.Soundboards.FirstOrDefault(b => b.Id == boardId), name, groupId);
        if (problem is not null) return problem;

        studio.Update(StudioAreas.Soundboards, state =>
        {
            var board = state.Soundboards.FirstOrDefault(b => b.Id == boardId);
            problem = NameProblem(board, name, groupId)
                ?? (board?.Groups.Any(g => g.Id == groupId) == true ? null : GroupNotFound);
            if (problem is null)
                board!.Groups.First(g => g.Id == groupId).Name = name!.Trim();
        }, HistoryWords.RenamedGroup, $"group:{groupId}:name");
        return problem;
    }

    public static bool CanMove(Soundboard board, string groupId, string? parentId, string? beforeId = null)
    {
        var group = board.Groups.FirstOrDefault(g => g.Id == groupId);
        return group is not null
            && (parentId is null || board.Groups.Any(g => g.Id == parentId))
            && (parentId is null || !IsWithin(board, parentId, groupId))
            && (beforeId is null || beforeId != groupId && board.Groups.Any(g => g.Id == beforeId && g.ParentId == parentId));
    }

    public static bool WouldMove(Soundboard board, string groupId, string? parentId, string? beforeId = null)
    {
        if (!CanMove(board, groupId, parentId, beforeId)) return false;
        var group = board.Groups.First(g => g.Id == groupId);
        if (group.ParentId != parentId) return true;
        var now = Children(board, parentId).Select(g => g.Id).ToArray();
        var after = now.Where(id => id != groupId).ToList();
        var index = beforeId is null ? -1 : after.IndexOf(beforeId);
        after.Insert(index < 0 ? after.Count : index, groupId);
        return !now.SequenceEqual(after);
    }

    public static bool Move(Soundboard board, string groupId, string? parentId, string? beforeId = null)
    {
        if (!WouldMove(board, groupId, parentId, beforeId)) return false;
        var group = board.Groups.First(g => g.Id == groupId);
        board.Groups.Remove(group);
        var index = beforeId is null ? -1 : board.Groups.FindIndex(g => g.Id == beforeId);
        if (index < 0)
        {
            var last = board.Groups.FindLastIndex(g => g.ParentId == parentId);
            index = last >= 0 ? last + 1 : parentId is null ? board.Groups.Count : board.Groups.FindIndex(g => g.Id == parentId) + 1;
        }

        group.ParentId = parentId;
        board.Groups.Insert(index, group);
        return true;
    }

    public static bool CanMoveBy(Soundboard board, string groupId, int delta)
    {
        var group = board.Groups.FirstOrDefault(g => g.Id == groupId);
        if (group is null) return false;
        var siblings = Children(board, group.ParentId).ToList();
        var index = siblings.FindIndex(g => g.Id == groupId) + delta;
        return index >= 0 && index < siblings.Count;
    }

    public static bool MoveBy(Soundboard board, string groupId, int delta)
    {
        if (!CanMoveBy(board, groupId, delta)) return false;
        var group = board.Groups.First(g => g.Id == groupId);
        var siblings = Children(board, group.ParentId).ToList();
        var index = siblings.FindIndex(g => g.Id == groupId);
        var target = index + delta;
        if (delta < 0) return Move(board, groupId, group.ParentId, siblings[target].Id);
        return Move(board, groupId, group.ParentId, target + 1 < siblings.Count ? siblings[target + 1].Id : null);
    }

    public static void Normalize(Soundboard board)
    {
        var groups = board.Groups.ToDictionary(g => g.Id, StringComparer.Ordinal);
        foreach (var group in board.Groups)
            if (string.IsNullOrWhiteSpace(group.ParentId) || !groups.ContainsKey(group.ParentId))
                group.ParentId = null;

        foreach (var group in board.Groups)
        {
            if (group.ParentId is null) continue;
            var seen = new HashSet<string>(StringComparer.Ordinal) { group.Id };
            var parent = group.ParentId;
            while (parent is not null && groups.TryGetValue(parent, out var next))
            {
                if (!seen.Add(parent))
                {
                    // A descendant can reach a cycle, but only a member may lose its own parent.
                    if (parent == group.Id) group.ParentId = null;
                    break;
                }
                parent = next.ParentId;
            }
        }
    }
}
