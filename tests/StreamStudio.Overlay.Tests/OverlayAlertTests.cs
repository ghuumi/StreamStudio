using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using StreamStudio.Core.Alerts;
using StreamStudio.Core.Studio;

namespace StreamStudio.Overlay.Tests;

/// <summary>
/// Alerts on the overlay (0.12.0): the popup goes to the stream page and the in-app preview; the sound goes where
/// soundboard sounds go (on stream, or only in the app), under the alert's id so skipping it stops it.
/// </summary>
public sealed class OverlayAlertTests
{
    private const string Sound = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
    private const string Picture = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.gif";
    private const string Id = "abc123def456";

    [Fact]
    public async Task The_popup_goes_on_stream_and_into_the_preview_and_the_sound_plays_on_stream()
    {
        using var fx = new OverlayFixture();
        var preview = new List<string>();
        var audio = new List<string>();
        using var previewSub = fx.Feed.SubscribePreview(m => { lock (preview) preview.Add(m); return ValueTask.CompletedTask; });
        using var audioSub = fx.Feed.SubscribePreviewAudio(m => { lock (audio) audio.Add(m); return ValueTask.CompletedTask; });
        await using var page = new TestWebSocket();
        var run = fx.Hub.AcceptWebSocketAsync(page, CancellationToken.None);
        await UntilAsync(() => page.Sent.Count > 0);

        fx.Events.ShowAlert(Show(popup: true, sound: Sound, picture: Picture));
        await UntilAsync(() => Of(page.Sent, "alert").Count == 1 && Of(page.Sent, "sound").Count == 1);

        var popup = Json(Of(page.Sent, "alert").Single());
        Assert.Equal(Id, popup.GetProperty("id").GetString());
        Assert.Equal("cheer", popup.GetProperty("kind").GetString());
        Assert.Equal("Ann cheered 100 bits!", popup.GetProperty("text").GetString());
        Assert.Equal("great stream", popup.GetProperty("message").GetString());
        Assert.Equal(Picture, popup.GetProperty("mediaId").GetString());
        Assert.Equal("image", popup.GetProperty("mediaKind").GetString());
        Assert.Equal(6000, popup.GetProperty("durationMs").GetInt64());
        var box = popup.GetProperty("box");
        Assert.Equal((40d, 50d, 600d, 230d), (box.GetProperty("x").GetDouble(), box.GetProperty("y").GetDouble(), box.GetProperty("width").GetDouble(), box.GetProperty("height").GetDouble()));

        var sound = Json(Of(page.Sent, "sound").Single());
        Assert.Equal(Id, sound.GetProperty("playId").GetString());
        Assert.Equal(Sound, sound.GetProperty("mediaId").GetString());
        Assert.Equal(0.4, sound.GetProperty("volume").GetDouble(), 6);

        lock (preview)
        {
            Assert.Single(Of(preview, "alert"));
            Assert.Empty(Of(preview, "sound"));
        }

        lock (audio) Assert.Empty(audio);

        fx.Events.EndAlert(Id, stopSound: true);
        await UntilAsync(() => Of(page.Sent, "alertEnd").Count == 1);
        var end = Json(Of(page.Sent, "alertEnd").Single());
        Assert.Equal(Id, end.GetProperty("id").GetString());
        Assert.True(end.GetProperty("stopSound").GetBoolean());
        lock (preview) Assert.Single(Of(preview, "alertEnd"));
        lock (audio) Assert.Single(Of(audio, "alertEnd"));

        await page.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        await run.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void With_sounds_only_in_her_headphones_the_sound_plays_in_the_app_and_the_popup_still_goes_on_stream()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.SoundsOnStream = false);
        var preview = new List<string>();
        var audio = new List<string>();
        using var previewSub = fx.Feed.SubscribePreview(m => { lock (preview) preview.Add(m); return ValueTask.CompletedTask; });
        using var audioSub = fx.Feed.SubscribePreviewAudio(m => { lock (audio) audio.Add(m); return ValueTask.CompletedTask; });

        fx.Events.ShowAlert(Show(popup: true, sound: Sound, picture: null));

        lock (audio) Assert.Equal(Id, Json(Of(audio, "sound").Single()).GetProperty("playId").GetString());
        lock (preview)
        {
            var popup = Json(Of(preview, "alert").Single());
            Assert.Equal(JsonValueKind.Null, popup.GetProperty("mediaId").ValueKind);
            Assert.Equal(JsonValueKind.Null, popup.GetProperty("mediaKind").ValueKind);
        }

        // Ending only the popup (stopSound false) leaves the sound to play to its end. The alert queue always stops the
        // sound too, whether the alert's time ran out or she skipped it.
        fx.Events.EndAlert(Id, stopSound: false);
        lock (preview) Assert.Single(Of(preview, "alertEnd"));
        lock (audio) Assert.Empty(Of(audio, "alertEnd"));
    }

    [Fact]
    public void A_sound_only_alert_has_no_popup_and_a_popup_only_alert_has_no_sound()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.SoundsOnStream = false);
        var preview = new List<string>();
        var audio = new List<string>();
        using var previewSub = fx.Feed.SubscribePreview(m => { lock (preview) preview.Add(m); return ValueTask.CompletedTask; });
        using var audioSub = fx.Feed.SubscribePreviewAudio(m => { lock (audio) audio.Add(m); return ValueTask.CompletedTask; });

        fx.Events.ShowAlert(Show(popup: false, sound: Sound, picture: Picture));
        lock (preview) Assert.Empty(Of(preview, "alert"));
        lock (audio) Assert.Single(Of(audio, "sound"));

        fx.Events.ShowAlert(Show(popup: true, sound: null, picture: null));
        lock (preview) Assert.Single(Of(preview, "alert"));
        lock (audio) Assert.Single(Of(audio, "sound"));
    }

    [Fact]
    public void Alert_and_goal_sounds_carry_their_trim_and_legacy_sounds_still_play_whole()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.SoundsOnStream = false);
        var audio = new List<string>();
        using var sub = fx.Feed.SubscribePreviewAudio(m => { lock (audio) audio.Add(m); return ValueTask.CompletedTask; });
        var trim = new SoundTrim { StartSeconds = 1.25, EndSeconds = 2.5 };
        fx.Events.ShowAlert(Show(popup: false, sound: Sound, picture: null) with { Trim = trim });
        fx.Events.ShowAlert(Show(popup: false, sound: Sound, picture: null));
        fx.Studio.Update(StudioAreas.Goals, s => s.Goals.Add(new Goal { Id = "goal", CelebrationSoundMediaId = Sound, CelebrationSoundTrim = trim }));
        fx.Events.Celebrate("goal");

        var messages = Of(audio, "sound");
        Assert.Equal(3, messages.Count);
        Assert.Equal(1.25, Json(messages[0]).GetProperty("trim").GetProperty("startSeconds").GetDouble());
        Assert.Equal(2.5, Json(messages[0]).GetProperty("trim").GetProperty("endSeconds").GetDouble());
        Assert.Equal(JsonValueKind.Null, Json(messages[1]).GetProperty("trim").ValueKind);
        Assert.Equal(2.5, Json(messages[2]).GetProperty("trim").GetProperty("endSeconds").GetDouble());
    }

    [Fact]
    public async Task Timer_end_sends_the_trim_of_its_selected_sound()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.SoundsOnStream = false);
        var audio = new List<string>();
        using var sub = fx.Feed.SubscribePreviewAudio(m => { lock (audio) audio.Add(m); return ValueTask.CompletedTask; });
        fx.Studio.Update(StudioAreas.Timers, s => s.Timers.Add(new StreamTimer
        {
            Id = "timer", Kind = TimerKind.Countdown, DurationMs = 1000, State = TimerRunState.Running,
            RunningSince = fx.Time.GetUtcNow(), EndSoundMediaId = Sound, EndSoundTrim = new SoundTrim { StartSeconds = 2 },
        }));
        await fx.Hub.WhenIdleAsync();
        fx.Time.Advance(TimeSpan.FromSeconds(2));
        await fx.Hub.WhenIdleAsync();
        await UntilAsync(() => Of(audio, "sound").Count == 1);
        var trim = Json(Of(audio, "sound").Single()).GetProperty("trim");
        Assert.Equal(2, trim.GetProperty("startSeconds").GetDouble());
        Assert.Equal(JsonValueKind.Null, trim.GetProperty("endSeconds").ValueKind);
    }

    [Fact]
    public async Task Reward_sound_requires_one_stream_overlay_and_its_own_completion()
    {
        using var fx = new OverlayFixture();
        Assert.False(await fx.Hub.PlayAsync(Id, Sound, 0.5, CancellationToken.None));
        var client = fx.Server.CreateWebSocketClient();
        client.ConfigureRequest = request =>
        {
            request.Headers.Host = $"127.0.0.1:{fx.Hub.Port}";
            request.Headers.Origin = $"http://127.0.0.1:{fx.Hub.Port}";
        };
        using var socket = await client.ConnectAsync(new Uri("ws://127.0.0.1/overlay/ws?token=" + fx.Token), CancellationToken.None);
        await Send(socket, """{"type":"hello","obs":true}""");
        await UntilAsync(() => fx.Hub.ObsClientCount == 1);
        var playing = fx.Hub.PlayAsync(Id, Sound, 0.5, CancellationToken.None, null, new SoundTrim { StartSeconds = 1, EndSeconds = 2 });
        var buffer = new byte[16384];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        JsonElement sound;
        do
        {
            var message = await socket.ReceiveAsync(buffer, timeout.Token);
            sound = Json(Encoding.UTF8.GetString(buffer, 0, message.Count));
        }
        while (sound.GetProperty("type").GetString() != "sound");
        Assert.Equal(Id, sound.GetProperty("playId").GetString());
        Assert.True(sound.GetProperty("confirm").GetBoolean());
        Assert.Equal(1, sound.GetProperty("trim").GetProperty("startSeconds").GetDouble());
        Assert.Equal(2, sound.GetProperty("trim").GetProperty("endSeconds").GetDouble());
        await Send(socket, """{"type":"soundFinished","id":"wrong","success":true}""");
        Assert.False(playing.IsCompleted);
        await Send(socket, """{"type":"soundFinished","id":"abc123def456","success":true}""");
        Assert.True(await playing.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Reward_sound_ignores_other_clients_and_fails_if_its_overlay_disconnects()
    {
        using var fx = new OverlayFixture();
        using var obs = await Connect(fx);
        using var browser = await Connect(fx);
        await Send(obs, """{"type":"hello","obs":true}""");
        await Send(browser, """{"type":"hello","obs":false}""");
        await UntilAsync(() => fx.Hub.ObsClientCount == 1 && fx.Hub.BrowserClientCount == 1);
        var playing = fx.Hub.PlayAsync(Id, Sound, 0.5, CancellationToken.None);
        await Send(browser, """{"type":"soundFinished","id":"abc123def456","success":true}""");
        await Task.Delay(100);
        Assert.False(playing.IsCompleted);

        obs.Abort();
        Assert.False(await playing.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Multiple_stream_overlays_route_each_reward_to_the_oldest_eligible_connection_only()
    {
        using var fx = new OverlayFixture();
        // The hub gives each overlay its place in line when it registers, which is after the socket
        // is accepted. Waiting for the first to register fixes the order under load.
        using var first = await Connect(fx);
        await Send(first, """{"type":"hello","obs":true}""");
        await UntilAsync(() => fx.Hub.ObsClientCount == 1);
        using var second = await Connect(fx);
        await Send(second, """{"type":"hello","obs":true}""");
        await UntilAsync(() => fx.Hub.ObsClientCount == 2);

        var playing = fx.Hub.PlayAsync(Id, Sound, 0.5, CancellationToken.None);
        var buffer = new byte[16384];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        JsonElement received;
        do
        {
            var message = await first.ReceiveAsync(buffer, timeout.Token);
            received = Json(Encoding.UTF8.GetString(buffer, 0, message.Count));
        }
        while (received.GetProperty("type").GetString() != "sound");
        Assert.Equal("sound", received.GetProperty("type").GetString());
        await Send(second, """{"type":"soundFinished","id":"abc123def456","success":true}""");
        await Task.Delay(100);
        Assert.False(playing.IsCompleted);
        await Send(first, """{"type":"soundFinished","id":"abc123def456","success":true}""");
        Assert.True(await playing.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void One_failed_delivery_does_not_silence_the_in_app_player_but_a_run_of_them_does()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.SoundsOnStream = false);
        var calls = 0;
        var failNext = 1;
        using var sub = fx.Feed.SubscribePreviewAudio(_ =>
        {
            calls++;
            if (failNext > 0) { failNext--; throw new InvalidOperationException("page went away"); }
            return ValueTask.CompletedTask;
        });

        fx.Events.ShowAlert(Show(popup: false, sound: Sound, picture: null));
        fx.Events.ShowAlert(Show(popup: false, sound: Sound, picture: null));
        Assert.Equal(2, calls);

        failNext = int.MaxValue;
        for (var i = 0; i < 8; i++) fx.Events.ShowAlert(Show(popup: false, sound: Sound, picture: null));
        Assert.Equal(2 + 5, calls);
    }

    [Fact]
    public void A_sound_whose_file_is_missing_plays_nothing_and_tells_her()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s =>
        {
            s.SoundsOnStream = false;
            s.Soundboards[0].Sounds.Add(new SoundItem { Id = "gone", MediaId = "cccccccccccccccccccccccccccccccc.mp3" });
        });
        var audio = new List<string>();
        using var sub = fx.Feed.SubscribePreviewAudio(m => { lock (audio) audio.Add(m); return ValueTask.CompletedTask; });
        var told = 0;
        fx.Feed.SoundFileMissing += (_, _) => told++;

        fx.Events.PlaySound("gone");
        fx.Events.PreviewSound("gone");

        Assert.Equal(2, told);
        lock (audio) Assert.Empty(audio);
    }

    [Fact]
    public async Task A_reward_sound_whose_file_is_missing_fails_at_once_and_tells_her()
    {
        using var fx = new OverlayFixture();
        using var obs = await Connect(fx);
        await Send(obs, """{"type":"hello","obs":true}""");
        await UntilAsync(() => fx.Hub.ObsClientCount == 1);
        var told = 0;
        var started = 0;
        fx.Feed.SoundFileMissing += (_, _) => told++;

        Assert.False(await fx.Hub.PlayAsync(Id, "cccccccccccccccccccccccccccccccc.mp3", 0.5, CancellationToken.None, () => started++));

        Assert.Equal(1, told);
        Assert.Equal(0, started);
    }

    [Fact]
    public async Task Reward_sound_calls_started_once_it_is_sent_and_not_when_there_is_no_overlay()
    {
        using var fx = new OverlayFixture();
        var started = 0;
        Assert.False(await fx.Hub.PlayAsync(Id, Sound, 0.5, CancellationToken.None, () => started++));
        Assert.Equal(0, started);
        using var obs = await Connect(fx);
        await Send(obs, """{"type":"hello","obs":true}""");
        await UntilAsync(() => fx.Hub.ObsClientCount == 1);
        var playing = fx.Hub.PlayAsync(Id, Sound, 0.5, CancellationToken.None, () => started++);
        Assert.Equal(1, started);
        await Send(obs, """{"type":"soundFinished","id":"abc123def456","success":true}""");
        Assert.True(await playing.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    private static async Task<WebSocket> Connect(OverlayFixture fx)
    {
        var client = fx.Server.CreateWebSocketClient();
        client.ConfigureRequest = request =>
        {
            request.Headers.Host = $"127.0.0.1:{fx.Hub.Port}";
            request.Headers.Origin = $"http://127.0.0.1:{fx.Hub.Port}";
        };
        return await client.ConnectAsync(new Uri("ws://127.0.0.1/overlay/ws?token=" + fx.Token), CancellationToken.None);
    }

    private static Task Send(WebSocket socket, string text) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);

    private static AlertShow Show(bool popup, string? sound, string? picture) => new(
        Id,
        AlertKind.Cheer,
        popup,
        "Ann cheered 100 bits!",
        "great stream",
        picture,
        MediaKind.Image,
        sound,
        0.4,
        new LayoutBox { X = 40, Y = 50, Width = 600, Height = 230 },
        TimeSpan.FromSeconds(6),
        false);

    private static List<string> Of(IEnumerable<string> messages, string type)
    {
        var marker = "\"type\":\"" + type + "\"";
        lock (messages) return messages.Where(m => m.Contains(marker, StringComparison.Ordinal)).ToList();
    }

    private static JsonElement Json(string message) => JsonDocument.Parse(message).RootElement.Clone();

    private static async Task UntilAsync(Func<bool> condition)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(3);
        while (!condition())
        {
            if (DateTimeOffset.UtcNow > until) Assert.True(condition());
            await Task.Delay(20);
        }
    }
}
