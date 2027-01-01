using System.Globalization;
using StreamStudio.Core.Hotkeys;
using StreamStudio.Core.Presentation.Sounds;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Tests.Presentation.Sounds;

/// <summary>
/// What the pop-out soundboard shows (0.10.0): her boards to switch between, the board's sounds with their names, colours
/// and keys as on the Soundboard page, whether her sound keys work right now, and the Test keys button. Everything is plain
/// text, and two views are only different when something she can see changed, so the window only redraws then.
/// </summary>
public sealed class SoundboardWindowPresenterTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-10-23T19:30:00-07:00", CultureInfo.InvariantCulture);

    [Fact]
    public void Groups_supply_their_sounds_colour_and_unassigned_sounds_keep_their_own()
    {
        var state = HerBoards();
        var board = state.Soundboards[0];
        board.Groups.Add(new SoundGroup { Id = "g", Name = "Funny", Color = "#123456" });
        board.Sounds[0].GroupId = "g";
        var view = SoundboardWindowPresenter.View(state, "b1", SoundKeysState.Off, Now);

        Assert.Equal(new SoundGroupView("g", "Funny", "#123456"), Assert.Single(view.Groups));
        Assert.Equal(("g", "#123456"), (view.Sounds[0].GroupId, view.Sounds[0].Color));
        Assert.Null(view.Sounds[1].GroupId);
        Assert.Equal("#F59E0B", view.Sounds[1].Color);

        board.Groups[0].Color = "#AA0000";
        Assert.NotEqual(view, SoundboardWindowPresenter.View(state, "b1", SoundKeysState.Off, Now));
        board.Groups.Clear();
        var removed = SoundboardWindowPresenter.View(state, "b1", SoundKeysState.Off, Now);
        Assert.Null(removed.Sounds[0].GroupId);
        Assert.Equal("#7C3AED", removed.Sounds[0].Color);
    }

    [Fact]
    public void Tag_filtering_keeps_only_matching_sounds_and_their_group_path()
    {
        var state = HerBoards();
        var board = state.Soundboards[0];
        state.SoundTagGroups =
        [
            new SoundTagGroup { Id = "mood", Name = "Mood" },
            new SoundTagGroup { Id = "moment", Name = "Moment" },
        ];
        board.Groups =
        [
            new SoundGroup { Id = "parent", Name = "Greetings" },
            new SoundGroup { Id = "child", Name = "Inside", ParentId = "parent" },
            new SoundGroup { Id = "other", Name = "Other" },
        ];
        board.Sounds[0].GroupId = "parent";
        board.Sounds[0].Tags = [new SoundTag { GroupId = "mood", Name = "Funny" }];
        board.Sounds[1].GroupId = "child";
        board.Sounds[1].Tags = [new SoundTag { GroupId = "moment", Name = "Raid" }];
        board.Sounds[2].GroupId = "other";

        var raid = SoundTags.Key("moment", "Raid");
        var view = SoundboardWindowPresenter.View(state, board.Id, SoundKeysState.Off, Now, selectedTagKeys: [raid]);

        Assert.Equal(["parent", "child"], view.Groups.Select(g => g.Id));
        Assert.Equal(["s2"], view.Sounds.Select(s => s.Id));
        Assert.Equal("Raid", Assert.Single(view.Sounds).TagLabel);
        Assert.Equal(["Mood", "Moment"], view.TagGroups.Select(g => g.Name));
        Assert.Equal(["Funny", "Raid"], view.Tags.Select(t => t.Name));
        Assert.Equal([raid], view.SelectedTagKeys);
        Assert.Null(view.Empty);
    }

    [Fact]
    public void Recording_opens_the_sound_recorder_and_only_redraws_for_visible_state()
    {
        var idle = SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now);
        var open = SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now, true);

        Assert.Equal(new SoundboardRecordingView("Record sound", "Record a sound", null, false, false, false), idle.Recording);
        Assert.Equal(new SoundboardRecordingView("Record sound", "The sound recorder is open. Bring it to the front.", null, true, false, false), open.Recording);
        Assert.NotEqual(idle, open);
        Assert.Equal(open, SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now, true));
    }

    [Fact]
    public void Video_recording_has_its_own_clock_status_and_control()
    {
        var idle = SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now);
        var starting = SoundboardWindowPresenter.VideoRecordingView(new(Phase: StreamRecordingPhase.Starting));
        var recording = SoundboardWindowPresenter.VideoRecordingView(new(Phase: StreamRecordingPhase.Recording, Elapsed: TimeSpan.FromSeconds(75)));
        var paused = SoundboardWindowPresenter.VideoRecordingView(new(Phase: StreamRecordingPhase.Recording, Paused: true, Elapsed: TimeSpan.FromSeconds(75), Problem: "Check the engine"));
        var saving = SoundboardWindowPresenter.VideoRecordingView(new(Phase: StreamRecordingPhase.Finishing));
        var failed = SoundboardWindowPresenter.VideoRecordingView(new(Phase: StreamRecordingPhase.Failed, Problem: "No space"));
        var saved = SoundboardWindowPresenter.VideoRecordingView(new(FilePath: "video.mp4", Elapsed: TimeSpan.FromSeconds(75)));

        Assert.Equal(new SoundboardRecordingView("Record video", "Start video recording", null, false, false, false), idle.VideoRecording);
        Assert.Equal(new SoundboardRecordingView("Starting…", "Starting video recording", "Starting your recording…", true, true, false), starting);
        Assert.Equal(new SoundboardRecordingView("Stop 1:15", "Stop video recording", "Recording · 1:15", true, false, false), recording);
        Assert.Equal(new SoundboardRecordingView("Stop 1:15", "Stop video recording", "Paused · 1:15 · Check the engine", true, false, true), paused);
        Assert.Equal(new SoundboardRecordingView("Saving…", "Saving video recording", "Saving your video…", true, true, false), saving);
        Assert.Equal(new SoundboardRecordingView("Try again", "Try starting video recording again", "No space", false, false, true), failed);
        Assert.Equal(new SoundboardRecordingView("Record video", "Start video recording", "Video saved · 1:15", false, false, false), saved);

        var soundOpen = SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now, true);
        var videoActive = SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now, true, new(Phase: StreamRecordingPhase.Recording));
        Assert.Equal(soundOpen.Recording, videoActive.Recording);
        Assert.NotEqual(soundOpen, videoActive);
        Assert.Equal(videoActive, SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now, true, new(Phase: StreamRecordingPhase.Recording)));
    }

    [Fact]
    public void Nested_groups_keep_their_parents_and_order_in_the_window_view()
    {
        var state = HerBoards();
        var board = state.Soundboards[0];
        board.Groups.Add(new SoundGroup { Id = "g", Name = "Greetings" });
        board.Groups.Add(new SoundGroup { Id = "t", Name = "Tony Soprano", ParentId = "g" });
        board.Groups.Add(new SoundGroup { Id = "s", Name = "Sarcastic", ParentId = "t" });

        var view = SoundboardWindowPresenter.View(state, "b1", SoundKeysState.Off, Now);

        Assert.Equal(["g", "t", "s"], view.Groups.Select(g => g.Id));
        Assert.Equal([null, "g", "t"], view.Groups.Select(g => g.ParentId));
        board.Groups.Reverse();
        Assert.NotEqual(view, SoundboardWindowPresenter.View(state, "b1", SoundKeysState.Off, Now));
    }

    [Fact]
    public void It_shows_the_board_she_picked_with_its_sounds_and_her_other_boards_to_switch_to()
    {
        var view = SoundboardWindowPresenter.View(HerBoards(), "b2", SoundKeysState.Off, Now);

        Assert.Equal([new SoundboardTabView("b1", "Soundboard", false), new SoundboardTabView("b2", "Raid", true), new SoundboardTabView("b3", "Empty", false)], view.Boards.ToArray());
        Assert.Equal("b2", view.BoardId);
        Assert.Equal(
            [
                new SoundButtonView("s4", "Drum roll", "🥁", "#22C55E", "Ctrl + Alt + 4"),
                new SoundButtonView("s5", "Sad trombone", SoundboardWindowPresenter.DefaultEmoji, SoundboardWindowPresenter.DefaultColor, "Not set"),
            ],
            view.Sounds.ToArray());
        Assert.Null(view.Empty);
    }

    [Fact]
    public void Without_a_board_picked_it_shows_the_first()
    {
        var view = SoundboardWindowPresenter.View(HerBoards(), null, SoundKeysState.Off, Now);

        Assert.Equal("b1", view.BoardId);
        Assert.Equal(["s1", "s2", "s3"], view.Sounds.Select(s => s.Id).ToArray());
        Assert.True(view.Boards[0].Selected);
    }

    [Fact]
    public void When_the_board_she_picked_has_been_deleted_it_shows_the_first()
    {
        var view = SoundboardWindowPresenter.View(HerBoards(), "deleted-board", SoundKeysState.Off, Now);

        Assert.Equal("b1", view.BoardId);
        Assert.Equal([true, false, false], view.Boards.Select(b => b.Selected).ToArray());
        Assert.Equal("b1", SoundboardWindowPresenter.PickBoard(HerBoards(), "deleted-board")!.Id);
        Assert.Equal("b3", SoundboardWindowPresenter.PickBoard(HerBoards(), "b3")!.Id);
    }

    [Fact]
    public void Without_any_boards_it_says_where_to_make_one()
    {
        var view = SoundboardWindowPresenter.View(new StudioState(), "b1", SoundKeysState.Off, Now);

        Assert.Empty(view.Boards);
        Assert.Null(view.BoardId);
        Assert.Empty(view.Sounds);
        Assert.Equal("You don't have a soundboard yet. Make one on the Soundboard page in Stream Studio.", view.Empty);
        Assert.Equal("No sound keys yet", view.KeysStatus);
        Assert.False(view.ShowsTest);
        Assert.Null(SoundboardWindowPresenter.PickBoard(new StudioState(), null));
    }

    [Fact]
    public void A_board_without_sounds_says_where_to_add_them()
    {
        var view = SoundboardWindowPresenter.View(HerBoards(), "b3", SoundKeysState.Off, Now);

        Assert.Equal("b3", view.BoardId);
        Assert.Empty(view.Sounds);
        Assert.Equal("No sounds on this board yet. Add them on the Soundboard page in Stream Studio.", view.Empty);
    }

    [Fact]
    public void Her_three_empty_boards_today_show_the_first_one_and_no_test_button()
    {
        var state = new StudioState
        {
            Soundboards = { new Soundboard { Id = "a", Name = "My sounds" }, new Soundboard { Id = "b", Name = "Raid" }, new Soundboard { Id = "c", Name = "Funny" } },
        };

        var view = SoundboardWindowPresenter.View(state, null, SoundKeysState.Off, Now);

        Assert.Equal("a", view.BoardId);
        Assert.Equal(SoundboardWindowPresenter.NoSounds, view.Empty);
        Assert.Equal("No sound keys yet", view.KeysStatus);
        Assert.False(view.ShowsTest);
    }

    [Fact]
    public void It_says_whether_her_sound_keys_work_right_now_and_offers_the_test()
    {
        var off = SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now);
        var testing = SoundboardWindowPresenter.View(HerBoards(), "b1", new SoundKeysState(false, null, Now + TimeSpan.FromMinutes(5)), Now);
        var live = SoundboardWindowPresenter.View(HerBoards(), "b1", new SoundKeysState(true, null, null), Now);

        Assert.Equal(("Sound keys: off until you go live", true, "Test keys", false), (off.KeysStatus, off.ShowsTest, off.TestLabel, off.Testing));
        Assert.Equal(("Testing sound keys: 5:00 left", true, "Stop test", true), (testing.KeysStatus, testing.ShowsTest, testing.TestLabel, testing.Testing));
        Assert.Equal(("Sound keys: on (you're live)", false), (live.KeysStatus, live.ShowsTest));
    }

    [Fact]
    public void Keys_on_any_board_count_even_when_the_board_showing_has_none()
    {
        var view = SoundboardWindowPresenter.View(HerBoards(), "b3", SoundKeysState.Off, Now);

        Assert.True(view.ShowsTest);
        Assert.Equal("Sound keys: off until you go live", view.KeysStatus);
    }

    [Fact]
    public void The_same_window_makes_an_equal_view_so_nothing_is_redrawn()
    {
        var first = SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now);
        var again = SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now + TimeSpan.FromMinutes(30));

        // Things the window doesn't show (a sound's volume or file, On stream) don't change it either.
        var state = HerBoards();
        state.Soundboards[0].Sounds[0].Volume = 0.2;
        state.Soundboards[0].Sounds[0].MediaId = "other.mp3";
        state.SoundsOnStream = false;
        var unseen = SoundboardWindowPresenter.View(state, "b1", SoundKeysState.Off, Now);

        Assert.Equal(first, again);
        Assert.True(first == again);
        Assert.Equal(first.GetHashCode(), again.GetHashCode());
        Assert.Equal(first, unseen);
        Assert.Equal(first.GetHashCode(), unseen.GetHashCode());
    }

    [Fact]
    public void Anything_she_can_see_changing_makes_a_different_view()
    {
        var first = SoundboardWindowPresenter.View(HerBoards(), "b1", SoundKeysState.Off, Now);

        var renamed = HerBoards();
        renamed.Soundboards[0].Sounds[1].Name = "Clapping";
        var recoloured = HerBoards();
        recoloured.Soundboards[0].Sounds[1].Color = "#FF0000";
        var newKey = HerBoards();
        newKey.Soundboards[0].Sounds[1].Hotkey = "Ctrl+Alt+Digit2";
        var boardRenamed = HerBoards();
        boardRenamed.Soundboards[2].Name = "Funny";
        var testEndsAt = Now + TimeSpan.FromMinutes(10);

        Assert.NotEqual(first, SoundboardWindowPresenter.View(renamed, "b1", SoundKeysState.Off, Now));
        Assert.NotEqual(first, SoundboardWindowPresenter.View(recoloured, "b1", SoundKeysState.Off, Now));
        Assert.NotEqual(first, SoundboardWindowPresenter.View(newKey, "b1", SoundKeysState.Off, Now));
        Assert.NotEqual(first, SoundboardWindowPresenter.View(boardRenamed, "b1", SoundKeysState.Off, Now));
        Assert.NotEqual(first, SoundboardWindowPresenter.View(HerBoards(), "b2", SoundKeysState.Off, Now));
        Assert.NotEqual(first, SoundboardWindowPresenter.View(HerBoards(), "b1", new SoundKeysState(true, null, null), Now));

        // While she tests, it changes once a second for the countdown, and not in between.
        var testing = SoundboardWindowPresenter.View(HerBoards(), "b1", new SoundKeysState(false, null, testEndsAt), Now);
        Assert.Equal(testing, SoundboardWindowPresenter.View(HerBoards(), "b1", new SoundKeysState(false, null, testEndsAt), Now + TimeSpan.FromMilliseconds(400)));
        Assert.NotEqual(testing, SoundboardWindowPresenter.View(HerBoards(), "b1", new SoundKeysState(false, null, testEndsAt), Now + TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void Names_show_as_plain_text_on_one_line()
    {
        var state = new StudioState
        {
            Soundboards =
            {
                new Soundboard
                {
                    Id = "b1",
                    Name = "<b>Main</b>\r\nboard",
                    Sounds = { new SoundItem { Id = "s1", Name = "  <script>alert(1)</script>\n\tAir   horn  " } },
                },
            },
        };

        var view = SoundboardWindowPresenter.View(state, null, SoundKeysState.Off, Now);

        Assert.Equal("<b>Main</b> board", view.Boards[0].Name);
        Assert.Equal("<script>alert(1)</script> Air horn", view.Sounds[0].Name);
    }

    [Theory]
    [InlineData(null, "Sound")]
    [InlineData("", "Sound")]
    [InlineData("   ", "Sound")]
    [InlineData("\u0001\u0002", "Sound")]
    [InlineData("Air horn", "Air horn")]
    [InlineData("  Air \r\n horn ", "Air horn")]
    public void A_name_is_tidied_and_an_empty_one_falls_back(string? name, string expected)
    {
        Assert.Equal(expected, SoundboardWindowPresenter.Plain(name, "Sound"));
    }

    [Fact]
    public void Long_names_are_cut_short_on_whole_characters()
    {
        Assert.Equal(48, SoundboardWindowPresenter.MaxNameLength);
        Assert.Equal(new string('a', 47) + "…", SoundboardWindowPresenter.Plain(new string('a', 60), "Sound"));
        Assert.Equal(new string('a', 47) + "…", SoundboardWindowPresenter.Plain(new string('a', 49), "Sound"));
        Assert.Equal(new string('a', 48), SoundboardWindowPresenter.Plain(new string('a', 48), "Sound"));
        Assert.Equal(new string('a', 46) + "…", SoundboardWindowPresenter.Plain(new string('a', 46) + "😀bbbb", "Sound"));
        Assert.Equal(new string('a', 46) + "…", SoundboardWindowPresenter.Plain(new string('a', 46) + " bbbb", "Sound"));
    }

    [Theory]
    [InlineData("Ctrl+Alt+Digit1", "Ctrl + Alt + 1")]
    [InlineData("Ctrl+Alt+1", "Ctrl + Alt + 1")]
    [InlineData("Numpad1", "Numpad 1")]
    [InlineData("F14", "F14")]
    [InlineData(null, "Not set")]
    [InlineData("", "Not set")]
    [InlineData(" ", "Not set")]
    [InlineData("KeyA", "KeyA")]
    public void A_sounds_key_shows_in_words(string? hotkey, string expected)
    {
        Assert.Equal(expected, SoundboardWindowPresenter.KeyText(hotkey));
    }

    [Theory]
    [InlineData("#7c3aed", "#7C3AED")]
    [InlineData(" #22c55e ", "#22C55E")]
    [InlineData("#FFFFFF", "#FFFFFF")]
    [InlineData(null, "#7C3AED")]
    [InlineData("", "#7C3AED")]
    [InlineData("red", "#7C3AED")]
    [InlineData("#12345", "#7C3AED")]
    [InlineData("#1234567", "#7C3AED")]
    [InlineData("#GG0000", "#7C3AED")]
    [InlineData("#-12345", "#7C3AED")]
    [InlineData("url(x)", "#7C3AED")]
    public void A_buttons_colour_is_a_plain_hex_colour_or_the_soundboard_purple(string? color, string expected)
    {
        Assert.Equal(expected, SoundboardWindowPresenter.Color(color));
    }

    [Theory]
    [InlineData(null, "🔊")]
    [InlineData("", "🔊")]
    [InlineData("  ", "🔊")]
    [InlineData("\u0007", "🔊")]
    [InlineData("🥁", "🥁")]
    [InlineData(" 🎺 ", "🎺")]
    [InlineData("🎺🎉🔥", "🎺🎉")]
    [InlineData("abc", "ab")]
    public void A_buttons_emoji_is_at_most_two_characters(string? emoji, string expected)
    {
        Assert.Equal(expected, SoundboardWindowPresenter.Emoji(emoji));
    }

    [Fact]
    public void A_buttons_shades_darken_its_colour_towards_the_bottom()
    {
        Assert.Equal(("#592AAB", "#341864", "#AA7FF3"), SoundboardWindowPresenter.Shades("#7C3AED"));
        Assert.Equal(("#000000", "#000000", "#595959"), SoundboardWindowPresenter.Shades("#000000"));
        Assert.Equal(SoundboardWindowPresenter.Shades("#7C3AED"), SoundboardWindowPresenter.Shades("not a colour"));

        var (top, bottom, _) = SoundboardWindowPresenter.Shades("#059669");
        Assert.Equal(("#046C4C", "#023F2C"), (top, bottom));
    }

    [Fact]
    public void A_light_colour_is_darkened_further_so_the_words_on_it_stay_easy_to_read()
    {
        Assert.Equal(("#686868", "#3D3D3D", "#FFFFFF"), SoundboardWindowPresenter.Shades("#FFFFFF"));

        // Her white names and the key words keep a contrast of at least 4.5:1 everywhere on the button, whatever
        // colour she picks (the Soundboard page's own colours too), and the top stays the lighter end.
        string[] colors = ["#FFFFFF", "#FFFF00", "#00FFFF", "#00FF00", "#FFC0CB", "#DDDDDD", "#7C3AED", "#DB2777", "#2563EB", "#059669", "#EA580C", "#DC2626", "#0891B2", "#9333EA"];
        foreach (var color in colors)
        {
            var (top, bottom, _) = SoundboardWindowPresenter.Shades(color);
            foreach (var words in new[] { "#FFFFFF", SoundboardWindowPresenter.KeyColor })
            {
                Assert.True(Contrast(words, top) >= 4.5, $"{words} on {top} for {color}");
                Assert.True(Contrast(words, bottom) >= 4.5, $"{words} on {bottom} for {color}");
            }

            Assert.True(Luminance(top) >= Luminance(bottom), $"{top} above {bottom} for {color}");
        }
    }

    [Fact]
    public void The_words_on_it_are_plain_and_friendly()
    {
        Assert.Equal("Soundboard", SoundboardWindowPresenter.Title);
        Assert.Equal("Stop all", SoundboardWindowPresenter.StopAllLabel);
        Assert.Equal("Pop out soundboard", SoundboardWindowPresenter.TrayOpen);
        Assert.Equal(
            "Puts your sound buttons in a small window on top of your game. Clicking it doesn't take the keyboard from your game, and viewers don't see it.",
            SoundboardWindowPresenter.PopOutHint);
    }

    [Fact]
    public void Bad_input_is_refused()
    {
        Assert.Throws<ArgumentNullException>(() => SoundboardWindowPresenter.View(null!, null, SoundKeysState.Off, Now));
        Assert.Throws<ArgumentNullException>(() => SoundboardWindowPresenter.View(new StudioState(), null, null!, Now));
        Assert.Throws<ArgumentNullException>(() => SoundboardWindowPresenter.PickBoard(null!, null));
    }

    // Like hers, with sounds: three boards, the last one empty.
    private static StudioState HerBoards() => new()
    {
        Soundboards =
        {
            new Soundboard
            {
                Id = "b1",
                Name = "Soundboard",
                Sounds =
                {
                    new SoundItem { Id = "s1", Name = "Air horn", Emoji = "📯", Color = "#7C3AED", Hotkey = "Ctrl+Alt+Digit1" },
                    new SoundItem { Id = "s2", Name = "Applause", Emoji = "👏", Color = "#F59E0B" },
                    new SoundItem { Id = "s3", Name = "Bonk", Hotkey = "Numpad3" },
                },
            },
            new Soundboard
            {
                Id = "b2",
                Name = "Raid",
                Sounds =
                {
                    new SoundItem { Id = "s4", Name = "Drum roll", Emoji = "🥁", Color = "#22c55e", Hotkey = "Ctrl+Alt+Digit4" },
                    new SoundItem { Id = "s5", Name = "Sad trombone", Color = "not a colour" },
                },
            },
            new Soundboard { Id = "b3", Name = "Empty" },
        },
    };

    // WCAG contrast ratio between two #RRGGBB colours.
    private static double Contrast(string a, string b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminance(string hex)
    {
        var rgb = int.Parse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return 0.2126 * Linear((rgb >> 16) & 0xFF) + 0.7152 * Linear((rgb >> 8) & 0xFF) + 0.0722 * Linear(rgb & 0xFF);

        static double Linear(int channel)
        {
            var c = channel / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
    }
}
