using StreamStudio.Core.Platforms.Twitch;
using StreamStudio.Core.Presentation.Changes;

namespace StreamStudio.Core.History;

/// <summary>
/// Undo for deleting a sound reward: makes it again on Twitch with its old values (Twitch gives it a new id),
/// and Redo deletes whichever one it made.
/// </summary>
public sealed class RewardChanges(IUndoHistory history, ITwitchSoundRewards rewards)
{
    /// <param name="deleted">The reward as it was before it was deleted.</param>
    /// <param name="made">Called with the new id once the reward exists again, so the page can move its extras (stickers) across.</param>
    /// <param name="changed">Called after Undo or Redo so the page redraws.</param>
    public void RecordDeleted(SoundRewardView deleted, Func<string, Task>? made = null, Func<Task>? changed = null)
    {
        var currentId = deleted.Id;
        var attempted = false;
        string? madeId = null;
        history.Record(new DelegateEntry(HistoryWords.DeletedReward(deleted.Name), HistoryAreas.Rewards,
            async ct =>
            {
                // Look first: an earlier press may have made it and then lost the answer, and Twitch refuses two with one title.
                var looked = await rewards.RefreshAsync(ct).ConfigureAwait(false);
                if (!looked.Success) throw new HistoryBlockedException(looked.Error ?? HistoryWords.RewardNotMade);
                if (attempted)
                {
                    // Twitch may have made it and the answer got lost: take that one over (by id when it told us), never one she made.
                    var adopted = await rewards.AdoptUnmappedAsync(madeId, deleted.Name, deleted.SoundMediaId ?? "", deleted.SoundName, deleted.Volume, deleted.SoundId, deleted.SoundTrim, ct).ConfigureAwait(false);
                    if (!adopted.Success) throw new HistoryBlockedException(adopted.Error ?? HistoryWords.RewardNotMade);
                    madeId ??= adopted.RewardId;
                }

                var existing = madeId is null ? null : rewards.Rewards.FirstOrDefault(r => r.Id == madeId);
                if (existing is null)
                {
                    // It isn't on Twitch any more, so nothing of ours is left to take over.
                    madeId = null;
                    attempted = false;
                    if (rewards.Rewards.Any(r => TwitchSoundRewards.SameTitle(r.Name, deleted.Name))) throw new HistoryCannotApplyException(HistoryWords.RewardTitleTaken);
                    // Her own rewards from the Twitch website aren't in that list, yet Twitch still refuses a second with the same title.
                    var taken = await rewards.TitleTakenByOtherAsync(deleted.Name, ct).ConfigureAwait(false);
                    if (taken is null) throw new HistoryBlockedException(HistoryWords.RewardNotMade);
                    if (taken is true) throw new HistoryCannotApplyException(HistoryWords.RewardTitleTaken);
                    var result = await rewards.CreateAsync(deleted.Name, deleted.Cost, deleted.CooldownSeconds, deleted.SoundMediaId ?? "", deleted.SoundName, deleted.Volume, deleted.SoundId, deleted.SoundTrim, ct).ConfigureAwait(false);
                    if (result.MayHaveBeenMade || result.Success) attempted = true;
                    if (result.RewardId is not null) madeId = result.RewardId;
                    if (!result.Success) throw new HistoryBlockedException(result.Error ?? HistoryWords.RewardNotMade);
                    await rewards.RefreshAsync(ct).ConfigureAwait(false);
                    existing = rewards.Rewards.FirstOrDefault(r => r.Id == madeId) ?? throw new HistoryBlockedException(HistoryWords.RewardNotMade);
                }

                currentId = existing.Id;
                if (made is not null) await made(currentId).ConfigureAwait(false);
                // A reward whose enable step failed comes back off, so make it on or off like the one that was deleted.
                var wantOn = deleted.Enabled && !deleted.Paused;
                var isOn = existing.Enabled && !existing.Paused;
                if (wantOn != isOn)
                {
                    var set = await rewards.PauseAsync(currentId, !wantOn, ct).ConfigureAwait(false);
                    if (!set.Success) throw new HistoryBlockedException(set.Error ?? HistoryWords.RewardNotMade);
                }
                if (changed is not null) await changed().ConfigureAwait(false);
            },
            async ct =>
            {
                var gone = await rewards.DeleteAsync(currentId, ct).ConfigureAwait(false);
                if (!gone.Success) throw new HistoryBlockedException(gone.Error ?? HistoryWords.RewardNotMade);
                attempted = false;
                madeId = null;
                if (changed is not null) await changed().ConfigureAwait(false);
            },
            files: deleted.SoundMediaId is { Length: > 0 } sound ? [sound] : []));
    }
}
