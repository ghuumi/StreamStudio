using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Alerts;

public enum AlertAddResult
{
    /// <summary>It plays now, or when its turn comes (a test goes ahead of the alerts waiting).</summary>
    Queued,

    /// <summary>Alerts, or this kind of alert, are off.</summary>
    Off,

    /// <summary>It's under her minimum for this kind.</summary>
    BelowMinimum,

    /// <summary>This kind has no sound and no popup, so there's nothing to play.</summary>
    NothingToShow,

    /// <summary>Too many came in at once (a flood of follows, or a long line already waiting), so it was skipped.</summary>
    TooMany,
}

/// <summary>An alert that played or is waiting, for the Recent alerts list. Kept in memory only: never saved or logged.</summary>
public sealed record AlertHistoryItem(string Id, AlertKind Kind, string Text, DateTimeOffset At, bool Test);

/// <summary>What the alert queue is doing, for the Alerts page.</summary>
/// <param name="Playing">The alert on stream now, or null.</param>
/// <param name="Waiting">Alerts waiting for their turn.</param>
/// <param name="Skipped">Alerts skipped since Stream Studio started because too many came in at once.</param>
public sealed record AlertQueueStatus(AlertHistoryItem? Playing, int Waiting, bool Paused, int Skipped)
{
    public static AlertQueueStatus Idle { get; } = new(null, 0, false, 0);
}

/// <summary>
/// Plays alerts one at a time, in the order they came, with a short quiet gap between them. An alert's sound stops when
/// its time is up, so it can't play into the gap or over the next alert. A test or a replay goes ahead of the alerts waiting.
/// <see cref="INotifyChanged.Changed"/> is raised on any thread when <see cref="Status"/> or <see cref="Recent"/> changes.
/// </summary>
public interface IAlertQueue : INotifyChanged
{
    AlertQueueStatus Status { get; }

    /// <summary>The latest alerts, newest first.</summary>
    IReadOnlyList<AlertHistoryItem> Recent { get; }

    AlertAddResult Add(AlertEvent alert);

    /// <summary>
    /// Plays a made-up alert of this kind with her settings, even while alerts or this kind are off or paused. It goes
    /// ahead of the alerts waiting; the alert on stream and the gap after it still finish first.
    /// </summary>
    AlertAddResult Test(AlertKind kind);

    /// <summary>Queues a reward sound. The callback reports confirmed playback, never just delivery.</summary>
    AlertAddResult AddSoundReward(AlertEvent alert, SoundReward reward, Action<bool>? completed = null) => AlertAddResult.Off;

    /// <summary>
    /// Plays a recent alert again. Like a test, it goes ahead of the alerts waiting and plays even while paused.
    /// False when it's no longer in the list.
    /// </summary>
    bool Replay(string historyId);

    /// <summary>Takes the alert on stream off now and stops its sound; the next one follows after the gap.</summary>
    void Skip();

    /// <summary>Drops every alert that's waiting. The one on stream finishes.</summary>
    void ClearWaiting();

    /// <summary>Stops and drops real sound rewards when a stream ends. Manual tests and other alerts remain.</summary>
    void CancelSoundRewards() { }

    /// <summary>Paused: alerts keep coming in and wait; only tests and replays play.</summary>
    void SetPaused(bool paused);
}

internal sealed class AlertQueue : IAlertQueue, IDisposable
{
    internal const int MaxWaiting = 30;

    /// <summary>How long a reward sound may hold up the alerts behind it when the overlay never says it finished.</summary>
    internal static readonly TimeSpan RewardSoundLimit = TimeSpan.FromMinutes(15);
    internal const int MaxRecent = 20;

    /// <summary>Follow bots can send hundreds of follows a minute: past this many in a minute, follow alerts are skipped.</summary>
    internal const int FollowsPerMinute = 15;

    internal static readonly TimeSpan FollowWindow = TimeSpan.FromMinutes(1);

    private readonly IStudioStateProvider _studio;
    private readonly IStudioEvents _events;
    private readonly TimeProvider _time;
    private readonly ILogger<AlertQueue> _logger;
    private readonly IConfirmedSoundPlayback? _confirmedSound;
    private readonly Lock _gate = new();
    private readonly List<Entry> _waiting = [];
    private readonly List<Entry> _recent = [];
    private readonly Queue<DateTimeOffset> _follows = new();
    private readonly Queue<Action> _outbox = new();
    private Entry? _playing;
    private ITimer? _timer;
    private int _turn;
    private bool _resting;
    private bool _paused;
    private int _skipped;
    private bool _draining;
    private bool _disposed;
    private CancellationTokenSource? _soundStop;

    public AlertQueue(IStudioStateProvider studio, IStudioEvents events, TimeProvider time, ILogger<AlertQueue> logger, IConfirmedSoundPlayback? confirmedSound = null)
    {
        ArgumentNullException.ThrowIfNull(studio);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);
        _studio = studio;
        _events = events;
        _time = time;
        _logger = logger;
        _confirmedSound = confirmedSound;
        _studio.Changed += OnStudioChanged;
    }

    public AlertQueueStatus Status
    {
        get
        {
            lock (_gate) return new AlertQueueStatus(_playing?.Item, _waiting.Count, _paused, _skipped);
        }
    }

    public IReadOnlyList<AlertHistoryItem> Recent
    {
        get
        {
            lock (_gate) return [.. _recent.Select(static entry => entry.Item)];
        }
    }

    public event EventHandler? Changed;

    public AlertAddResult Add(AlertEvent alert)
    {
        ArgumentNullException.ThrowIfNull(alert);
        var state = _studio.Current;
        var alerts = state.Alerts;
        var rule = alerts?.Rule(alert.Kind);
        if (alerts is null || rule is null) return AlertAddResult.Off;
        if (!alert.Test && (!alerts.Enabled || !rule.Enabled)) return AlertAddResult.Off;
        if (!alert.Test && rule.Minimum > 0 && AlertCatalog.Of(alert.Kind).MinimumLabel is not null && alert.Amount < rule.Minimum) return AlertAddResult.BelowMinimum;

        var show = Build(alert, rule, alerts, state.MasterVolume) with
        {
            Trim = SoundTrim.For(state, rule.SoundMediaId, rule.SoundTrim, rule.SoundId),
        };
        if (!show.ShowPopup && show.SoundMediaId is null && rule.Stickers is null) return AlertAddResult.NothingToShow;

        var now = _time.GetUtcNow();
        var result = AlertAddResult.Queued;
        lock (_gate)
        {
            if (_disposed) return AlertAddResult.Off;
            if (!alert.Test && alert.Kind == AlertKind.Follow)
            {
                while (_follows.Count > 0 && now - _follows.Peek() >= FollowWindow) _follows.Dequeue();
                if (_follows.Count >= FollowsPerMinute) result = SkipLocked(alert.Kind);
                else _follows.Enqueue(now);
            }

            if (result == AlertAddResult.Queued && _waiting.Count >= MaxWaiting) result = SkipLocked(alert.Kind);
            if (result == AlertAddResult.Queued)
            {
                var entry = new Entry(new AlertHistoryItem(show.Id, alert.Kind, show.Text, now, alert.Test), show);
                _waiting.Add(entry);
                _recent.Insert(0, entry);
                if (_recent.Count > MaxRecent) _recent.RemoveAt(_recent.Count - 1);
                StartNextLocked();
            }
        }

        Drain();
        RaiseChanged();
        return result;
    }

    public AlertAddResult Test(AlertKind kind) => Add(Sample(kind));

    public AlertAddResult AddSoundReward(AlertEvent alert, SoundReward reward, Action<bool>? completed = null)
    {
        ArgumentNullException.ThrowIfNull(alert);
        ArgumentNullException.ThrowIfNull(reward);
        var state = _studio.Current;
        if (!alert.Test && state.Alerts is not { Enabled: true, SoundRewardsEnabled: true }) return AlertAddResult.Off;
        if (reward.SoundMediaId is null || MediaIds.KindOf(reward.SoundMediaId) != MediaKind.Audio || _confirmedSound is null) return AlertAddResult.NothingToShow;
        var show = new AlertShow(Guid.NewGuid().ToString("N"), AlertKind.Redemption, false, AlertText.Fill("{name} redeemed {reward}!", alert),
            null, null, MediaKind.Image, reward.SoundMediaId, Clamp01(reward.Volume * state.MasterVolume),
                        (state.Alerts?.Box ?? new AlertSettings().Box).Clone(), RewardSoundLimit, alert.Test)
        { Trim = SoundTrim.For(state, reward.SoundMediaId, reward.SoundTrim, reward.SoundId) };
        lock (_gate)
        {
            if (_disposed) return AlertAddResult.Off;
            if (_waiting.Count >= MaxWaiting) return SkipLocked(alert.Kind);
            var entry = new Entry(new AlertHistoryItem(show.Id, alert.Kind, show.Text, _time.GetUtcNow(), alert.Test), show, reward.RewardId, completed);
            _waiting.Add(entry);
            _recent.Insert(0, entry);
            if (_recent.Count > MaxRecent) _recent.RemoveAt(_recent.Count - 1);
            StartNextLocked();
        }

        Drain();
        RaiseChanged();
        return AlertAddResult.Queued;
    }

    public bool Replay(string historyId)
    {
        lock (_gate)
        {
            if (_disposed) return false;
            var entry = _recent.FirstOrDefault(e => string.Equals(e.Item.Id, historyId, StringComparison.Ordinal));
            if (entry is null) return false;
            if (_waiting.Count >= MaxWaiting) return false;
            var id = StudioIds.New();
            _waiting.Add(new Entry(entry.Item with { Id = id, At = _time.GetUtcNow() }, entry.Show with { Id = id, Test = true }, entry.RewardId));
            StartNextLocked();
        }

        Drain();
        RaiseChanged();
        return true;
    }

    public void Skip()
    {
        lock (_gate)
        {
            if (_disposed || _playing is null) return;
            EndPlayingLocked();
        }

        Drain();
        RaiseChanged();
    }

    public void ClearWaiting()
    {
        lock (_gate)
        {
            if (_disposed || _waiting.Count == 0) return;
            foreach (var entry in _waiting)
                if (entry.Completed is { } completed) _outbox.Enqueue(() => completed(false));
            _waiting.Clear();
        }

        Drain();
        RaiseChanged();
    }

    public void CancelSoundRewards()
    {
        bool changed;
        lock (_gate)
        {
            if (_disposed) return;
            var removed = _waiting.Where(static entry => entry.RewardId is not null && !entry.Show.Test).ToArray();
            foreach (var entry in removed)
                if (entry.Completed is { } completed) _outbox.Enqueue(() => completed(false));
            changed = _waiting.RemoveAll(entry => removed.Contains(entry)) > 0;
            if (_playing is { RewardId: not null } playing && !playing.Show.Test)
            {
                EndPlayingLocked();
                changed = true;
            }
        }

        Drain();
        if (changed) RaiseChanged();
    }

    public void SetPaused(bool paused)
    {
        lock (_gate)
        {
            if (_disposed || _paused == paused) return;
            _paused = paused;
            StartNextLocked();
        }

        Drain();
        RaiseChanged();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _turn++;
            _soundStop?.Cancel();
            _soundStop?.Dispose();
            _soundStop = null;
            _timer?.Dispose();
            _timer = null;
            _waiting.Clear();
        }

        _studio.Changed -= OnStudioChanged;
    }

    /// <summary>A made-up alert of each kind, so she can see and hear it before a real one comes.</summary>
    internal static AlertEvent Sample(AlertKind kind) => kind switch
    {
        AlertKind.Resubscribe => new AlertEvent(kind, "TestViewer") { Amount = 12, Tier = "1", Message = "This is a test resub message!", Test = true },
        AlertKind.GiftSubs => new AlertEvent(kind, "TestViewer") { Amount = 5, Tier = "1", Test = true },
        AlertKind.Cheer => new AlertEvent(kind, "TestViewer") { Amount = 100, Message = "This is a test cheer!", Test = true },
        AlertKind.Raid => new AlertEvent(kind, "TestStreamer") { Amount = 25, Test = true },
        AlertKind.Redemption => new AlertEvent(kind, "TestViewer") { Reward = "Hydrate", Message = "Drink some water", Test = true },
        AlertKind.HypeTrainStart => new AlertEvent(kind, string.Empty) { Amount = 1, Test = true },
        AlertKind.HypeTrainEnd => new AlertEvent(kind, string.Empty) { Amount = 3, Test = true },
        AlertKind.Charity => new AlertEvent(kind, "TestViewer") { Amount = 5, AmountText = "5.00 USD", Charity = "Test Charity", Test = true },
        _ => new AlertEvent(kind, "TestViewer") { Tier = "1", Test = true },
    };

    /// <summary>The alert as the overlay shows it, from her rule for its kind.</summary>
    internal static AlertShow Build(AlertEvent alert, AlertRule rule, AlertSettings alerts, double masterVolume)
    {
        var info = AlertCatalog.Of(alert.Kind);
        var message = rule.ShowPopup && rule.ShowMessage && info.HasMessage && AlertText.Clean(alert.Message, AlertText.MaxMessageLength) is { Length: > 0 } words
            ? words
            : null;
        var sound = MediaIds.IsValid(rule.SoundMediaId) ? rule.SoundMediaId : null;
        var image = rule.ShowPopup && MediaIds.IsValid(rule.ImageMediaId) ? rule.ImageMediaId : null;
        var volume = Clamp01(Clamp01(rule.Volume) * Clamp01(masterVolume));
        var seconds = Math.Clamp(rule.Seconds, StudioService.MinAlertSeconds, StudioService.MaxAlertSeconds);
        var box = (alerts.Box ?? new AlertSettings().Box).Clone();
        return new AlertShow(
            StudioIds.New(),
            alert.Kind,
            rule.ShowPopup,
            AlertText.Fill(rule.Text, alert),
            message,
            image,
            rule.ImageKind == MediaKind.Video ? MediaKind.Video : MediaKind.Image,
            sound,
            volume,
            box,
            TimeSpan.FromSeconds(seconds),
            alert.Test) { Trim = rule.SoundTrim?.Normalized() };
    }

    // Under _gate.
    private AlertAddResult SkipLocked(AlertKind kind)
    {
        _skipped++;
        _outbox.Enqueue(() => _logger.LogInformation("Alerts: a {Kind} alert was skipped because too many came in at once.", kind));
        return AlertAddResult.TooMany;
    }

    // Under _gate. Starts the next alert when nothing is on stream and the gap is over. A test or a replay goes first
    // (the oldest first), then the real alerts in the order they came; while paused, only tests and replays play.
    private void StartNextLocked()
    {
        if (_disposed || _playing is not null || _resting) return;
        while (true)
        {
            var index = _waiting.FindIndex(static entry => entry.Show.Test);
            if (index < 0 && !_paused && _waiting.Count > 0) index = 0;
            if (index < 0) return;
            var entry = _waiting[index];
            _waiting.RemoveAt(index);

            // Turned off while it waited: it doesn't play.
            if (!entry.Show.Test && !StillOn(entry))
            {
                if (entry.Completed is { } completed) _outbox.Enqueue(() => completed(false));
                continue;
            }

            _playing = entry;
            var turn = ++_turn;
            _timer?.Dispose();
            _timer = _time.CreateTimer(static state => OnTimer(state!), new TimerState(this, turn), entry.Show.Duration, Timeout.InfiniteTimeSpan);
            var show = entry.Show;
            var stickers = entry.RewardId is not null
                ? _studio.Current.Alerts?.SoundRewards.FirstOrDefault(r => r?.RewardId == entry.RewardId)?.Stickers
                : _studio.Current.Alerts?.Rule(show.Kind)?.Stickers;
            if (entry.RewardId is not null)
            {
                _soundStop = new CancellationTokenSource();
                var token = _soundStop.Token;
                // The stickers go with the sound: they show only once the sound has really started.
                _outbox.Enqueue(() => _ = PlayRewardAsync(entry, turn, token, stickers));
            }
            else _outbox.Enqueue(() =>
            {
                _logger.LogDebug("Alerts: a {Kind} alert plays.", show.Kind);
                _events.ShowAlert(show);
                _events.TriggerStickers(stickers);
            });
            return;
        }
    }

    // Under _gate. The alert on stream comes off and its sound stops, so a sound longer than the alert's time can't play
    // into the gap or over the next alert. Then the gap starts.
    private void EndPlayingLocked(bool succeeded = false)
    {
        var entry = _playing!;
        var id = entry.Show.Id;
        if (entry.Completed is { } completed) _outbox.Enqueue(() => completed(succeeded));
        _soundStop?.Cancel();
        _soundStop?.Dispose();
        _soundStop = null;
        _playing = null;
        _outbox.Enqueue(() => _events.EndAlert(id, stopSound: true));
        var gap = TimeSpan.FromSeconds(Math.Clamp(_studio.Current.Alerts?.GapSeconds ?? 1, 0, StudioService.MaxAlertGapSeconds));
        var turn = ++_turn;
        _timer?.Dispose();
        _timer = null;
        if (gap <= TimeSpan.Zero)
        {
            StartNextLocked();
            return;
        }

        _resting = true;
        _timer = _time.CreateTimer(static state => OnTimer(state!), new TimerState(this, turn), gap, Timeout.InfiniteTimeSpan);
    }

    private static void OnTimer(object state)
    {
        var (queue, turn) = (TimerState)state;
        queue.Tick(turn);
    }

    private void Tick(int turn)
    {
        lock (_gate)
        {
            if (_disposed || turn != _turn) return;
            if (_playing is not null)
            {
                EndPlayingLocked();
            }
            else if (_resting)
            {
                _resting = false;
                _timer?.Dispose();
                _timer = null;
                StartNextLocked();
            }
        }

        Drain();
        RaiseChanged();
    }

    private async Task PlayRewardAsync(Entry entry, int turn, CancellationToken token, StickerTrigger? stickers)
    {
        var success = false;
        try
        {
            success = await _confirmedSound!.PlayAsync(entry.Show.Id, entry.Show.SoundMediaId!, entry.Show.Volume, token, () => _events.TriggerStickers(stickers), entry.Show.Trim).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "A reward sound could not be played.");
        }

        lock (_gate)
        {
            if (_disposed || turn != _turn || _playing != entry) return;
            EndPlayingLocked(success);
        }

        Drain();
        RaiseChanged();
    }

    private bool StillOn(Entry entry)
    {
        var alerts = _studio.Current.Alerts;
        return alerts is { Enabled: true } && (entry.RewardId is not null
            ? alerts.SoundRewardsEnabled && alerts.SoundRewards.Any(reward => reward?.RewardId == entry.RewardId)
            : alerts.Rule(entry.Show.Kind) is { Enabled: true });
    }

    private void OnStudioChanged(object? sender, StudioChangedEventArgs e)
    {
        if (e.Area is not (StudioAreas.Alerts or StudioAreas.All)) return;
        bool changed;
        lock (_gate)
        {
            if (_disposed) return;
            var removed = _waiting.Where(entry => !entry.Show.Test && !StillOn(entry)).ToArray();
            foreach (var entry in removed)
                if (entry.Completed is { } completed) _outbox.Enqueue(() => completed(false));
            changed = _waiting.RemoveAll(entry => removed.Contains(entry)) > 0;
            if (_playing is { RewardId: not null } playing && !playing.Show.Test && !StillOn(playing))
            {
                EndPlayingLocked();
                changed = true;
            }
        }

        Drain();
        if (changed) RaiseChanged();
    }

    /// <summary>Runs what the queue decided, in the order it decided it, on one thread at a time.</summary>
    private void Drain()
    {
        lock (_gate)
        {
            if (_draining) return;
            _draining = true;
        }

        while (true)
        {
            Action next;
            lock (_gate)
            {
                if (_outbox.Count == 0)
                {
                    _draining = false;
                    return;
                }

                next = _outbox.Dequeue();
            }

            try
            {
                next();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Alerts: the overlay couldn't take an alert.");
            }
        }
    }

    private void RaiseChanged() => SafeEvents.Raise(Changed, this, _logger, LogLevel.Debug, "Something that shows the alert queue couldn't update.");

    private static double Clamp01(double value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);

    private sealed record Entry(AlertHistoryItem Item, AlertShow Show, string? RewardId = null, Action<bool>? Completed = null);

    private sealed record TimerState(AlertQueue Queue, int Turn);
}
