using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Presentation.Tools;

/// <summary>The kinds of things the studio pages list, and how each one differs from the rest.</summary>
public static class StudioItemKinds
{
    public static StudioItemKind<Goal> Goals { get; } = new()
    {
        Area = StudioAreas.Goals,
        Key = "goal",
        Lists = static state => [state.Goals],
        Name = static goal => goal.Title,
        Fallback = "goal",
        Changed = HistoryWords.ChangedGoal,
        Copied = HistoryWords.CopiedGoal,
        FinishCopy = static (copy, original) =>
        {
            copy.Title = original.Title + " copy";
            copy.Visible = false;
        },
        OnStream = static (_, goal) => goal.Visible,
        TakeOffStream = static (_, goal) => goal.Visible = false,
        Stage = StageItemKind.Goal,
        Moved = HistoryWords.MovedGoal,
    };

    public static StudioItemKind<StreamTimer> Timers { get; } = new()
    {
        Area = StudioAreas.Timers,
        Key = "timer",
        Lists = static state => [state.Timers],
        Name = static timer => timer.Name,
        Fallback = "timer",
        Changed = HistoryWords.ChangedTimer,
        Copied = HistoryWords.CopiedTimer,
        FinishCopy = static (copy, original) =>
        {
            copy.Name = original.Name + " copy";
            copy.Visible = false;
            copy.State = TimerRunState.Stopped;
            copy.RunningSince = null;
            copy.ElapsedMsBeforeRun = 0;
        },
        OnStream = static (_, timer) => timer.Visible,
        TakeOffStream = static (_, timer) => timer.Visible = false,

        // Screens counting down with it let go of it; Undo links them again.
        DeleteArea = StudioAreas.All,
        Unlink = static (state, timer) =>
        {
            foreach (var screen in state.Screens.Where(s => s.TimerId == timer.Id)) screen.TimerId = null;
        },
        Stage = StageItemKind.Timer,
        Moved = HistoryWords.MovedTimer,
    };

    public static StudioItemKind<TextItem> Texts { get; } = new()
    {
        Area = StudioAreas.Texts,
        Key = "text",
        Lists = static state => [state.Texts],
        Name = static text => text.Name,
        Fallback = "text",
        Changed = HistoryWords.ChangedText,
        Copied = HistoryWords.CopiedText,
        FinishCopy = static (copy, original) =>
        {
            copy.Name = original.Name + " copy";
            copy.Hotkey = null;
            copy.Visible = false;
        },
        OnStream = static (_, text) => text.Visible,
        TakeOffStream = static (_, text) =>
        {
            text.Visible = false;
            text.ShownAt = null;
        },
        Stage = StageItemKind.Text,
        Moved = HistoryWords.MovedText,
    };

    public static StudioItemKind<Sticker> Stickers { get; } = new()
    {
        Area = StudioAreas.Stickers,
        Key = "sticker",
        Lists = static state => [state.Stickers],
        Name = static sticker => sticker.Name,
        Fallback = "sticker",
        Copied = HistoryWords.CopiedSticker,
        FinishCopy = static (copy, original) =>
        {
            copy.Name += " copy";
            copy.Visible = false;
            copy.Box.Rotation = original.Box.Rotation;
        },
        OnStream = static (_, sticker) => sticker.Visible,
        TakeOffStream = static (_, sticker) =>
        {
            sticker.Visible = false;
            sticker.ShownAt = null;
        },

        // Its groups let go of it; Undo puts it back in them (and in the triggers that showed it).
        DeleteArea = StudioAreas.All,
        Unlink = static (state, sticker) =>
        {
            foreach (var group in state.StickerGroups) group.StickerIds.RemoveAll(id => id == sticker.Id);
        },
        AnyDeleteUnpicks = true,
        Stage = StageItemKind.Sticker,
    };

    public static StudioItemKind<StickerGroup> StickerGroups { get; } = new()
    {
        Area = StudioAreas.Stickers,
        Key = "sticker-group",
        Lists = static state => [state.StickerGroups],
        Name = static group => group.Name,
        Fallback = "group",
        Changed = HistoryWords.ChangedStickerGroup,
        Copied = HistoryWords.CopiedStickerGroup,
        FinishCopy = static (copy, _) =>
        {
            copy.Name += " copy";
            copy.Hotkey = null;
        },
        CopyNextToOriginal = true,
        DeleteArea = StudioAreas.All,
    };

    public static StudioItemKind<Screen> Screens { get; } = new()
    {
        Area = StudioAreas.Screens,
        Key = "screen",
        Lists = static state => [state.Screens],
        Name = static screen => screen.Name,
        Fallback = "screen",
        Changed = HistoryWords.ChangedScreen,
        Copied = HistoryWords.CopiedScreen,
        FinishCopy = static (copy, _) => copy.Name += " copy",
        OnStream = static (state, screen) => state.ActiveScreenId == screen.Id,
        TakeOffStream = static (state, _) => state.ActiveScreenId = null,
    };

    public static StudioItemKind<SoundItem> Sounds { get; } = new()
    {
        Area = StudioAreas.Soundboards,
        Key = "sound",
        Lists = static state => state.Soundboards.Select(board => board.Sounds),
        Name = static sound => sound.Name,
        Fallback = "sound",
        Copied = HistoryWords.CopiedSound,
        FinishCopy = static (copy, _) =>
        {
            copy.Rename(copy.Name + " copy");
            copy.Hotkey = null;
        },
        CopyNextToOriginal = true,

        // A sound moves among the sounds of its own group (or the unassigned ones), the way it is shown.
        Neighbour = static (sounds, index, delta) =>
        {
            var group = sounds[index].GroupId;
            for (var i = index + delta; i >= 0 && i < sounds.Count; i += delta)
            {
                if (sounds[i].GroupId == group) return i;
            }

            return -1;
        },
        AnyDeleteUnpicks = true,
    };
}
