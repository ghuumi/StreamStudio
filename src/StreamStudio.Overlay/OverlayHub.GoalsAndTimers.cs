using System.Buffers;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Studio;

namespace StreamStudio.Overlay;

/// <summary>
/// The work loop that checks goals, timers and auto-hide, and the timer maths it uses.
/// </summary>
internal sealed partial class OverlayHub
{
    private void QueueEvaluation()
    {
        _work.Writer.TryWrite(async ct =>
        {
            await EvaluateGoalsAsync(ct).ConfigureAwait(false);
            EvaluateAutoHide();
            await EvaluateTimersAsync(ct).ConfigureAwait(false);
        });
    }

    private void MarkAlreadyEndedTimers()
    {
        var now = _timeProvider.GetUtcNow();
        foreach (var timer in _stateProvider.Current.Timers.Where(t => IsCountdownDone(t, now)))
        {
            _endedTimers.Add(timer.Id);
        }
    }

    private async Task WorkLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var work in _work.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                try { await work(cancellationToken).ConfigureAwait(false); }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
                catch (Exception ex) { _logger.LogWarning(ex, "The overlay skipped one update. Try changing the item again."); }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private async Task EvaluateGoalsAsync(CancellationToken cancellationToken)
    {
        var state = _stateProvider.Current;
        foreach (var goal in state.Goals)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (goal.Target > 0 && goal.CelebrateWhenReached && goal.Current >= goal.Target && !goal.Celebrated)
            {
                var goalId = goal.Id;
                var updated = _studioService.Update(StudioAreas.Goals, s =>
                {
                    var g = s.Goals.FirstOrDefault(x => x.Id == goalId);
                    if (g is not null)
                    {
                        g.Celebrated = true;
                    }
                });
                var changed = updated.Goals.FirstOrDefault(g => g.Id == goalId);
                if (changed is not null)
                {
                    BroadcastCelebration(changed, routeSound: true);
                }
            }
            else if (goal.Celebrated && goal.Current < goal.Target)
            {
                var goalId = goal.Id;
                _studioService.Update(StudioAreas.Goals, s =>
                {
                    var g = s.Goals.FirstOrDefault(x => x.Id == goalId);
                    if (g is not null)
                    {
                        g.Celebrated = false;
                    }
                });
            }
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    private void EvaluateAutoHide()
    {
        var now = _timeProvider.GetUtcNow();
        var wanted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sticker in _stateProvider.Current.Stickers.Where(s => s.Visible && s.AutoHideSeconds is > 0 && s.ShownAt is not null))
        {
                    if (_triggerShownAt.TryGetValue(sticker.Id, out var triggered) && triggered == sticker.ShownAt)
                    {
                        continue;
                    }

            var due = sticker.ShownAt!.Value.AddSeconds(sticker.AutoHideSeconds!.Value);
            wanted.Add("s:" + sticker.Id);
            SetAutoHideTimer("s:" + sticker.Id, due - now, () => Hide(StudioAreas.Stickers, static s => s.Stickers, sticker.Id));
        }

        foreach (var text in _stateProvider.Current.Texts.Where(t => t.Visible && t.AutoHideSeconds is > 0 && t.ShownAt is not null))
        {
            var due = text.ShownAt!.Value.AddSeconds(text.AutoHideSeconds!.Value);
            wanted.Add("t:" + text.Id);
            SetAutoHideTimer("t:" + text.Id, due - now, () => Hide(StudioAreas.Texts, static s => s.Texts, text.Id));
        }

        foreach (var key in _autoHideTimers.Keys.Where(k => !wanted.Contains(k) && !k.StartsWith("timer:", StringComparison.Ordinal) && !k.StartsWith(TriggerHidePrefix, StringComparison.Ordinal)).ToArray())
        {
            _autoHideTimers[key].Dispose();
            _autoHideTimers.Remove(key);
        }
    }

    private async Task EvaluateTimersAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        foreach (var timer in _stateProvider.Current.Timers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var done = IsCountdownDone(timer, now);
            if (!done)
            {
                _endedTimers.Remove(timer.Id);
                _hideQueuedTimers.Remove(timer.Id);
                continue;
            }

            if (!_endedTimers.Contains(timer.Id) && ShouldRunTimerEndActions(timer))
            {
                _endedTimers.Add(timer.Id);
                TriggerStickers(timer.EndStickers);
                if (!string.IsNullOrWhiteSpace(timer.EndSoundMediaId))
                {
                    var state = _stateProvider.Current;
                    var trim = SoundTrim.For(state, timer.EndSoundMediaId, timer.EndSoundTrim, timer.EndSoundId);
                    var message = Serialize(new { type = "sound", playId = StudioIds.New(), soundId = timer.Id, mediaId = timer.EndSoundMediaId, volume = Clamp01(state.MasterVolume), trim });
                    if (_stateProvider.Current.SoundsOnStream)
                    {
                        BroadcastToSockets(message);
                    }
                    else
                    {
                        BroadcastPreviewAudio(message);
                    }
                }
            }

            if (timer.HideWhenDone && timer.Visible && !_hideQueuedTimers.Contains(timer.Id))
            {
                _hideQueuedTimers.Add(timer.Id);
                SetAutoHideTimer("timer:" + timer.Id, TimeSpan.FromSeconds(5), () => Hide(StudioAreas.Timers, static s => s.Timers, timer.Id));
            }
        }

        RescheduleTimerWake(now);
        await Task.CompletedTask.ConfigureAwait(false);
    }

    private void RescheduleTimerWake(DateTimeOffset now)
    {
        // StopAsync disposes the timers while a last evaluation may still be running.
        if (_dispose.IsCancellationRequested)
        {
            return;
        }

        var next = _stateProvider.Current.Timers
            .Select(timer => GetNextTimerEnd(timer, now))
            .Where(end => end is not null)
            .Min();

        _timerWakeTimer ??= _timeProvider.CreateTimer(_ => QueueEvaluation(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        if (next is null)
        {
            _timerWakeTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        var due = next.Value - now + _timerWakeMargin;
        if (due < TimeSpan.Zero)
        {
            due = TimeSpan.Zero;
        }

        _timerWakeTimer.Change(due, Timeout.InfiniteTimeSpan);
    }

    private void SetAutoHideTimer(string key, TimeSpan due, Action action)
    {
        if (due < TimeSpan.Zero)
        {
            due = TimeSpan.Zero;
        }

        if (_autoHideTimers.TryGetValue(key, out var existing))
        {
            existing.Change(due, Timeout.InfiniteTimeSpan);
            return;
        }

        _autoHideTimers[key] = _timeProvider.CreateTimer(_ => _work.Writer.TryWrite(_ => { action(); return Task.CompletedTask; }), null, due, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Hides a sticker, text or timer that's still there, when <paramref name="only"/> (if given) agrees.</summary>
    private void Hide<T>(string area, Func<StudioState, List<T>> items, string id, Func<T, bool>? only = null)
        where T : class, IStageItem => _studioService.Update(area, s =>
    {
        var item = items(s).FirstOrDefault(x => x.Id == id);
        if (item is not null && (only is null || only(item)))
        {
            item.Visible = false;
        }
    });

    private static bool IsCountdownDone(StreamTimer timer, DateTimeOffset now)
    {
        var remaining = GetRemaining(timer, now);
        return remaining is not null && remaining.Value <= TimeSpan.Zero;
    }

    private static DateTimeOffset? GetNextTimerEnd(StreamTimer timer, DateTimeOffset now)
    {
        var remaining = GetRemaining(timer, now);
        if (remaining is null || remaining.Value <= TimeSpan.Zero)
        {
            return null;
        }

        return timer.Kind switch
        {
            TimerKind.Countdown when timer.State == TimerRunState.Running => now + remaining.Value,
            TimerKind.CountdownTo => now + remaining.Value,
            _ => null,
        };
    }

    private static TimeSpan? GetRemaining(StreamTimer timer, DateTimeOffset now)
    {
        if (timer.Kind == TimerKind.Countdown)
        {
            var elapsed = timer.ElapsedMsBeforeRun + (timer.State == TimerRunState.Running && timer.RunningSince is not null ? Math.Max(0, (long)(now - timer.RunningSince.Value).TotalMilliseconds) : 0);
            return TimeSpan.FromMilliseconds(Math.Max(0, timer.DurationMs + timer.AddedMs - elapsed));
        }

        if (timer.Kind == TimerKind.CountdownTo && timer.TargetTime is not null)
        {
            return TimeSpan.FromMilliseconds(Math.Max(0, (long)(timer.TargetTime.Value - now).TotalMilliseconds));
        }

        return null;
    }

    private static bool ShouldRunTimerEndActions(StreamTimer timer) =>
        timer.Kind == TimerKind.CountdownTo || timer.State == TimerRunState.Running;
}
