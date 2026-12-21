using StreamStudio.Core.Alerts;
using StreamStudio.Core.Studio;

namespace StreamStudio.Overlay;

/// <summary>
/// Alerts, celebrations and sticker triggers shown on the overlay.
/// </summary>
internal sealed partial class OverlayHub
{
    public void Celebrate(string goalId)
    {
        var goal = _stateProvider.Current.Goals.FirstOrDefault(g => string.Equals(g.Id, goalId, StringComparison.Ordinal));
        if (goal is null)
        {
            return;
        }

        BroadcastCelebration(goal, routeSound: true);
    }

    /// <summary>
    /// The popup goes to the overlay page (and the in-app preview); the sound goes where <see cref="StudioState.SoundsOnStream"/>
    /// says, like a soundboard sound, under the alert's id so skipping it can stop it. Stop all sounds stops it too.
    /// </summary>
    public void ShowAlert(AlertShow alert)
    {
        ArgumentNullException.ThrowIfNull(alert);
        if (alert.ShowPopup)
        {
            var popup = Serialize(new
            {
                type = "alert",
                id = alert.Id,
                kind = alert.Kind,
                text = alert.Text,
                message = alert.Message,
                mediaId = alert.ImageMediaId,
                mediaKind = alert.ImageMediaId is null ? (MediaKind?)null : alert.ImageKind,
                box = alert.Box,
                durationMs = (long)alert.Duration.TotalMilliseconds,
            });
            BroadcastToSockets(popup);
            BroadcastPreview(popup);
        }

        if (!string.IsNullOrWhiteSpace(alert.SoundMediaId) && !FileIsMissing(alert.SoundMediaId))
        {
            var sound = Serialize(new { type = "sound", playId = alert.Id, soundId = "alert", mediaId = alert.SoundMediaId, volume = Clamp01(alert.Volume), trim = alert.Trim });
            if (_stateProvider.Current.SoundsOnStream)
            {
                BroadcastToSockets(sound);
            }
            else
            {
                BroadcastPreviewAudio(sound);
            }
        }
    }

    public void EndAlert(string alertId, bool stopSound)
    {
        var message = Serialize(new { type = "alertEnd", id = alertId, stopSound });
        BroadcastToSockets(message);
        BroadcastPreview(message);
        if (stopSound)
        {
            BroadcastPreviewAudio(message);
        }
    }

    public void TriggerStickers(StickerTrigger? trigger)
    {
        if (trigger is null || trigger.IsEmpty)
        {
            return;
        }

        var copy = trigger.Clone();
        _work.Writer.TryWrite(_ =>
        {
            var now = _timeProvider.GetUtcNow();
            var updated = _studioService.Update(StudioAreas.Stickers, s => StudioActions.ShowStickerTrigger(s, copy, now));
            if (copy.HideAfterSeconds is not > 0)
            {
                return Task.CompletedTask;
            }

            var ids = new HashSet<string>(copy.StickerIds, StringComparer.Ordinal);
            if (copy.GroupId is not null && updated.StickerGroups.FirstOrDefault(g => g.Id == copy.GroupId) is { } group)
            {
                ids.UnionWith(group.StickerIds);
            }

            foreach (var id in ids.Where(id => updated.Stickers.Any(s => s.Id == id)))
            {
                _triggerShownAt[id] = now;
                // The trigger's duration replaces the sticker's own auto-hide for this showing.
                if (_autoHideTimers.Remove("s:" + id, out var normal))
                {
                    normal.Dispose();
                }

                // A fresh timer per schedule, so a stale queued callback keeps its own generation.
                if (_autoHideTimers.Remove(TriggerHidePrefix + id, out var old))
                {
                    old.Dispose();
                }

                var due = TimeSpan.FromSeconds(copy.HideAfterSeconds.Value);
                _autoHideTimers[TriggerHidePrefix + id] = _timeProvider.CreateTimer(
                    _ => _work.Writer.TryWrite(_ => { HideStickerShownByTrigger(id, now); return Task.CompletedTask; }),
                    null, due, Timeout.InfiniteTimeSpan);
            }

            return Task.CompletedTask;
        });
    }

    // Only hides a sticker if it is still the showing this timer was scheduled for (nothing re-showed it since).
    private void HideStickerShownByTrigger(string id, DateTimeOffset generation) =>
        Hide(StudioAreas.Stickers, static s => s.Stickers, id, sticker => sticker.ShownAt == generation);

    private void BroadcastCelebration(Goal goal, bool routeSound)
    {
        var message = Serialize(new { type = "celebrate", goalId = goal.Id, title = goal.Title });
        BroadcastToSockets(message);
        BroadcastPreview(message);
        TriggerStickers(goal.CelebrationStickers);
        if (routeSound && !string.IsNullOrWhiteSpace(goal.CelebrationSoundMediaId))
        {
            var state = _stateProvider.Current;
            var trim = SoundTrim.For(state, goal.CelebrationSoundMediaId, goal.CelebrationSoundTrim, goal.CelebrationSoundId);
            var soundMessage = Serialize(new { type = "sound", playId = StudioIds.New(), soundId = goal.Id, mediaId = goal.CelebrationSoundMediaId, volume = Clamp01(state.MasterVolume), trim });
            if (_stateProvider.Current.SoundsOnStream)
            {
                BroadcastToSockets(soundMessage);
            }
            else
            {
                BroadcastPreviewAudio(soundMessage);
            }
        }
    }
}
