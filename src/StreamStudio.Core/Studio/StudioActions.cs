namespace StreamStudio.Core.Studio;

/// <summary>
/// State changes shared by the UI, global hotkeys and the tray menu. Call them on the clone inside
/// <see cref="IStudioService.Update"/>. Unknown ids are ignored (no-op).
/// </summary>
public static class StudioActions
{
    /// <summary>Whether moving a sound here would change how it is grouped or ordered.</summary>
    public static bool SoundMoveWouldChange(StudioState state, string boardId, string soundId, string? groupId, string? beforeSoundId = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        var board = state.Soundboards.FirstOrDefault(b => b.Id == boardId);
        var sound = board?.Sounds.FirstOrDefault(s => s.Id == soundId);
        if (board is null
            || sound is null
            || beforeSoundId == soundId
            || groupId is not null && !board.Groups.Any(g => g.Id == groupId)
            || beforeSoundId is not null && !board.Sounds.Any(s => s.Id == beforeSoundId && s.GroupId == groupId))
        {
            return false;
        }

        if (sound.GroupId != groupId)
        {
            return true;
        }

        var now = board.Sounds.Where(s => s.GroupId == groupId).Select(s => s.Id).ToList();
        if (now.Count < 2) return false;
        var after = now.Where(id => id != soundId).ToList();
        var before = beforeSoundId is not null && beforeSoundId != soundId ? after.IndexOf(beforeSoundId) : -1;
        after.Insert(before >= 0 ? before : after.Count, soundId);
        return !now.SequenceEqual(after);
    }

    /// <summary>
    /// Moves a sound to a group (or unassigned) and, when <paramref name="beforeSoundId"/> is there, puts it just
    /// before that sound. Invalid ids are ignored. The board's flat list keeps the visible order of each group.
    /// </summary>
    public static bool MoveSound(StudioState state, string boardId, string soundId, string? groupId, string? beforeSoundId = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!SoundMoveWouldChange(state, boardId, soundId, groupId, beforeSoundId)) return false;
        var board = state.Soundboards.First(b => b.Id == boardId);
        var from = board.Sounds.FindIndex(s => s.Id == soundId);
        var sound = board.Sounds[from];
        board.Sounds.RemoveAt(from);
        sound.GroupId = groupId;

        var to = beforeSoundId is null
            ? -1
            : board.Sounds.FindIndex(s => s.Id == beforeSoundId && s.GroupId == groupId);
        if (to < 0)
        {
            var last = board.Sounds.FindLastIndex(s => s.GroupId == groupId);
            to = last < 0 ? board.Sounds.Count : last + 1;
        }

        board.Sounds.Insert(to, sound);
        return true;
    }

    /// <summary>Deletes a sound group, promotes its children and returns an undo action for unchanged memberships.</summary>
    public static Action<StudioState>? DeleteSoundGroup(StudioState state, string boardId, string groupId)
    {
        var board = state.Soundboards.FirstOrDefault(b => b.Id == boardId);
        var index = board?.Groups.FindIndex(g => g.Id == groupId) ?? -1;
        if (board is null || index < 0) return null;

        var group = StudioJson.DeepClone(board.Groups[index]);
        var soundIds = board.Sounds.Where(s => s.GroupId == groupId).Select(s => s.Id).ToHashSet();
        var childIds = board.Groups.Where(g => g.ParentId == groupId).Select(g => g.Id).ToHashSet();
        board.Groups.RemoveAt(index);
        foreach (var child in board.Groups.Where(g => g.ParentId == groupId)) child.ParentId = group.ParentId;
        foreach (var sound in board.Sounds.Where(s => s.GroupId == groupId)) sound.GroupId = null;

        return current =>
        {
            var target = current.Soundboards.FirstOrDefault(b => b.Id == boardId);
            if (target is null || target.Groups.Any(g => g.Id == groupId)) return;
            target.Groups.Insert(Math.Min(index, target.Groups.Count), StudioJson.DeepClone(group));
            foreach (var child in target.Groups.Where(g => childIds.Contains(g.Id) && g.ParentId == group.ParentId))
                child.ParentId = groupId;
            foreach (var sound in target.Sounds.Where(s => s.GroupId is null && soundIds.Contains(s.Id)))
                sound.GroupId = groupId;
        };
    }

    public static void ShowSticker(StudioState state, string stickerId, DateTimeOffset now)
    {
        var sticker = state.Stickers.FirstOrDefault(s => s.Id == stickerId);
        if (sticker is null) return;
        sticker.Visible = true;
        sticker.ShownAt = now;
    }

    public static void HideSticker(StudioState state, string stickerId)
    {
        var sticker = state.Stickers.FirstOrDefault(s => s.Id == stickerId);
        if (sticker is null) return;
        sticker.Visible = false;
    }

    public static void ToggleSticker(StudioState state, string stickerId, DateTimeOffset now)
    {
        var sticker = state.Stickers.FirstOrDefault(s => s.Id == stickerId);
        if (sticker is null) return;
        if (sticker.Visible)
        {
            sticker.Visible = false;
        }
        else
        {
            sticker.Visible = true;
            sticker.ShownAt = now;
        }
    }

    /// <summary>Shows every sticker in the group; an exclusive group also hides every other sticker.</summary>
    public static void ShowStickerGroup(StudioState state, string groupId, DateTimeOffset now)
    {
        var group = state.StickerGroups.FirstOrDefault(g => g.Id == groupId);
        if (group is null) return;
        var ids = group.StickerIds.ToHashSet(StringComparer.Ordinal);
        foreach (var sticker in state.Stickers)
        {
            if (ids.Contains(sticker.Id))
            {
                sticker.Visible = true;
                sticker.ShownAt = now;
            }
            else if (group.Exclusive)
            {
                sticker.Visible = false;
            }
        }
    }

    public static void HideStickerGroup(StudioState state, string groupId)
    {
        var group = state.StickerGroups.FirstOrDefault(g => g.Id == groupId);
        if (group is null) return;
        var ids = group.StickerIds.ToHashSet(StringComparer.Ordinal);
        foreach (var sticker in state.Stickers.Where(s => ids.Contains(s.Id)))
        {
            sticker.Visible = false;
        }
    }

    /// <summary>Hides the group when all of its stickers are showing, otherwise shows it.</summary>
    public static void ToggleStickerGroup(StudioState state, string groupId, DateTimeOffset now)
    {
        var group = state.StickerGroups.FirstOrDefault(g => g.Id == groupId);
        if (group is null || group.StickerIds.Count == 0) return;
        var ids = group.StickerIds.ToHashSet(StringComparer.Ordinal);
        var groupStickers = state.Stickers.Where(s => ids.Contains(s.Id)).ToList();
        if (groupStickers.Count > 0 && groupStickers.All(s => s.Visible))
        {
            foreach (var sticker in groupStickers)
            {
                sticker.Visible = false;
            }
        }
        else
        {
            ShowStickerGroup(state, groupId, now);
        }
    }

    /// <summary>Shows what an event's <see cref="StickerTrigger"/> points at: its group first, then its own stickers.</summary>
    public static void ShowStickerTrigger(StudioState state, StickerTrigger trigger, DateTimeOffset now)
    {
        if (trigger.GroupId is not null) ShowStickerGroup(state, trigger.GroupId, now);
        foreach (var id in trigger.StickerIds) ShowSticker(state, id, now);
    }

    public static void HideAllStickers(StudioState state)
    {
        foreach (var sticker in state.Stickers)
        {
            sticker.Visible = false;
        }
    }

    public static void ShowText(StudioState state, string textId, DateTimeOffset now)
    {
        var text = state.Texts.FirstOrDefault(t => t.Id == textId);
        if (text is null) return;
        text.Visible = true;
        text.ShownAt = now;
    }

    public static void HideText(StudioState state, string textId)
    {
        var text = state.Texts.FirstOrDefault(t => t.Id == textId);
        if (text is null) return;
        text.Visible = false;
    }

    public static void ToggleText(StudioState state, string textId, DateTimeOffset now)
    {
        var text = state.Texts.FirstOrDefault(t => t.Id == textId);
        if (text is null) return;
        if (text.Visible)
        {
            text.Visible = false;
        }
        else
        {
            text.Visible = true;
            text.ShownAt = now;
        }
    }

    public static void ShowScreen(StudioState state, string screenId)
    {
        if (state.Screens.Any(s => s.Id == screenId))
        {
            state.ActiveScreenId = screenId;
        }
    }

    /// <summary>Shows the screen, or clears it when it is the one already showing.</summary>
    public static void ToggleScreen(StudioState state, string screenId)
    {
        if (state.ActiveScreenId == screenId)
        {
            state.ActiveScreenId = null;
        }
        else
        {
            ShowScreen(state, screenId);
        }
    }

    public static void ClearScreen(StudioState state) => state.ActiveScreenId = null;

    /// <summary>Starts a stopped timer from the beginning, or resumes a paused one.</summary>
    public static void StartTimer(StudioState state, string timerId, DateTimeOffset now)
    {
        var timer = state.Timers.FirstOrDefault(t => t.Id == timerId);
        if (timer is null || timer.State == TimerRunState.Running) return;
        if (timer.State == TimerRunState.Stopped)
        {
            timer.ElapsedMsBeforeRun = 0;
            timer.AddedMs = 0;
        }

        timer.State = TimerRunState.Running;
        timer.RunningSince = now;
    }

    public static void PauseTimer(StudioState state, string timerId, DateTimeOffset now)
    {
        var timer = state.Timers.FirstOrDefault(t => t.Id == timerId);
        if (timer is null || timer.State != TimerRunState.Running || timer.RunningSince is null) return;
        timer.ElapsedMsBeforeRun += Math.Max(0, (long)(now - timer.RunningSince.Value).TotalMilliseconds);
        timer.RunningSince = null;
        timer.State = TimerRunState.Paused;
    }

    public static void ResetTimer(StudioState state, string timerId)
    {
        var timer = state.Timers.FirstOrDefault(t => t.Id == timerId);
        if (timer is null) return;
        timer.State = TimerRunState.Stopped;
        timer.RunningSince = null;
        timer.ElapsedMsBeforeRun = 0;
        timer.AddedMs = 0;
    }

    /// <summary>Adds (or with a negative value removes) time on a countdown, subathon style.</summary>
    public static void AddTimerTime(StudioState state, string timerId, long milliseconds, DateTimeOffset now)
    {
        var timer = state.Timers.FirstOrDefault(t => t.Id == timerId);
        if (timer is null) return;
        switch (timer.Kind)
        {
            case TimerKind.Countdown:
                var elapsed = TimerMath.ElapsedMs(timer, now);
                var remaining = Math.Max(0, timer.DurationMs + timer.AddedMs - elapsed);
                if (remaining == 0)
                {
                    timer.ElapsedMsBeforeRun = Math.Max(0, timer.DurationMs);
                    timer.AddedMs = 0;
                    timer.RunningSince = timer.State == TimerRunState.Running ? now : null;
                }
                timer.AddedMs = Math.Max(-timer.DurationMs, timer.AddedMs + milliseconds);
                break;
            case TimerKind.CountdownTo:
                if (timer.TargetTime is not null)
                {
                    timer.TargetTime = timer.TargetTime.Value.AddMilliseconds(milliseconds);
                }
                break;
        }
    }

    /// <summary>Adds to (or subtracts from) a goal's current value; it never goes below zero.</summary>
    public static void AddToGoal(StudioState state, string goalId, double amount)
    {
        var goal = state.Goals.FirstOrDefault(g => g.Id == goalId);
        if (goal is null) return;
        SetGoal(state, goalId, goal.Current + amount);
    }

    public static void SetGoal(StudioState state, string goalId, double value)
    {
        var goal = state.Goals.FirstOrDefault(g => g.Id == goalId);
        if (goal is null) return;
        goal.Current = Math.Max(0, value);
        if (goal.Current < goal.Target)
        {
            goal.Celebrated = false;
        }
    }

    /// <summary>Sets the goal back to zero and allows it to celebrate again.</summary>
    public static void ResetGoal(StudioState state, string goalId)
    {
        var goal = state.Goals.FirstOrDefault(g => g.Id == goalId);
        if (goal is null) return;
        goal.Current = 0;
        goal.Celebrated = false;
    }
}

/// <summary>
/// Timer arithmetic (the overlay renderer implements the same formulas in JavaScript, see <see cref="StreamTimer"/>).
/// Countdowns display rounded up to the whole second (05:00 at the start, 00:00 only when done);
/// stopwatches and uptime display rounded down.
/// </summary>
public static class TimerMath
{
    public static long ElapsedMs(StreamTimer timer, DateTimeOffset now)
    {
        var elapsed = Math.Max(0, timer.ElapsedMsBeforeRun);
        if (timer.State == TimerRunState.Running && timer.RunningSince is not null)
        {
            elapsed += Math.Max(0, (long)(now - timer.RunningSince.Value).TotalMilliseconds);
        }

        return elapsed;
    }

    /// <summary>Remaining time for Countdown/CountdownTo (never negative), or null for Stopwatch/StreamUptime.</summary>
    public static long? RemainingMs(StreamTimer timer, DateTimeOffset now) => timer.Kind switch
    {
        TimerKind.Countdown => Math.Max(0, timer.DurationMs + timer.AddedMs - ElapsedMs(timer, now)),
        TimerKind.CountdownTo => timer.TargetTime is null ? 0 : Math.Max(0, (long)(timer.TargetTime.Value - now).TotalMilliseconds),
        _ => null,
    };

    /// <summary>The number shown on the overlay: remaining for countdowns, elapsed for stopwatches, time since going live for uptime (0 when offline).</summary>
    public static long DisplayMs(StreamTimer timer, DateTimeOffset now, DateTimeOffset? liveSince) => timer.Kind switch
    {
        TimerKind.Countdown or TimerKind.CountdownTo => RemainingMs(timer, now) ?? 0,
        TimerKind.Stopwatch => ElapsedMs(timer, now),
        TimerKind.StreamUptime => liveSince is null ? 0 : Math.Max(0, (long)(now - liveSince.Value).TotalMilliseconds),
        _ => 0,
    };

    /// <summary>True when a running (or paused) countdown has reached zero.</summary>
    public static bool IsDone(StreamTimer timer, DateTimeOffset now) => timer.Kind switch
    {
        TimerKind.Countdown => timer.State != TimerRunState.Stopped && RemainingMs(timer, now) == 0,
        TimerKind.CountdownTo => timer.TargetTime is not null && RemainingMs(timer, now) == 0,
        _ => false,
    };

    /// <summary>"04:59" under an hour, "1:02:03" from an hour; <paramref name="roundUp"/> for countdowns.</summary>
    public static string Format(long milliseconds, bool roundUp)
    {
        milliseconds = Math.Max(0, milliseconds);
        var seconds = roundUp ? (long)Math.Ceiling(milliseconds / 1000.0) : milliseconds / 1000;
        var time = TimeSpan.FromSeconds(seconds);
        return seconds >= 3600
            ? $"{(long)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{time.Minutes + time.Hours * 60:00}:{time.Seconds:00}";
    }
}
