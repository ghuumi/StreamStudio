using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Storage;

namespace StreamStudio.Core.Tests.Sounds;

public sealed class SoundTagsTests
{
    [Fact]
    public void Tag_groups_are_shared_but_tags_are_stored_on_each_sound()
    {
        var state = new StudioState
        {
            Soundboards =
            [
                new Soundboard { Id = "one", Sounds = [new SoundItem { Id = "air" }] },
                new Soundboard { Id = "two", Sounds = [new SoundItem { Id = "laugh" }] },
            ],
        };
        var studio = new InMemoryStudio(state);

        var (group, problem) = SoundTags.CreateGroup(studio, " Mood ");
        Assert.Null(problem);
        Assert.NotNull(group);
        Assert.Same(group, studio.Current.SoundTagGroups.Single());
        Assert.Equal(SoundTags.GroupNameTaken, SoundTags.CreateGroup(studio, "mOOD").Problem);
        Assert.Null(SoundTags.AddToSound(studio, "air", group.Id, " Funny "));
        Assert.Null(SoundTags.AddToSound(studio, "laugh", group.Id, "Funny"));

        Assert.Equal(["Funny"], studio.Current.Soundboards[0].Sounds[0].Tags.Select(t => t.Name));
        Assert.Equal(["Funny"], studio.Current.Soundboards[1].Sounds[0].Tags.Select(t => t.Name));
        Assert.Equal(group.Id, studio.Current.Soundboards.SelectMany(b => b.Sounds).SelectMany(s => s.Tags).First().GroupId);
        Assert.Equal("Funny", StudioJson.DeepClone(studio.Current).Soundboards[0].Sounds[0].Tags[0].Name);
    }

    [Fact]
    public void Choices_are_grouped_and_any_selected_tag_matches_a_sound()
    {
        var mood = new SoundTagGroup { Id = "mood", Name = "Mood" };
        var moment = new SoundTagGroup { Id = "moment", Name = "Moment" };
        var air = new SoundItem
        {
            Id = "air",
            Tags = [new SoundTag { GroupId = "mood", Name = "Funny" }, new SoundTag { GroupId = "moment", Name = "Raid" }],
        };
        var clap = new SoundItem { Id = "clap", Tags = [new SoundTag { GroupId = "mood", Name = "Happy" }] };
        var plain = new SoundItem { Id = "plain" };
        var state = new StudioState { SoundTagGroups = [mood, moment] };

        var choices = SoundTags.Choices(state, [clap, plain, air]);

        Assert.Equal(["Mood", "Moment"], choices.Select(g => g.Name));
        Assert.Equal(["Funny", "Happy"], choices[0].Tags.Select(t => t.Name));
        Assert.Equal(["Raid"], choices[1].Tags.Select(t => t.Name));
        Assert.Equal(["air", "clap"], SoundTags.Filter([air, clap, plain], [choices[0].Tags[1].Key, choices[1].Tags[0].Key]).Select(s => s.Id));
        Assert.Equal(["air", "clap", "plain"], SoundTags.Filter([air, clap, plain], ["gone"]).Select(s => s.Id));
        Assert.True(SoundTags.HasFilter([air, clap, plain], [choices[1].Tags[0].Key]));
        Assert.False(SoundTags.HasFilter([air, clap, plain], ["gone"]));
    }

    [Fact]
    public void Groups_with_sounds_include_ancestors_and_handle_cycles_and_missing_groups()
    {
        var board = new Soundboard
        {
            Groups =
            [
                new SoundGroup { Id = "parent" },
                new SoundGroup { Id = "child", ParentId = "parent" },
                new SoundGroup { Id = "cycle1", ParentId = "cycle2" },
                new SoundGroup { Id = "cycle2", ParentId = "cycle1" },
                new SoundGroup { Id = "empty" },
            ],
        };
        var sounds = new[]
        {
            new SoundItem { GroupId = "child" },
            new SoundItem { GroupId = "cycle1" },
            new SoundItem { GroupId = "missing" },
            new SoundItem(),
        };

        var groups = SoundTags.GroupsWithSounds(board, sounds);

        Assert.True(groups.SetEquals(["parent", "child", "cycle1", "cycle2"]));
    }

    [Fact]
    public void Adding_and_removing_a_tag_is_undoable_and_duplicate_tags_are_one_change()
    {
        var group = new SoundTagGroup { Id = "mood", Name = "Mood" };
        var studio = new InMemoryStudio(new StudioState
        {
            SoundTagGroups = [group],
            Soundboards = [new Soundboard { Id = "board", Sounds = [new SoundItem { Id = "sound" }] }],
        });

        Assert.Null(SoundTags.AddToSound(studio, "sound", "mood", "Funny"));
        Assert.Null(SoundTags.AddToSound(studio, "sound", "mood", " funny "));
        Assert.Single(studio.Current.Soundboards[0].Sounds[0].Tags);
        Assert.Single(studio.Descriptions);

        var key = SoundTags.Key(studio.Current.Soundboards[0].Sounds[0].Tags[0]);
        SoundTags.RemoveFromSound(studio, "sound", key);

        Assert.Empty(studio.Current.Soundboards[0].Sounds[0].Tags);
        Assert.Equal([HistoryWords.ChangedSoundTags, HistoryWords.ChangedSoundTags], studio.Descriptions);
    }

    [Fact]
    public void Normalizing_repairs_names_ids_and_dangling_tags()
    {
        var state = new StudioState
        {
            SoundTagGroups =
            [
                new SoundTagGroup { Id = "same", Name = " Mood " },
                new SoundTagGroup { Id = "same", Name = "Mood" },
            ],
            Soundboards =
            [
                new Soundboard
                {
                    Sounds =
                    [
                        new SoundItem
                        {
                            Tags =
                            [
                                new SoundTag { GroupId = "same", Name = " Funny " },
                                new SoundTag { GroupId = "same", Name = "funny" },
                                new SoundTag { GroupId = "missing", Name = "Lost" },
                                new SoundTag { GroupId = "same", Name = " " },
                            ],
                        },
                    ],
                },
            ],
        };

        StudioService.Normalize(state);

        Assert.Equal(2, state.SoundTagGroups.Select(g => g.Id).Distinct().Count());
        Assert.Equal(["Mood", "Mood 2"], state.SoundTagGroups.Select(g => g.Name).Order());
        var tag = Assert.Single(state.Soundboards[0].Sounds[0].Tags);
        Assert.Equal(("Funny", "same"), (tag.Name, tag.GroupId));
    }
}
