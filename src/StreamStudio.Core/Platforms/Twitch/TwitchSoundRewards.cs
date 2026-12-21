using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Platforms.Twitch;

public sealed record SoundRewardView(string Id, string Name, int Cost, int? CooldownSeconds, bool Enabled, bool Paused,
    string? SoundMediaId, string? SoundName, double Volume, bool MissingOnTwitch, bool SkipsRequestQueue)
{
    public string? SoundId { get; init; }
    public SoundTrim? SoundTrim { get; init; }
}

/// <param name="MayHaveBeenMade">For a failed create: Twitch may really have made the reward, so a retry must look before making another.</param>
/// <param name="RewardId">The new reward's id, whenever Twitch answered with it (a success or any failure after it was made). For an adopt: the reward adopted, or null when there was none.</param>
public sealed record SoundRewardResult(bool Success, string? Error = null, string? Warning = null, bool MayHaveBeenMade = false, string? RewardId = null)
{
    public static SoundRewardResult Ok { get; } = new(true);
    public static SoundRewardResult Failed(string error) => new(false, error);
    internal static SoundRewardResult MadeButFailed(string error) => new(false, error, MayHaveBeenMade: true);
}

public interface ITwitchSoundRewards
{
    IReadOnlyList<SoundRewardView> Rewards { get; }
    Task<SoundRewardResult> RefreshAsync(CancellationToken cancellationToken = default);

    /// <summary>Whether a reward Stream Studio doesn't manage (one she made on Twitch herself) already has this title. Null: Twitch couldn't say.</summary>
    Task<bool?> TitleTakenByOtherAsync(string title, CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes over a reward Stream Studio made that has no sound saved for it yet (a create whose answer was lost):
    /// the one with this id, or with this title when the id is unknown. Success with no RewardId: there was none.
    /// </summary>
    Task<SoundRewardResult> AdoptUnmappedAsync(string? rewardId, string title, string soundMediaId, string? soundName, double volume, CancellationToken cancellationToken = default);
    Task<SoundRewardResult> CreateAsync(string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, CancellationToken cancellationToken = default);
    Task<SoundRewardResult> UpdateAsync(string id, string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, CancellationToken cancellationToken = default);
    Task<SoundRewardResult> AdoptUnmappedAsync(string? rewardId, string title, string soundMediaId, string? soundName, double volume, string? soundId, SoundTrim? trim, CancellationToken cancellationToken = default) =>
        AdoptUnmappedAsync(rewardId, title, soundMediaId, soundName, volume, cancellationToken);
    Task<SoundRewardResult> CreateAsync(string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, string? soundId, SoundTrim? trim, CancellationToken cancellationToken = default) =>
        CreateAsync(name, cost, cooldownSeconds, soundMediaId, soundName, volume, cancellationToken);
    Task<SoundRewardResult> UpdateAsync(string id, string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, string? soundId, SoundTrim? trim, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, name, cost, cooldownSeconds, soundMediaId, soundName, volume, cancellationToken);
    Task<SoundRewardResult> PauseAsync(string id, bool paused, CancellationToken cancellationToken = default);
    Task<SoundRewardResult> DeleteAsync(string id, CancellationToken cancellationToken = default);
}

internal interface ITwitchSoundRewardLifecycle
{
    Task RestoreManagedAsync(CancellationToken cancellationToken);
    Task PauseManagedAsync(CancellationToken cancellationToken);
}

internal sealed class TwitchSoundRewards(TwitchAccount account, TwitchApi api, IStudioService studio, IMediaLibrary media, ILogger<TwitchSoundRewards> logger) : ITwitchSoundRewards, ITwitchSoundRewardLifecycle
{
    private readonly SemaphoreSlim _change = new(1, 1);
    private IReadOnlyList<SoundRewardView> _rewards = [];
    private string? _rewardsAccount;

    public IReadOnlyList<SoundRewardView> Rewards => Volatile.Read(ref _rewards);

    internal static string Fingerprint(string clientId) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clientId)));

    public async Task<SoundRewardResult> RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _change.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { return await RefreshCoreAsync(cancellationToken).ConfigureAwait(false); }
        finally { _change.Release(); }
    }

    private async Task<SoundRewardResult> RefreshCoreAsync(CancellationToken cancellationToken)
    {
        var session = account.Session;
        if (session is null)
        {
            Volatile.Write(ref _rewards, []);
            _rewardsAccount = null;
            return SoundRewardResult.Failed("Connect Twitch to manage sound rewards.");
        }

        var accountKey = session.UserId + "|" + Fingerprint(session.ClientId);
        if (_rewardsAccount != accountKey)
        {
            Volatile.Write(ref _rewards, []);
            _rewardsAccount = accountKey;
        }
        var reply = await account.CallAsync(api.GetManageableRewardsAsync, cancellationToken).ConfigureAwait(false);
        if (!SameAccount(session))
        {
            Volatile.Write(ref _rewards, []);
            _rewardsAccount = null;
            return SoundRewardResult.Failed("The Twitch connection changed. Refresh and try again.");
        }
        if (!reply.Ok) return Problem(reply.Kind);
        var mappings = Mappings(session);
        var remote = reply.Value!.Items.ToDictionary(static r => r.Id, StringComparer.Ordinal);
        var views = mappings.Select(mapping => remote.TryGetValue(mapping.RewardId, out var item)
            ? new SoundRewardView(item.Id, item.Title, item.Cost, item.CooldownSeconds, item.Enabled, item.Paused,
                mapping.SoundMediaId, mapping.SoundName, mapping.Volume, false, item.SkipRequestQueue) { SoundId = mapping.SoundId, SoundTrim = mapping.SoundTrim }
            : new SoundRewardView(mapping.RewardId, mapping.SoundName ?? "Sound reward", 0, null, false, true,
                mapping.SoundMediaId, mapping.SoundName, mapping.Volume, true, false) { SoundId = mapping.SoundId, SoundTrim = mapping.SoundTrim }).ToArray();
        Volatile.Write(ref _rewards, views);
        return SoundRewardResult.Ok;
    }

    public async Task<bool?> TitleTakenByOtherAsync(string title, CancellationToken cancellationToken = default)
    {
        var session = account.Session;
        if (session is null) return null;
        var reply = await account.CallAsync(api.GetAllRewardsAsync, cancellationToken).ConfigureAwait(false);
        if (!reply.Ok || !SameAccount(session)) return null;
        var ours = Mappings(session).Select(static m => m.RewardId).ToHashSet(StringComparer.Ordinal);
        return reply.Value!.Items.Any(r => !ours.Contains(r.Id) && SameTitle(r.Title, title));
    }

    internal static bool SameTitle(string? left, string? right) => string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);

    public async Task<SoundRewardResult> AdoptUnmappedAsync(string? rewardId, string title, string soundMediaId, string? soundName, double volume, CancellationToken cancellationToken = default)
        => await AdoptUnmappedAsync(rewardId, title, soundMediaId, soundName, volume, null, null, cancellationToken).ConfigureAwait(false);

    public async Task<SoundRewardResult> AdoptUnmappedAsync(string? rewardId, string title, string soundMediaId, string? soundName, double volume, string? soundId, SoundTrim? trim, CancellationToken cancellationToken = default)
    {
        await _change.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var session = account.Session;
            if (session is null) return SoundRewardResult.Failed("Connect Twitch first.");
            var reply = await account.CallAsync(api.GetManageableRewardsAsync, cancellationToken).ConfigureAwait(false);
            if (!SameAccount(session)) return SoundRewardResult.Failed("The Twitch connection changed. Refresh and try again.");
            if (!reply.Ok) return Problem(reply.Kind);
            var mapped = Mappings(session).Select(static m => m.RewardId).ToHashSet(StringComparer.Ordinal);
            var orphan = reply.Value!.Items.FirstOrDefault(r => !mapped.Contains(r.Id) && (rewardId is null ? SameTitle(r.Title, title) : r.Id == rewardId));
            if (orphan is null) return SoundRewardResult.Ok;
            SaveMapping(session, orphan.Id, soundMediaId, soundName, volume, soundId, trim);
            if (!await studio.FlushAndConfirmAsync().ConfigureAwait(false))
                return SoundRewardResult.Failed("The sound couldn't be saved. Fix the storage problem and try again.");
            await RefreshCoreAsync(cancellationToken).ConfigureAwait(false);
            return SoundRewardResult.Ok with { RewardId = orphan.Id };
        }
        finally { _change.Release(); }
    }

    public async Task<SoundRewardResult> CreateAsync(string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, CancellationToken cancellationToken = default)
        => await CreateAsync(name, cost, cooldownSeconds, soundMediaId, soundName, volume, null, null, cancellationToken).ConfigureAwait(false);

    public async Task<SoundRewardResult> CreateAsync(string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, string? soundId, SoundTrim? trim, CancellationToken cancellationToken = default)
    {
        if (Validate(name, cost, cooldownSeconds, soundMediaId) is { } problem) return SoundRewardResult.Failed(problem);
        if (media.GetPath(soundMediaId) is null) return SoundRewardResult.Failed("The sound file is missing. Choose or import it again.");
        await _change.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var session = account.Session;
            if (session is null) return SoundRewardResult.Failed("Connect Twitch first.");
            var reply = await CallSameAccountAsync(session, (s, ct) => api.CreateRewardAsync(s, new TwitchRewardDetails(name.Trim(), cost, cooldownSeconds), ct), cancellationToken).ConfigureAwait(false);
            if (!reply.Ok)
            {
                var failure = Problem(reply.Kind);
                var refused = reply.Kind.IsRefusal() || reply.Kind is TwitchReplyKind.RateLimited or TwitchReplyKind.NotConnected or TwitchReplyKind.SignInLost;
                return refused
                    ? failure
                    : new SoundRewardResult(false, failure.Error + " Twitch may have created a disabled reward; check Twitch before trying again.", MayHaveBeenMade: true);
            }
            var remote = reply.Value!;
            SoundRewardResult Made(SoundRewardResult result) => result with { RewardId = remote.Id };
            if (!SameAccount(session)) return Made(SoundRewardResult.MadeButFailed("The Twitch connection changed. The new reward is disabled on Twitch; remove it there before trying again."));
            SaveMapping(session, remote.Id, soundMediaId, soundName, volume, soundId, trim);
            if (!await studio.FlushAndConfirmAsync().ConfigureAwait(false))
                return Made(SoundRewardResult.MadeButFailed("The sound couldn't be saved. The reward was left disabled on Twitch; if it disappears after restarting, remove it on Twitch before trying again."));
            if (media.GetPath(soundMediaId) is null)
                return Made(SoundRewardResult.MadeButFailed("The sound file is missing. The reward was left disabled on Twitch; choose another sound before resuming it."));
            var enabled = await CallSameAccountAsync(session, (s, ct) => api.SetRewardAvailabilityAsync(s, remote.Id, true, false, ct), cancellationToken).ConfigureAwait(false);
            var refreshed = await RefreshCoreAsync(cancellationToken).ConfigureAwait(false);
            return Made(enabled.Ok ? WithRefreshWarning(refreshed) : SoundRewardResult.MadeButFailed("The sound was saved, but Twitch didn't confirm the reward was enabled. Refresh and check its status."));
        }
        finally { _change.Release(); }
    }

    public async Task<SoundRewardResult> UpdateAsync(string id, string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, CancellationToken cancellationToken = default)
        => await UpdateAsync(id, name, cost, cooldownSeconds, soundMediaId, soundName, volume, null, null, cancellationToken).ConfigureAwait(false);

    public async Task<SoundRewardResult> UpdateAsync(string id, string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, string? soundId, SoundTrim? trim, CancellationToken cancellationToken = default)
    {
        if (Validate(name, cost, cooldownSeconds, soundMediaId) is { } problem) return SoundRewardResult.Failed(problem);
        if (media.GetPath(soundMediaId) is null) return SoundRewardResult.Failed("The sound file is missing. Choose or import it again.");
        await _change.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var session = account.Session;
            if (session is null || !Mappings(session).Any(r => r.RewardId == id)) return SoundRewardResult.Failed("This reward isn't available for the connected Twitch account.");
            var reply = await CallSameAccountAsync(session, (s, ct) => api.UpdateRewardAsync(s, id, new TwitchRewardDetails(name.Trim(), cost, cooldownSeconds), ct), cancellationToken).ConfigureAwait(false);
            if (!reply.Ok) return Problem(reply.Kind);
            SaveMapping(session, id, soundMediaId, soundName, volume, soundId, trim);
            if (!await studio.FlushAndConfirmAsync().ConfigureAwait(false))
                return SoundRewardResult.Failed("Twitch updated the reward, but the sound couldn't be saved. Fix the storage problem and try again.");
            return WithRefreshWarning(await RefreshCoreAsync(cancellationToken).ConfigureAwait(false));
        }
        finally { _change.Release(); }
    }

    public async Task<SoundRewardResult> PauseAsync(string id, bool paused, CancellationToken cancellationToken = default)
    {
        await _change.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var session = account.Session;
            var mapping = session is null ? null : Mappings(session).FirstOrDefault(r => r.RewardId == id);
            if (session is null || mapping is null) return SoundRewardResult.Failed("This reward isn't available for the connected Twitch account.");
            if (!paused && (mapping.SoundMediaId is null || MediaIds.KindOf(mapping.SoundMediaId) != MediaKind.Audio || media.GetPath(mapping.SoundMediaId) is null))
                return SoundRewardResult.Failed("The sound file is missing. Edit the reward and choose another sound before resuming it.");
            if (!paused && !await studio.FlushAndConfirmAsync().ConfigureAwait(false))
                return SoundRewardResult.Failed("The sound isn't saved yet. Fix the storage problem before enabling the reward.");
            if (!paused && media.GetPath(mapping.SoundMediaId) is null)
                return SoundRewardResult.Failed("The sound file is missing. Edit the reward and choose another sound before resuming it.");
            var reply = await CallSameAccountAsync(session, (s, ct) => api.SetRewardAvailabilityAsync(s, id, true, paused, ct), cancellationToken).ConfigureAwait(false);
            if (!reply.Ok) return Problem(reply.Kind);
            if (mapping.PausedByStreamStudio)
            {
                studio.Update(StudioAreas.Alerts, state =>
                {
                    var current = state.Alerts.SoundRewards.FirstOrDefault(r => r is not null && Matches(r, session) && r.RewardId == id);
                    if (current is not null) current.PausedByStreamStudio = false;
                });
                if (!await studio.FlushAndConfirmAsync().ConfigureAwait(false))
                    return SoundRewardResult.Failed("Twitch changed the reward, but the local change couldn't be saved.");
            }
            return WithRefreshWarning(await RefreshCoreAsync(cancellationToken).ConfigureAwait(false));
        }
        finally { _change.Release(); }
    }

    public async Task PauseManagedAsync(CancellationToken cancellationToken)
    {
        await _change.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var session = account.Session;
            if (session is null) return;
            var reply = await account.CallAsync(api.GetManageableRewardsAsync, cancellationToken).ConfigureAwait(false);
            if (!reply.Ok || !SameAccount(session))
            {
                logger.LogWarning("Twitch sound rewards could not be paused while quitting ({Kind}).", reply.Kind);
                return;
            }

            var managed = Mappings(session).ToDictionary(static reward => reward.RewardId, StringComparer.Ordinal);
            var candidates = reply.Value!.Items.Where(reward => reward.Enabled && !reward.Paused && managed.ContainsKey(reward.Id)).ToArray();
            if (candidates.Length == 0) return;
            var candidateIds = candidates.Select(static reward => reward.Id).ToArray();
            SetPauseMarkers(session, candidateIds, pausedByStreamStudio: true);
            if (!await studio.FlushAndConfirmAsync().ConfigureAwait(false))
            {
                SetPauseMarkers(session, candidateIds, pausedByStreamStudio: false);
                logger.LogWarning("Twitch sound rewards stayed available because their resume markers could not be saved.");
                return;
            }

            var results = await Task.WhenAll(candidates.Select(async reward =>
            {
                var changed = await CallSameAccountAsync(session, (s, ct) => api.SetRewardAvailabilityAsync(s, reward.Id, true, true, ct), cancellationToken).ConfigureAwait(false);
                if (!changed.Ok)
                    logger.LogWarning("Twitch sound reward {RewardId} could not be paused while quitting ({Kind}).", reward.Id, changed.Kind);
                return changed.Ok ? reward.Id : null;
            })).ConfigureAwait(false);
            var paused = results.OfType<string>().ToArray();
            var failed = candidateIds.Except(paused, StringComparer.Ordinal).ToArray();
            if (failed.Length > 0)
            {
                SetPauseMarkers(session, failed, pausedByStreamStudio: false);
                if (!await studio.FlushAndConfirmAsync().ConfigureAwait(false))
                    logger.LogWarning("Failed Twitch sound reward pause markers could not be cleared.");
            }
        }
        finally { _change.Release(); }
    }

    public async Task RestoreManagedAsync(CancellationToken cancellationToken)
    {
        await _change.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var session = account.Session;
            if (session is null) return;
            var marked = Mappings(session).Where(static reward => reward.PausedByStreamStudio).ToDictionary(static reward => reward.RewardId, StringComparer.Ordinal);
            if (marked.Count == 0) return;
            var reply = await account.CallAsync(api.GetManageableRewardsAsync, cancellationToken).ConfigureAwait(false);
            if (!reply.Ok || !SameAccount(session))
            {
                logger.LogWarning("Twitch sound rewards could not be restored when listening resumed ({Kind}).", reply.Kind);
                return;
            }

            var remote = reply.Value!.Items.ToDictionary(static reward => reward.Id, StringComparer.Ordinal);
            var clear = new List<string>();
            foreach (var mapping in marked.Values)
            {
                if (!remote.TryGetValue(mapping.RewardId, out var reward) || !reward.Enabled || !reward.Paused
                    || mapping.SoundMediaId is null || MediaIds.KindOf(mapping.SoundMediaId) != MediaKind.Audio || media.GetPath(mapping.SoundMediaId) is null)
                {
                    clear.Add(mapping.RewardId);
                    continue;
                }

                var changed = await CallSameAccountAsync(session, (s, ct) => api.SetRewardAvailabilityAsync(s, reward.Id, true, false, ct), cancellationToken).ConfigureAwait(false);
                if (changed.Ok) clear.Add(mapping.RewardId);
                else logger.LogWarning("Twitch sound reward {RewardId} could not be restored ({Kind}).", reward.Id, changed.Kind);
            }

            if (clear.Count == 0) return;
            studio.Update(StudioAreas.Alerts, state =>
            {
                foreach (var mapping in state.Alerts.SoundRewards.Where(r => r is not null && Matches(r, session) && clear.Contains(r.RewardId, StringComparer.Ordinal)))
                    mapping.PausedByStreamStudio = false;
            });
            if (!await studio.FlushAndConfirmAsync().ConfigureAwait(false))
                logger.LogWarning("Restored Twitch sound reward markers could not be saved.");
        }
        finally { _change.Release(); }
    }

    public async Task<SoundRewardResult> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        await _change.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var session = account.Session;
            if (session is null || !Mappings(session).Any(r => r.RewardId == id)) return SoundRewardResult.Failed("This reward isn't available for the connected Twitch account.");
            var pause = await CallSameAccountAsync(session, (s, ct) => api.SetRewardAvailabilityAsync(s, id, true, true, ct), cancellationToken).ConfigureAwait(false);
            if (!pause.Ok && pause.Kind != TwitchReplyKind.NotFound) return Problem(pause.Kind);
            if (pause.Ok)
            {
                var pending = await CallSameAccountAsync(session, (s, ct) => api.HasUnfulfilledRedemptionsAsync(s, id, ct), cancellationToken).ConfigureAwait(false);
                if (!pending.Ok || pending.Value!.Any)
                {
                    await RefreshCoreAsync(cancellationToken).ConfigureAwait(false);
                    return SoundRewardResult.Failed(pending.Ok
                        ? "The reward was paused, but Twitch has pending redemptions. Review or refund them on Twitch before deleting it."
                        : "The reward was paused, but Twitch couldn't confirm whether redemptions are pending. Refresh and try again.");
                }
            }
            var reply = await CallSameAccountAsync(session, (s, ct) => api.DeleteRewardAsync(s, id, ct), cancellationToken).ConfigureAwait(false);
            if (!reply.Ok && reply.Kind != TwitchReplyKind.NotFound)
            {
                var failure = Problem(reply.Kind);
                if (pause.Ok) await RefreshCoreAsync(cancellationToken).ConfigureAwait(false);
                return SoundRewardResult.Failed((pause.Ok ? "The reward was paused but not deleted. " : "") + failure.Error);
            }
            studio.Update(StudioAreas.Alerts, state => state.Alerts.SoundRewards.RemoveAll(r => r is not null && Matches(r, session) && r.RewardId == id));
            if (!await studio.FlushAndConfirmAsync().ConfigureAwait(false))
                return SoundRewardResult.Failed("The reward was removed on Twitch, but the local change couldn't be saved.");
            return WithRefreshWarning(await RefreshCoreAsync(cancellationToken).ConfigureAwait(false));
        }
        finally { _change.Release(); }
    }

    private void SaveMapping(TwitchSession session, string id, string mediaId, string? name, double volume, string? soundId, SoundTrim? trim) =>
        studio.Update(StudioAreas.Alerts, state =>
        {
            var mapping = state.Alerts.SoundRewards.FirstOrDefault(r => r is not null && Matches(r, session) && r.RewardId == id);
            if (mapping is null)
            {
                mapping = new SoundReward { BroadcasterId = session.UserId, ClientIdFingerprint = Fingerprint(session.ClientId), RewardId = id };
                state.Alerts.SoundRewards.Add(mapping);
            }
            mapping.SoundMediaId = mediaId;
            mapping.SoundId = soundId;
            mapping.SoundTrim = trim;
            mapping.SoundName = name;
            mapping.Volume = volume;
        });

    private void SetPauseMarkers(TwitchSession session, IReadOnlyCollection<string> ids, bool pausedByStreamStudio) =>
        studio.Update(StudioAreas.Alerts, state =>
        {
            foreach (var mapping in state.Alerts.SoundRewards.Where(r => r is not null && Matches(r, session) && ids.Contains(r.RewardId)))
                mapping.PausedByStreamStudio = pausedByStreamStudio;
        });

    private SoundReward[] Mappings(TwitchSession session) =>
        [.. studio.Current.Alerts.SoundRewards.Where(r => r is not null && Matches(r, session))];

    private static bool Matches(SoundReward reward, TwitchSession session) =>
        reward.BroadcasterId == session.UserId && reward.ClientIdFingerprint == Fingerprint(session.ClientId);

    private bool SameAccount(TwitchSession session) => account.Session is { } current && SameAccount(session, current);

    /// <summary>Calls Twitch only while she's still connected as <paramref name="session"/>'s account; otherwise nothing is sent and the answer is NotConnected.</summary>
    private Task<TwitchReply<T>> CallSameAccountAsync<T>(TwitchSession session, Func<TwitchSession, CancellationToken, Task<TwitchReply<T>>> call, CancellationToken cancellationToken) where T : class =>
        account.CallAsync((current, ct) => SameAccount(session, current) ? call(current, ct) : Task.FromResult(TwitchReply<T>.Of(TwitchReplyKind.NotConnected)), cancellationToken);

    private static bool SameAccount(TwitchSession left, TwitchSession right) => left.UserId == right.UserId && left.ClientId == right.ClientId;

    private static string? Validate(string name, int cost, int? cooldown, string mediaId)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 45) return "Enter a reward name of up to 45 characters.";
        if (cost is < 1 or > 1_000_000_000) return "Choose a point cost between 1 and 1,000,000,000.";
        if (cooldown is < 60) return "The cooldown must be at least 60 seconds.";
        if (MediaIds.KindOf(mediaId) != MediaKind.Audio) return "Choose a sound first.";
        return null;
    }

    private static SoundRewardResult WithRefreshWarning(SoundRewardResult refresh) =>
        refresh.Success ? SoundRewardResult.Ok : new SoundRewardResult(true, Warning: "The change succeeded, but the reward list couldn't be refreshed. Refresh before making another change.");

    private SoundRewardResult Problem(TwitchReplyKind kind)
    {
        logger.LogInformation("Twitch sound reward request failed ({Kind}).", kind);
        return SoundRewardResult.Failed(kind switch
        {
            TwitchReplyKind.NotConnected or TwitchReplyKind.SignInLost => "Connect Twitch again and try again.",
            TwitchReplyKind.Unauthorized => "Connect Twitch again and approve permission to manage rewards.",
            TwitchReplyKind.Forbidden => "Twitch didn't allow this. Channel point rewards require an Affiliate or Partner channel.",
            TwitchReplyKind.Offline => "Twitch couldn't be reached. Check your connection and try again.",
            TwitchReplyKind.RateLimited or TwitchReplyKind.ServerError => "Twitch is busy. Wait a moment and try again.",
            TwitchReplyKind.BadRequest => "Twitch didn't accept that reward. Check its name and cost; channels can have up to 50 rewards.",
            _ => "Twitch didn't confirm the change. Refresh the rewards before trying again.",
        });
    }
}
