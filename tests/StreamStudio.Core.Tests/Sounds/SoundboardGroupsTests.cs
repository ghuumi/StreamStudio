using StreamStudio.Core.Sounds;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Storage;

namespace StreamStudio.Core.Tests.Sounds;

public sealed class SoundboardGroupsTests
{
    [Fact]
    public void Names_are_required_unique_across_the_board_and_case_insensitive()
    {
        var studio = new InMemoryStudio(new StudioState { Soundboards = [new Soundboard { Id = "b" }] });
        var (root, problem) = SoundboardGroups.Create(studio, "b", " Greetings ");
        Assert.Null(problem);
        Assert.NotNull(root);
        Assert.Equal("Greetings", root.Name);

        var (child, childProblem) = SoundboardGroups.Create(studio, "b", "Tony Soprano", root.Id);
        Assert.Null(childProblem);
        Assert.NotNull(child);
        Assert.Equal(root.Id, child.ParentId);
        Assert.Equal(SoundboardGroups.GroupNameTaken, SoundboardGroups.Create(studio, "b", "  tOnY soPrAnO ", root.Id).Problem);
        Assert.Equal(SoundboardGroups.GroupNameTaken, SoundboardGroups.Create(studio, "b", "GREETINGS").Problem);
        Assert.Equal(SoundboardGroups.GroupNameRequired, SoundboardGroups.Create(studio, "b", " ").Problem);
        Assert.Equal(SoundboardGroups.GroupNotFound, SoundboardGroups.Create(studio, "b", "Missing", "gone").Problem);
        Assert.Equal(SoundboardGroups.BoardNotFound, SoundboardGroups.Create(studio, "gone", "New").Problem);
        Assert.Equal(2, studio.Current.Soundboards[0].Groups.Count);
    }

    [Fact]
    public void Rename_rechecks_board_wide_uniqueness_inside_the_update()
    {
        var state = new StudioState
        {
            Soundboards =
            [
                new Soundboard
                {
                    Id = "b",
                    Groups = [new SoundGroup { Id = "first", Name = "First" }, new SoundGroup { Id = "second", Name = "Second" }],
                },
            ],
        };
        var studio = new RacingStudio(state);

        Assert.Equal(SoundboardGroups.GroupNameTaken, SoundboardGroups.Rename(studio, "b", "first", " RACE "));
        Assert.Equal("First", studio.Current.Soundboards[0].Groups.Single(g => g.Id == "first").Name);
        Assert.Equal("RACE", studio.Current.Soundboards[0].Groups.Single(g => g.Id == "racer").Name);
        Assert.Null(SoundboardGroups.Rename(studio, "b", "first", " Updated "));
        Assert.Equal("Updated", studio.Current.Soundboards[0].Groups.Single(g => g.Id == "first").Name);
    }

    [Fact]
    public void Choices_are_in_folder_order_and_show_the_full_path_with_new_group_last()
    {
        var board = Board();
        var studio = new InMemoryStudio(new StudioState { Soundboards = [board] });
        using var picker = new SoundboardGroupPicker(studio, "b");

        Assert.Equal(["Unassigned", "Greetings", "Greetings / Tony Soprano", "Greetings / Tony Soprano / Sarcastic", "Other", "New group"], picker.Choices.Select(g => g.Name));
        Assert.Equal([0, 0, 1, 2, 0, 0], picker.Choices.Select(g => g.Depth));
        Assert.True(picker.Choices.Last().IsNew);
        Assert.Equal(["Greetings", "Other"], SoundboardGroups.Choices(board, "t").Select(g => g.Name));
        Assert.Equal(["Greetings", "Greetings / Tony Soprano", "Greetings / Tony Soprano / Sarcastic", "Other"], SoundboardGroups.Choices(board).Select(g => g.Name));
    }

    [Fact]
    public void Reordering_uses_siblings_and_the_saved_flat_list_not_the_visual_depth()
    {
        var board = Board();
        board.Groups.Add(new SoundGroup { Id = "last", Name = "Last" });

        Assert.True(SoundboardGroups.Move(board, "last", null, "g"));
        Assert.Equal(["last", "g", "o", "t", "s"], board.Groups.Select(g => g.Id));
        Assert.Equal(["last", "g", "o"], SoundboardGroups.Children(board, null).Select(g => g.Id));
        Assert.True(SoundboardGroups.MoveBy(board, "last", 1));
        Assert.Equal(["g", "last", "o"], SoundboardGroups.Children(board, null).Select(g => g.Id));
        Assert.False(SoundboardGroups.Move(board, "last", null, "o"));
        Assert.False(SoundboardGroups.MoveBy(board, "t", 1));
        Assert.False(SoundboardGroups.Move(board, "g", "s"));
        Assert.False(SoundboardGroups.Move(board, "g", "g"));
        Assert.False(SoundboardGroups.Move(board, "t", null, "s"));
        Assert.True(SoundboardGroups.Move(board, "t", "o"));
        Assert.Equal("o", board.Groups.Single(g => g.Id == "t").ParentId);
        Assert.Equal("t", board.Groups.Single(g => g.Id == "s").ParentId);
        Assert.False(SoundboardGroups.Move(board, "o", "s"));
    }

    [Fact]
    public void The_picker_follows_changes_and_clears_a_deleted_selection()
    {
        var studio = new InMemoryStudio(new StudioState { Soundboards = [Board()] });
        using var picker = new SoundboardGroupPicker(studio, "b", "t");
        var changes = 0;
        picker.Changed += (_, _) => changes++;

        var (group, problem) = picker.Create("New");
        Assert.Null(problem);
        Assert.NotNull(group);
        Assert.Equal(group.Id, picker.GroupId);
        Assert.Contains(picker.Choices, c => c.Id == group.Id);
        studio.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Groups.RemoveAll(g => g.Id == group.Id));

        Assert.Null(picker.GroupId);
        picker.GroupId = "missing";
        Assert.Null(picker.GroupId);
        Assert.True(changes >= 2);
    }

    [Fact]
    public void Malformed_parents_are_made_roots_and_never_hide_or_recurse_forever()
    {
        var board = new Soundboard
        {
            Id = "b",
            Groups =
            [
                new SoundGroup { Id = "a", ParentId = "b" },
                new SoundGroup { Id = "b", ParentId = "a" },
                new SoundGroup { Id = "c", ParentId = "missing" },
                new SoundGroup { Id = "d", ParentId = "d" },
            ],
        };

        SoundboardGroups.Normalize(board);

        Assert.Null(board.Groups[0].ParentId);
        Assert.Equal("a", board.Groups[1].ParentId);
        Assert.Null(board.Groups[2].ParentId);
        Assert.Null(board.Groups[3].ParentId);
        Assert.Equal(["a", "b", "c", "d"], SoundboardGroups.Ordered(board).Select(g => g.Group.Id));
    }

    [Theory]
    [InlineData(true, "missing")]
    [InlineData(false, "missing")]
    [InlineData(true, " ")]
    [InlineData(false, " ")]
    public void Missing_parent_is_repaired_without_detaching_valid_descendants(bool childFirst, string invalidParent)
    {
        var parent = new SoundGroup { Id = "parent", ParentId = invalidParent };
        var child = new SoundGroup { Id = "child", ParentId = "parent" };
        var grandchild = new SoundGroup { Id = "grandchild", ParentId = "child" };
        var orphan = new SoundGroup { Id = "orphan", ParentId = "missing" };
        var blank = new SoundGroup { Id = "blank", ParentId = " " };
        var board = new Soundboard { Groups = childFirst ? [grandchild, child, parent, orphan, blank] : [parent, child, grandchild, orphan, blank] };

        SoundboardGroups.Normalize(board);
        SoundboardGroups.Normalize(board);

        Assert.Null(parent.ParentId);
        Assert.Equal("parent", child.ParentId);
        Assert.Equal("child", grandchild.ParentId);
        Assert.Null(orphan.ParentId);
        Assert.Null(blank.ParentId);
        Assert.Equal(["parent", "child", "grandchild", "orphan", "blank"], SoundboardGroups.Ordered(board).Select(g => g.Group.Id));
        Assert.Equal([0, 1, 2, 0, 0], SoundboardGroups.Ordered(board).Select(g => g.Depth));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cycles_are_broken_at_a_cycle_member_without_losing_descendants_in_either_saved_order(bool descendantsFirst)
    {
        var a = new SoundGroup { Id = "a", ParentId = "c" };
        var b = new SoundGroup { Id = "b", ParentId = "a" };
        var c = new SoundGroup { Id = "c", ParentId = "b" };
        var child = new SoundGroup { Id = "child", ParentId = "b" };
        var grandchild = new SoundGroup { Id = "grandchild", ParentId = "child" };
        var self = new SoundGroup { Id = "self", ParentId = "self" };
        var selfChild = new SoundGroup { Id = "self-child", ParentId = "self" };
        var board = new Soundboard
        {
            Id = "b",
            Groups = descendantsFirst ? [grandchild, child, selfChild, a, b, c, self] : [a, b, c, self, child, grandchild, selfChild],
        };

        SoundboardGroups.Normalize(board);

        Assert.Null(a.ParentId);
        Assert.Equal("a", b.ParentId);
        Assert.Equal("b", c.ParentId);
        Assert.Equal("b", child.ParentId);
        Assert.Equal("child", grandchild.ParentId);
        Assert.Null(self.ParentId);
        Assert.Equal("self", selfChild.ParentId);
        var ordered = SoundboardGroups.Ordered(board).ToArray();
        Assert.Equal(descendantsFirst ? ["a", "b", "child", "grandchild", "c", "self", "self-child"] : ["a", "b", "c", "child", "grandchild", "self", "self-child"],
            ordered.Select(g => g.Group.Id));
        Assert.Equal(descendantsFirst ? [0, 1, 2, 3, 2, 0, 1] : [0, 1, 2, 2, 3, 0, 1], ordered.Select(g => g.Depth));
    }

    private static Soundboard Board() => new()
    {
        Id = "b",
        Groups =
        [
            new SoundGroup { Id = "g", Name = "Greetings" },
            new SoundGroup { Id = "o", Name = "Other" },
            new SoundGroup { Id = "t", Name = "Tony Soprano", ParentId = "g" },
            new SoundGroup { Id = "s", Name = "Sarcastic", ParentId = "t" },
        ],
    };

    private sealed class RacingStudio(StudioState initial) : IStudioService
    {
        private readonly InMemoryStudio _inner = new(initial);
        private bool _race = true;

        public StudioState Current => _inner.Current;
        public string? LoadWarning => null;
        public bool HasListeners => _inner.HasListeners;
        public event EventHandler<StudioChangedEventArgs>? Changed
        {
            add => _inner.Changed += value;
            remove => _inner.Changed -= value;
        }

        event EventHandler? StreamStudio.Core.Common.INotifyChanged.Changed
        {
            add => ((StreamStudio.Core.Common.INotifyChanged)_inner).Changed += value;
            remove => ((StreamStudio.Core.Common.INotifyChanged)_inner).Changed -= value;
        }

        public StudioState Update(string area, Action<StudioState> mutate) => Update(area, mutate, null);

        public StudioState Update(string area, Action<StudioState> mutate, string? description, string? mergeKey = null)
        {
            if (_race)
            {
                _race = false;
                _inner.Update(StudioAreas.Soundboards, state => state.Soundboards[0].Groups.Add(new SoundGroup { Id = "racer", Name = "RACE" }));
            }

            return _inner.Update(area, mutate, description, mergeKey);
        }

        StudioState IStateStore<StudioState>.Update(Action<StudioState> mutate) => Update(StudioAreas.All, mutate);

        public Task<bool> FlushAndConfirmAsync() => _inner.FlushAndConfirmAsync();
    }
}
