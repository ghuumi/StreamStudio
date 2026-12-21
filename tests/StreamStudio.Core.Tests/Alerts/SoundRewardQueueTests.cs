using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StreamStudio.Core.Alerts;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Tests.Alerts;

public sealed class SoundRewardQueueTests
{
    [Fact]
    public async Task Reward_waits_for_confirmed_complete_playback_without_using_the_generic_rule()
    {
        var (studio, reward) = Setup();
        var playback = new Playback();
        var time = new FakeTimeProvider();
        using var queue = new AlertQueue(studio, new RecordingEvents(), time, NullLogger<AlertQueue>.Instance, playback);
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        Assert.Equal(AlertAddResult.Queued, queue.AddSoundReward(Event(), reward, value => result.TrySetResult(value)));
        Assert.Equal(reward.SoundMediaId, playback.Media);
        Assert.Equal(0.4, playback.Volume, 5);
        time.Advance(TimeSpan.FromMinutes(1));
        Assert.NotNull(queue.Status.Playing);
        Assert.False(result.Task.IsCompleted);

        playback.Completion.TrySetResult(true);
        Assert.True(await result.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Null(queue.Status.Playing);
    }

    [Fact]
    public async Task Reward_sends_the_saved_trim_and_a_linked_sound_uses_its_current_trim()
    {
        var (studio, reward) = Setup();
        reward.SoundTrim = new SoundTrim { StartSeconds = 1, EndSeconds = 2 };
        var playback = new Playback();
        using var queue = new AlertQueue(studio, new RecordingEvents(), new FakeTimeProvider(), NullLogger<AlertQueue>.Instance, playback);
        queue.AddSoundReward(Event(), reward);
        Assert.Equal((1d, 2d), (playback.Trim!.StartSeconds, playback.Trim.EndSeconds!.Value));

        reward.SoundId = "linked";
        studio.Change(s => s.Soundboards[0].Sounds.Add(new SoundItem { Id = "linked", MediaId = reward.SoundMediaId!, Trim = new SoundTrim { StartSeconds = 3 } }));
        using var next = new AlertQueue(studio, new RecordingEvents(), new FakeTimeProvider(), NullLogger<AlertQueue>.Instance, playback);
        next.AddSoundReward(Event(), reward);
        Assert.Equal((3d, (double?)null), (playback.Trim!.StartSeconds, playback.Trim.EndSeconds));
    }

    [Fact]
    public async Task Skipping_a_reward_leaves_it_unfulfilled()
    {
        var (studio, reward) = Setup();
        var playback = new Playback();
        using var queue = new AlertQueue(studio, new RecordingEvents(), new FakeTimeProvider(), NullLogger<AlertQueue>.Instance, playback);
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.AddSoundReward(Event(), reward, value => result.TrySetResult(value));

        queue.Skip();

        Assert.False(await result.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(playback.Token.IsCancellationRequested);
        playback.Completion.TrySetResult(true);
        Assert.False(await result.Task);
    }

    [Fact]
    public async Task Failed_playback_and_disabling_rewards_leave_redemptions_pending()
    {
        var (studio, reward) = Setup();
        var playback = new Playback();
        using var queue = new AlertQueue(studio, new RecordingEvents(), new FakeTimeProvider(), NullLogger<AlertQueue>.Instance, playback);
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.AddSoundReward(Event(), reward, value => result.TrySetResult(value));

        studio.Change(s => s.Alerts.SoundRewardsEnabled = false);

        Assert.False(await result.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(playback.Token.IsCancellationRequested);
        Assert.Equal(AlertAddResult.Off, queue.AddSoundReward(Event(), reward));
    }

    [Fact]
    public async Task Failed_playback_does_not_count_as_success()
    {
        var (studio, reward) = Setup();
        var playback = new Playback();
        using var queue = new AlertQueue(studio, new RecordingEvents(), new FakeTimeProvider(), NullLogger<AlertQueue>.Instance, playback);
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.AddSoundReward(Event(), reward, value => result.TrySetResult(value));
        playback.Completion.TrySetResult(false);
        Assert.False(await result.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Timeout_and_clearing_waiting_rewards_never_confirm_playback()
    {
        var (studio, reward) = Setup();
        var playback = new Playback();
        var time = new FakeTimeProvider();
        using var queue = new AlertQueue(studio, new RecordingEvents(), time, NullLogger<AlertQueue>.Instance, playback);
        var playing = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Assert.Equal(AlertAddResult.Queued, queue.AddSoundReward(Event(), reward, value => playing.TrySetResult(value)));
        Assert.Equal(AlertAddResult.Queued, queue.AddSoundReward(Event(), reward, value => waiting.TrySetResult(value)));

        queue.ClearWaiting();
        Assert.False(await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        time.Advance(AlertQueue.RewardSoundLimit);
        Assert.False(await playing.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(playback.Token.IsCancellationRequested);
    }

    [Fact]
    public async Task Stream_end_cancels_real_rewards_but_keeps_manual_tests()
    {
        var (studio, reward) = Setup();
        var playback = new Playback();
        using var queue = new AlertQueue(studio, new RecordingEvents(), new FakeTimeProvider(), NullLogger<AlertQueue>.Instance, playback);
        var playing = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Assert.Equal(AlertAddResult.Queued, queue.AddSoundReward(Event(), reward, value => playing.TrySetResult(value)));
        Assert.Equal(AlertAddResult.Queued, queue.AddSoundReward(Event(), reward, value => waiting.TrySetResult(value)));
        var test = Event() with { Test = true };
        Assert.Equal(AlertAddResult.Queued, queue.AddSoundReward(test, reward));

        queue.CancelSoundRewards();

        Assert.False(await playing.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(playback.Token.IsCancellationRequested);
        Assert.Equal(1, queue.Status.Waiting);
    }

    [Fact]
    public async Task Reward_stickers_show_only_when_the_sound_really_starts()
    {
        var (studio, reward) = Setup();
        var started = new RecordingEvents();
        using var good = new AlertQueue(studio, started, new FakeTimeProvider(), NullLogger<AlertQueue>.Instance, new Playback());
        good.AddSoundReward(Event(), reward);
        Assert.Equal(1, started.StickerTriggers);

        var failed = new RecordingEvents();
        var playback = new Playback { Starts = false };
        using var bad = new AlertQueue(studio, failed, new FakeTimeProvider(), NullLogger<AlertQueue>.Instance, playback);
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        bad.AddSoundReward(Event(), reward, value => result.TrySetResult(value));
        Assert.False(await result.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(0, failed.StickerTriggers);
    }

    [Fact]
    public void Full_queue_rejects_reward_without_playing_it()
    {
        var (studio, reward) = Setup();
        using var queue = new AlertQueue(studio, new RecordingEvents(), new FakeTimeProvider(), NullLogger<AlertQueue>.Instance, new Playback());
        queue.SetPaused(true);
        for (var i = 0; i < AlertQueue.MaxWaiting; i++)
            Assert.Equal(AlertAddResult.Queued, queue.AddSoundReward(Event(), reward));
        Assert.Equal(AlertAddResult.TooMany, queue.AddSoundReward(Event(), reward));
        Assert.Equal(AlertQueue.MaxWaiting, queue.Status.Waiting);
    }

    private static (AlertStudio Studio, SoundReward Reward) Setup()
    {
        var state = StudioService.Normalize(StudioState.CreateDefault());
        state.Alerts.Enabled = true;
        state.Alerts.SoundRewardsEnabled = true;
        state.Alerts.Rule(AlertKind.Redemption)!.Enabled = false;
        state.MasterVolume = 0.5;
        var reward = new SoundReward { RewardId = "reward", SoundMediaId = MediaIds.New(".wav"), Volume = 0.8 };
        state.Alerts.SoundRewards.Add(reward);
        return (new AlertStudio(state), reward);
    }

    private static AlertEvent Event() => new(AlertKind.Redemption, "Viewer") { Reward = "Bell", RewardId = "reward", RedemptionId = "redemption" };

    private sealed class Playback : IConfirmedSoundPlayback
    {
        public TaskCompletionSource<bool> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string? Media { get; private set; }
        public double Volume { get; private set; }
        public CancellationToken Token { get; private set; }
        public SoundTrim? Trim { get; private set; }
        public bool Starts { get; set; } = true;
        public Task<bool> PlayAsync(string id, string mediaId, double volume, CancellationToken cancellationToken, Action? started = null)
            => PlayAsync(id, mediaId, volume, cancellationToken, started, null);
        public Task<bool> PlayAsync(string id, string mediaId, double volume, CancellationToken cancellationToken, Action? started, SoundTrim? trim)
        {
            Media = mediaId;
            Volume = volume;
            Token = cancellationToken;
            Trim = trim;
            if (!Starts) return Task.FromResult(false);
            started?.Invoke();
            return Completion.Task.WaitAsync(cancellationToken);
        }
    }
}
