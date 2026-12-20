using System.Net;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StreamStudio.Core;
using StreamStudio.Core.Chat;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Storage;

namespace StreamStudio.Overlay.Tests;

public sealed class OverlayEndpointTests
{
    [Fact]
    public async Task OverlayPageRequiresLocalHostTokenAndStrictHeaders()
    {
        using var fx = new OverlayFixture();
        var client = fx.Server.CreateClient();
        client.DefaultRequestHeaders.Host = $"127.0.0.1:{fx.Hub.Port}";

        var ok = await client.GetAsync("/overlay?token=" + fx.Token);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var html = await ok.Content.ReadAsStringAsync();
        Assert.Contains("overlay-boot.js", html, StringComparison.Ordinal);
        Assert.Contains("sound-playback.js", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("default-src 'none'", ok.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal("nosniff", ok.Headers.GetValues("X-Content-Type-Options").Single());

        var wrong = await client.GetAsync("/overlay?token=bad");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Contains("overlay link is out of date", await wrong.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        using var foreign = new HttpRequestMessage(HttpMethod.Get, "/overlay?token=" + fx.Token);
        foreign.Headers.Host = "evil.example";
        var blocked = await client.SendAsync(foreign);
        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
    }

    [Fact]
    public async Task AssetsAreAllowListedAndTyped()
    {
        using var fx = new OverlayFixture();
        var client = fx.Server.CreateClient();
        var js = await client.GetAsync("/overlay/assets/overlay-renderer.js");
        Assert.Equal(HttpStatusCode.OK, js.StatusCode);
        Assert.Equal("text/javascript", js.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", js.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/overlay/assets/sound-playback.js")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/overlay/assets/../OverlayHub.cs")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/overlay/assets/missing.js")).StatusCode);
    }

    [Fact]
    public async Task PlatformLogosAreServedAndTwitchEmotesAreAllowed()
    {
        using var fx = new OverlayFixture();
        var client = fx.Server.CreateClient();
        client.DefaultRequestHeaders.Host = $"127.0.0.1:{fx.Hub.Port}";

        var logo = await client.GetAsync("/overlay/assets/platform-twitch.svg");
        Assert.Equal(HttpStatusCode.OK, logo.StatusCode);
        Assert.Equal("image/svg+xml", logo.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", logo.Headers.GetValues("X-Content-Type-Options").Single());
        var svg = await logo.Content.ReadAsStringAsync();
        Assert.Contains("<title>Twitch</title>", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);

        // Platforms without a logo we may use show their name instead, so there's nothing else to serve.
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/overlay/assets/platform-tiktok.svg")).StatusCode);
        Assert.Equal(["platform-twitch.svg"], ChatPlatforms.LogoFiles);

        var page = await client.GetAsync("/overlay?token=" + fx.Token);
        var csp = page.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("img-src 'self' data: https://static-cdn.jtvnw.net;", csp, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EverySocialLogoTheCatalogueNamesIsServed()
    {
        using var fx = new OverlayFixture();
        var client = fx.Server.CreateClient();
        client.DefaultRequestHeaders.Host = $"127.0.0.1:{fx.Hub.Port}";

        Assert.NotEmpty(SocialNetworks.LogoFiles);
        foreach (var logo in SocialNetworks.LogoFiles)
        {
            var response = await client.GetAsync("/overlay/assets/" + logo);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/svg+xml", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task TheLiveSceneAndTheSocialAccountsTravelWithTheState()
    {
        using var fx = new OverlayFixture(s =>
        {
            s.Socials.Add(new SocialLink { Id = "tw", Network = "twitch", Handle = "sample_channel" });
            s.Socials.Add(new SocialLink { Id = "yt", Network = "youtube", Handle = "sample" });
            s.Socials.Add(new SocialLink { Id = "off", Network = "reddit", Handle = "sample", Enabled = false });
            s.Socials.Add(new SocialLink { Id = "blank", Network = "kick", Handle = " " });
        });
        var received = new List<string>();
        using var sub = fx.Feed.SubscribePreview(m => { lock (received) received.Add(m); return ValueTask.CompletedTask; });
        await SpinWaitAsync(() => { lock (received) return received.Count == 1; });

        var first = StateOf(received[0]);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("scene").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("sceneSince").ValueKind);
        var accounts = first.GetProperty("socialAccounts").EnumerateArray().ToArray();
        Assert.Equal(["tw", "yt"], accounts.Select(a => a.GetProperty("id").GetString()).ToArray());
        Assert.Equal("@sample", accounts[1].GetProperty("label").GetString());
        Assert.Equal("platform-twitch.svg", accounts[0].GetProperty("icon").GetString());
        Assert.Equal(JsonValueKind.Null, accounts[1].GetProperty("icon").ValueKind);

        // A burst of scene changes is one message, and the last scene wins.
        var since = fx.Time.GetUtcNow();
        fx.LiveScene.Set("Game", since);
        fx.LiveScene.Set("Break", since.AddSeconds(1));
        fx.Time.Advance(TimeSpan.FromMilliseconds(50));
        await SpinWaitAsync(() => { lock (received) return received.Count == 2; });
        var second = StateOf(received[1]);
        Assert.Equal("Break", second.GetProperty("scene").GetString());
        Assert.Equal(since.AddSeconds(1), second.GetProperty("sceneSince").GetDateTimeOffset());
        Assert.Equal(first.GetProperty("seq").GetInt32() + 1, second.GetProperty("seq").GetInt32());

        // A picture that connects later is told the scene straight away.
        await using var socket = new TestWebSocket();
        var task = fx.Hub.AcceptWebSocketAsync(socket, CancellationToken.None);
        await SpinWaitAsync(() => socket.Sent.Count > 0);
        Assert.Equal("Break", StateOf(socket.Sent[0]).GetProperty("scene").GetString());
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        await task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task OnlyChatFromThePlatformThePictureIsForGoesOnStream()
    {
        using var fx = new OverlayFixture(s => s.Chat.Enabled = true);
        var preview = new List<string>();
        using var sub = fx.Feed.SubscribePreview(m => { lock (preview) preview.Add(m); return ValueTask.CompletedTask; });
        var twitch = new ChatMessage("t1", "viewer", "Viewer", null, [new ChatFragment("from twitch")], [], false, fx.Time.GetUtcNow(), ChatPlatform.Twitch);
        fx.Chat.Add(twitch with { Id = "y1", Fragments = [new ChatFragment("from youtube")], Platform = ChatPlatform.YouTube });
        fx.Chat.Add(twitch with { Id = "k1", Fragments = [new ChatFragment("from tiktok")], Platform = ChatPlatform.TikTok });
        fx.Chat.Add(twitch);
        await SpinWaitAsync(() => { lock (preview) return preview.Any(m => m.Contains("from twitch", StringComparison.Ordinal)); });
        lock (preview)
        {
            Assert.DoesNotContain(preview, m => m.Contains("from youtube", StringComparison.Ordinal) || m.Contains("from tiktok", StringComparison.Ordinal));
            var chat = Assert.Single(preview, m => m.Contains("\"type\":\"chat\"", StringComparison.Ordinal));
            Assert.Contains("\"platform\":\"twitch\"", chat, StringComparison.Ordinal);
            Assert.Contains("\"platformName\":\"Twitch\"", chat, StringComparison.Ordinal);
            Assert.Contains("\"platformLogo\":\"platform-twitch.svg\"", chat, StringComparison.Ordinal);
        }

        await using var socket = new TestWebSocket();
        var task = fx.Hub.AcceptWebSocketAsync(socket, CancellationToken.None);
        await SpinWaitAsync(() => socket.Sent.Any(m => m.Contains("chatHistory", StringComparison.Ordinal)));
        var history = socket.Sent.First(m => m.Contains("chatHistory", StringComparison.Ordinal));
        Assert.Contains("from twitch", history, StringComparison.Ordinal);
        Assert.DoesNotContain("from youtube", history, StringComparison.Ordinal);
        Assert.DoesNotContain("from tiktok", history, StringComparison.Ordinal);
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        await task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task MediaRequiresValidTokenAndSupportsRange()
    {
        using var fx = new OverlayFixture();
        var id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3";
        fx.Media.Add(id, new byte[] { 1, 2, 3, 4, 5 });
        var client = fx.Server.CreateClient();
        client.DefaultRequestHeaders.Host = $"localhost:{fx.Hub.Port}";

        using var request = new HttpRequestMessage(HttpMethod.Get, "/media/" + id + "?token=" + fx.Token);
        request.Headers.Range = new RangeHeaderValue(1, 3);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal("audio/mpeg", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal([2, 3, 4], await response.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/media/" + id + "?token=bad")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/not-a-file?token=" + fx.Token)).StatusCode);
    }

    [Fact]
    public async Task WebSocketRequiresTokenAndLocalOrigin()
    {
        using var fx = new OverlayFixture();
        var ws = fx.Server.CreateWebSocketClient();
        ws.ConfigureRequest = r =>
        {
            r.Headers.Host = $"127.0.0.1:{fx.Hub.Port}";
            r.Headers.Origin = $"http://127.0.0.1:{fx.Hub.Port}";
        };
        using var socket = await ws.ConnectAsync(new Uri("ws://127.0.0.1/overlay/ws?token=" + fx.Token), CancellationToken.None);
        await socket.SendAsync(Encoding.UTF8.GetBytes("{\"type\":\"hello\",\"obs\":true}"), WebSocketMessageType.Text, true, CancellationToken.None);
        await SpinWaitAsync(() => fx.Hub.ObsClientCount == 1);

        var badOrigin = fx.Server.CreateWebSocketClient();
        badOrigin.ConfigureRequest = r =>
        {
            r.Headers.Host = $"127.0.0.1:{fx.Hub.Port}";
            r.Headers.Origin = "http://evil.example";
        };
        await Assert.ThrowsAnyAsync<Exception>(() => badOrigin.ConnectAsync(new Uri("ws://127.0.0.1/overlay/ws?token=" + fx.Token), CancellationToken.None));
    }

    [Fact]
    public async Task StateBroadcastsAreCoalescedAndLatestWins()
    {
        using var fx = new OverlayFixture();
        var received = new List<string>();
        using var sub = fx.Feed.SubscribePreview(m => { received.Add(m); return ValueTask.CompletedTask; });
        received.Clear();
        fx.Studio.Update(StudioAreas.Texts, s => s.Texts.Add(new TextItem { Id = "one", Text = "first" }));
        fx.Studio.Update(StudioAreas.Texts, s => s.Texts[0].Text = "latest");
        Assert.Empty(received);
        fx.Time.Advance(TimeSpan.FromMilliseconds(49));
        Assert.Empty(received);
        fx.Time.Advance(TimeSpan.FromMilliseconds(1));
        await SpinWaitAsync(() => received.Count == 1);
        Assert.Contains("latest", received[0], StringComparison.Ordinal);
    }

    [Fact]
    public void SoundRoutingUsesStreamSettingAndVolumeMath()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s =>
        {
            s.MasterVolume = .5;
            s.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", Volume = .8 });
        });
        var audio = new List<string>();
        using var sub = fx.Feed.SubscribePreviewAudio(m => { audio.Add(m); return ValueTask.CompletedTask; });
        fx.Events.PreviewSound("sound");
        Assert.Single(audio);
        Assert.Contains("\"volume\":0.4", audio[0], StringComparison.Ordinal);
        audio.Clear();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.SoundsOnStream = false);
        fx.Events.PlaySound("sound");
        Assert.Single(audio);
        fx.Events.StopAllSounds();
        Assert.Contains(audio, m => m.Contains("stopSounds", StringComparison.Ordinal));
    }

    [Fact]
    public void Sound_trim_and_boost_reach_both_routes_without_changing_alert_volume()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s =>
        {
            s.MasterVolume = .5;
            s.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", Volume = 2, Trim = new SoundTrim { StartSeconds = 1.5, EndSeconds = 4 } });
        });
        var audio = new List<string>();
        using var sub = fx.Feed.SubscribePreviewAudio(m => { audio.Add(m); return ValueTask.CompletedTask; });
        fx.Events.PreviewSound("sound");
        using var preview = JsonDocument.Parse(Assert.Single(audio));
        Assert.Equal(1, preview.RootElement.GetProperty("volume").GetDouble());
        Assert.Equal(1.5, preview.RootElement.GetProperty("trim").GetProperty("startSeconds").GetDouble());
        Assert.Equal(4, preview.RootElement.GetProperty("trim").GetProperty("endSeconds").GetDouble());
        fx.Studio.Update(StudioAreas.Soundboards, s => s.MasterVolume = 1);
        fx.Events.PreviewSound("sound");
        using var boosted = JsonDocument.Parse(audio[1]);
        Assert.Equal(2, boosted.RootElement.GetProperty("volume").GetDouble());
    }

    [Fact]
    public async Task SwitchingScenesVeryQuicklyNeitherDropsTheConnectionNorLosesTheNextSound()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3" }));
        await using var socket = new TestWebSocket();
        var task = fx.Hub.AcceptWebSocketAsync(socket, CancellationToken.None);
        await SpinWaitAsync(() => socket.Sent.Count > 0);
        var before = socket.Sent.Count;

        var since = fx.Time.GetUtcNow();
        for (var i = 0; i < 300; i++)
        {
            fx.LiveScene.Set("Scene " + i, since.AddSeconds(i));
        }

        fx.Time.Advance(TimeSpan.FromMilliseconds(50));
        fx.Events.PlaySound("sound");
        await SpinWaitAsync(() => socket.Sent.Any(m => m.Contains("\"type\":\"sound\"", StringComparison.Ordinal)));

        Assert.True(socket.Sent.Count - before < 10, "A burst of scene changes should reach the picture as one update.");
        Assert.False(task.IsCompleted);
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        await task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void PreviewRoutingKeepsRendererFreeOfSoundButStopsEveryone()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3" }));
        var preview = new List<string>();
        var audio = new List<string>();
        using var previewSub = fx.Feed.SubscribePreview(m => { preview.Add(m); return ValueTask.CompletedTask; });
        using var audioSub = fx.Feed.SubscribePreviewAudio(m => { audio.Add(m); return ValueTask.CompletedTask; });
        preview.Clear();

        fx.Events.PreviewSound("sound");
        Assert.DoesNotContain(preview, m => m.Contains("\"type\":\"sound\"", StringComparison.Ordinal));
        Assert.Single(audio, m => m.Contains("\"type\":\"sound\"", StringComparison.Ordinal));

        fx.Events.StopAllSounds();
        Assert.Contains(preview, m => m.Contains("stopSounds", StringComparison.Ordinal));
        Assert.Contains(audio, m => m.Contains("stopSounds", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ChatMessagesHistoryAndDeletionsRespectEnabledState()
    {
        using var fx = new OverlayFixture();
        var preview = new List<string>();
        using var sub = fx.Feed.SubscribePreview(m => { preview.Add(m); return ValueTask.CompletedTask; });
        preview.Clear();
        var message = new ChatMessage("m1", "viewer", "Viewer", "#ffffff", [new ChatFragment("hello")], [], false, fx.Time.GetUtcNow(), ChatPlatform.Twitch);
        fx.Chat.Add(message);
        Assert.DoesNotContain(preview, m => m.Contains("\"type\":\"chat\"", StringComparison.Ordinal));

        await using var disabledSocket = new TestWebSocket();
        var disabledTask = fx.Hub.AcceptWebSocketAsync(disabledSocket, CancellationToken.None);
        await SpinWaitAsync(() => disabledSocket.Sent.Count > 0);
        Assert.DoesNotContain(disabledSocket.Sent, m => m.Contains("chatHistory", StringComparison.Ordinal));
        await disabledSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        await disabledTask.WaitAsync(TimeSpan.FromSeconds(1));

        fx.Studio.Update(StudioAreas.Chat, s => s.Chat.Enabled = true);
        fx.Chat.Add(message with { Id = "m2" });
        await SpinWaitAsync(() => preview.Any(m => m.Contains("\"type\":\"chat\"", StringComparison.Ordinal)));
        fx.Chat.Delete(new ChatDeletion("m2", null, false, ChatPlatform.Twitch));
        Assert.Contains(preview, m => m.Contains("chatDelete", StringComparison.Ordinal) && m.Contains("\"platform\":\"twitch\"", StringComparison.Ordinal));

        fx.Chat.Add(message with { Id = "history" });
        await using var enabledSocket = new TestWebSocket();
        var enabledTask = fx.Hub.AcceptWebSocketAsync(enabledSocket, CancellationToken.None);
        await SpinWaitAsync(() => enabledSocket.Sent.Any(m => m.Contains("chatHistory", StringComparison.Ordinal)));
        await enabledSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        await enabledTask.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task SlowClientIsClosedWhileFastClientKeepsReceiving()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3" }));
        await using var slow = new TestWebSocket(blockAfterSends: 1);
        await using var fast = new TestWebSocket();
        var slowTask = fx.Hub.AcceptWebSocketAsync(slow, CancellationToken.None);
        var fastTask = fx.Hub.AcceptWebSocketAsync(fast, CancellationToken.None);
        await SpinWaitAsync(() => slow.Sent.Count > 0 && fast.Sent.Count > 0);

        for (var i = 0; i < 90; i++)
        {
            fx.Events.PlaySound("sound");
            if (i % 8 == 0)
            {
                await Task.Delay(1);
            }
        }

        await SpinWaitAsync(() => slow.CloseRequested);
        await SpinWaitAsync(() => fast.Sent.Count(m => m.Contains("\"type\":\"sound\"", StringComparison.Ordinal)) > 0);
        await fast.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        await Task.WhenAll(slowTask, fastTask).WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task CelebrationRearmsAutoHideAndTimerEndWork()
    {
        using var fx = new OverlayFixture();
        var messages = new List<string>();
        using var sub = fx.Feed.SubscribePreview(m => { messages.Add(m); return ValueTask.CompletedTask; });
        var audio = new List<string>();
        using var audioSub = fx.Feed.SubscribePreviewAudio(m => { audio.Add(m); return ValueTask.CompletedTask; });
        var now = fx.Time.GetUtcNow();
        fx.Studio.Update(StudioAreas.All, s =>
        {
            s.SoundsOnStream = false;
            s.Goals.Add(new Goal { Id = "goal", Title = "Subs", Current = 10, Target = 10, CelebrateWhenReached = true });
            s.Stickers.Add(new Sticker { Id = "sticker", Visible = true, AutoHideSeconds = 2, ShownAt = now });
            s.Texts.Add(new TextItem { Id = "text", Visible = true, AutoHideSeconds = 2, ShownAt = now });
            s.Timers.Add(new StreamTimer { Id = "timer", Visible = true, Kind = TimerKind.Countdown, DurationMs = 1000, State = TimerRunState.Running, RunningSince = now, EndSoundMediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", HideWhenDone = true });
        });
        await SpinWaitAsync(() => messages.Any(m => m.Contains("celebrate", StringComparison.Ordinal)));
        await fx.Hub.WhenIdleAsync();
        Assert.True(fx.Studio.Current.Goals[0].Celebrated);

        fx.Time.Advance(TimeSpan.FromSeconds(2));
        await SpinWaitAsync(() => !fx.Studio.Current.Stickers[0].Visible && !fx.Studio.Current.Texts[0].Visible);

        await fx.Hub.WhenIdleAsync();
        await SpinWaitAsync(() => audio.Any(m => m.Contains("sound", StringComparison.Ordinal)));
        fx.Time.Advance(TimeSpan.FromSeconds(5));
        await SpinWaitAsync(() => !fx.Studio.Current.Timers[0].Visible);

        fx.Studio.Update(StudioAreas.Goals, s => s.Goals[0].Current = 1);
        await SpinWaitAsync(() => !fx.Studio.Current.Goals[0].Celebrated);
    }

    [Fact]
    public async Task HideWhenDoneHidesFiveSecondsAfterZero()
    {
        using var fx = new OverlayFixture();
        var now = fx.Time.GetUtcNow();
        fx.Studio.Update(StudioAreas.Timers, s => s.Timers.Add(new StreamTimer { Id = "timer", Visible = true, Kind = TimerKind.Countdown, DurationMs = 1000, State = TimerRunState.Running, RunningSince = now, HideWhenDone = true }));
        await fx.Hub.WhenIdleAsync();
        fx.Time.Advance(TimeSpan.FromMilliseconds(1015));
        await fx.Hub.WhenIdleAsync();
        Assert.True(fx.Studio.Current.Timers[0].Visible);
        fx.Time.Advance(TimeSpan.FromMilliseconds(4999));
        await fx.Hub.WhenIdleAsync();
        Assert.True(fx.Studio.Current.Timers[0].Visible);
        fx.Time.Advance(TimeSpan.FromMilliseconds(1));
        await SpinWaitAsync(() => !fx.Studio.Current.Timers[0].Visible);
    }

    [Fact]
    public async Task TriggerHidesWhatItShowedAfterItsTimeUnlessItWasShownAgain()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Stickers, s =>
        {
            s.Stickers.Add(new Sticker { Id = "again" });
            s.Stickers.Add(new Sticker { Id = "once" });
        });
        fx.Events.TriggerStickers(new StickerTrigger { StickerIds = ["again", "once"], HideAfterSeconds = 3 });
        await fx.Hub.WhenIdleAsync();
        Assert.All(fx.Studio.Current.Stickers, s => Assert.True(s.Visible));

        fx.Time.Advance(TimeSpan.FromSeconds(1));
        var later = fx.Time.GetUtcNow();
        fx.Studio.Update(StudioAreas.Stickers, s => StudioActions.ShowSticker(s, "again", later));
        await fx.Hub.WhenIdleAsync();
        fx.Time.Advance(TimeSpan.FromSeconds(2));
        await SpinWaitAsync(() => !fx.Studio.Current.Stickers.Single(s => s.Id == "once").Visible);
        await fx.Hub.WhenIdleAsync();

        Assert.True(fx.Studio.Current.Stickers.Single(s => s.Id == "again").Visible);
    }

    [Fact]
    public async Task TimerEndSoundRoutesOncePerTransitionAndNotForStartupFinishedTimers()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using var fx = new OverlayFixture(s =>
        {
            s.SoundsOnStream = false;
            s.Timers.Add(new StreamTimer { Id = "startup", Kind = TimerKind.Countdown, DurationMs = 1000, State = TimerRunState.Running, RunningSince = start.AddSeconds(-2), EndSoundMediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", Visible = true });
        });
        var audio = new List<string>();
        using var sub = fx.Feed.SubscribePreviewAudio(m => { audio.Add(m); return ValueTask.CompletedTask; });
        await fx.Hub.WhenIdleAsync();
        Assert.Empty(audio);

        fx.Studio.Update(StudioAreas.Timers, s =>
        {
            s.Timers.Clear();
            s.Timers.Add(new StreamTimer { Id = "fresh", Kind = TimerKind.Countdown, DurationMs = 1000, State = TimerRunState.Running, RunningSince = fx.Time.GetUtcNow(), EndSoundMediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", Visible = true });
        });
        await fx.Hub.WhenIdleAsync();
        fx.Time.Advance(TimeSpan.FromMilliseconds(1015));
        await fx.Hub.WhenIdleAsync();
        await SpinWaitAsync(() => audio.Count(m => m.Contains("\"type\":\"sound\"", StringComparison.Ordinal)) == 1);
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.Hub.WhenIdleAsync();
        Assert.Single(audio, m => m.Contains("\"type\":\"sound\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunningCountdownEndSoundFiresWithoutStudioChange()
    {
        using var fx = new OverlayFixture();
        var audio = new List<string>();
        using var sub = fx.Feed.SubscribePreviewAudio(m => { audio.Add(m); return ValueTask.CompletedTask; });
        fx.Studio.Update(StudioAreas.Timers, s =>
        {
            s.SoundsOnStream = false;
            s.Timers.Add(new StreamTimer { Id = "timer", Kind = TimerKind.Countdown, DurationMs = 2000, State = TimerRunState.Running, RunningSince = fx.Time.GetUtcNow(), EndSoundMediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", Visible = true });
        });
        await fx.Hub.WhenIdleAsync();

        fx.Time.Advance(TimeSpan.FromMilliseconds(2015));
        await fx.Hub.WhenIdleAsync();

        Assert.Single(audio, m => m.Contains("\"type\":\"sound\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task HideWhenDoneWakesAndHidesWithoutStudioChange()
    {
        using var fx = new OverlayFixture();
        fx.Studio.Update(StudioAreas.Timers, s => s.Timers.Add(new StreamTimer { Id = "timer", Visible = true, Kind = TimerKind.Countdown, DurationMs = 2000, State = TimerRunState.Running, RunningSince = fx.Time.GetUtcNow(), HideWhenDone = true }));
        await fx.Hub.WhenIdleAsync();

        fx.Time.Advance(TimeSpan.FromMilliseconds(2015));
        await fx.Hub.WhenIdleAsync();
        Assert.True(fx.Studio.Current.Timers[0].Visible);

        fx.Time.Advance(TimeSpan.FromSeconds(5));
        await SpinWaitAsync(() => !fx.Studio.Current.Timers[0].Visible);
    }

    [Fact]
    public async Task CountdownToEndSoundFiresAtTargetWithoutRunningState()
    {
        using var fx = new OverlayFixture();
        var audio = new List<string>();
        using var sub = fx.Feed.SubscribePreviewAudio(m => { audio.Add(m); return ValueTask.CompletedTask; });
        fx.Studio.Update(StudioAreas.Timers, s =>
        {
            s.SoundsOnStream = false;
            s.Timers.Add(new StreamTimer { Id = "target", Kind = TimerKind.CountdownTo, TargetTime = fx.Time.GetUtcNow().AddSeconds(3), EndSoundMediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", Visible = true });
        });
        await fx.Hub.WhenIdleAsync();

        fx.Time.Advance(TimeSpan.FromMilliseconds(3015));
        await fx.Hub.WhenIdleAsync();

        Assert.Single(audio, m => m.Contains("\"soundId\":\"target\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddTimerTimeWhileRunningMovesWakeLater()
    {
        using var fx = new OverlayFixture();
        var audio = new List<string>();
        using var sub = fx.Feed.SubscribePreviewAudio(m => { audio.Add(m); return ValueTask.CompletedTask; });
        fx.Studio.Update(StudioAreas.Timers, s =>
        {
            s.SoundsOnStream = false;
            s.Timers.Add(new StreamTimer { Id = "timer", Kind = TimerKind.Countdown, DurationMs = 2000, State = TimerRunState.Running, RunningSince = fx.Time.GetUtcNow(), EndSoundMediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", Visible = true });
        });
        await fx.Hub.WhenIdleAsync();

        fx.Time.Advance(TimeSpan.FromSeconds(1));
        fx.Studio.Update(StudioAreas.Timers, s => s.Timers[0].AddedMs += 2000);
        await fx.Hub.WhenIdleAsync();

        fx.Time.Advance(TimeSpan.FromMilliseconds(1015));
        await fx.Hub.WhenIdleAsync();
        Assert.Empty(audio);

        fx.Time.Advance(TimeSpan.FromSeconds(2));
        await fx.Hub.WhenIdleAsync();
        Assert.Single(audio, m => m.Contains("\"type\":\"sound\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PausedCountdownDoesNotFireUntilResumedEnd()
    {
        using var fx = new OverlayFixture();
        var audio = new List<string>();
        using var sub = fx.Feed.SubscribePreviewAudio(m => { audio.Add(m); return ValueTask.CompletedTask; });
        fx.Studio.Update(StudioAreas.Timers, s =>
        {
            s.SoundsOnStream = false;
            s.Timers.Add(new StreamTimer { Id = "timer", Kind = TimerKind.Countdown, DurationMs = 2000, State = TimerRunState.Running, RunningSince = fx.Time.GetUtcNow(), EndSoundMediaId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", Visible = true });
        });
        await fx.Hub.WhenIdleAsync();

        fx.Time.Advance(TimeSpan.FromSeconds(1));
        fx.Studio.Update(StudioAreas.Timers, s =>
        {
            s.Timers[0].State = TimerRunState.Paused;
            s.Timers[0].ElapsedMsBeforeRun = 1000;
            s.Timers[0].RunningSince = null;
        });
        await fx.Hub.WhenIdleAsync();
        fx.Time.Advance(TimeSpan.FromSeconds(2));
        await fx.Hub.WhenIdleAsync();
        Assert.Empty(audio);

        fx.Studio.Update(StudioAreas.Timers, s =>
        {
            s.Timers[0].State = TimerRunState.Running;
            s.Timers[0].RunningSince = fx.Time.GetUtcNow();
        });
        await fx.Hub.WhenIdleAsync();
        fx.Time.Advance(TimeSpan.FromMilliseconds(1015));
        await fx.Hub.WhenIdleAsync();

        Assert.Single(audio, m => m.Contains("\"type\":\"sound\"", StringComparison.Ordinal));
    }

    [Fact]
    public void ResetOverlayLinkChangesTokenAndRaisesChanged()
    {
        using var fx = new OverlayFixture();
        var old = fx.Hub.OverlayUrl;
        var changed = 0;
        fx.Hub.Changed += (_, _) => changed++;
        fx.Hub.ResetOverlayLink();
        Assert.NotEqual(old, fx.Hub.OverlayUrl);
        Assert.True(changed > 0);
        Assert.True(fx.Secrets.Has(SecretNames.OverlayToken));
    }

    [Fact]
    public void PortSelectionMovesWhenSavedPortIsBusy()
    {
        using var busy = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        busy.Start();
        var port = ((IPEndPoint)busy.LocalEndpoint).Port;
        var selected = OverlayRegistration.SelectPort(port);
        Assert.NotEqual(port, selected);
    }

    [Fact]
    public void RendererAvoidsChromium103BannedFeatures()
    {
        var root = FindRepoRoot();
        var renderer = File.ReadAllText(Path.Combine(root, "src", "StreamStudio.Overlay", "wwwroot", "overlay-renderer.js"));
        var boot = File.ReadAllText(Path.Combine(root, "src", "StreamStudio.Overlay", "wwwroot", "overlay-boot.js"));
        var css = File.ReadAllText(Path.Combine(root, "src", "StreamStudio.Overlay", "wwwroot", "overlay.css"));
        string[] bannedJs = ["toSorted(", "toReversed(", ".with(", "Object.groupBy", "Promise.withResolvers", "import "];
        foreach (var banned in bannedJs)
        {
            Assert.DoesNotContain(banned, renderer, StringComparison.Ordinal);
            Assert.DoesNotContain(banned, boot, StringComparison.Ordinal);
        }

        string[] bannedCss = [":has(", "container-type", "color-mix", "dvh", "svh", "lvh", "text-wrap", "@scope", "translate:", "rotate:", "scale:"];
        foreach (var banned in bannedCss)
        {
            Assert.DoesNotContain(banned, css, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static JsonElement StateOf(string message)
    {
        using var document = JsonDocument.Parse(message);
        return document.RootElement.Clone();
    }

    private static async Task SpinWaitAsync(Func<bool> condition)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(3);
        while (!condition())
        {
            if (DateTimeOffset.UtcNow > until)
            {
                Assert.True(condition());
            }

            await Task.Delay(20);
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "StreamStudio.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? AppContext.BaseDirectory;
    }
}

internal sealed class OverlayFixture : IDisposable
{
    public OverlayFixture(Action<StudioState>? configureInitialState = null)
    {
        Time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Settings = new InMemorySettings(new AppSettings { Overlay = new OverlaySettings { Port = 17645 } });
        Secrets = new FakeSecretStore();
        Studio = new InMemoryStudio();
        configureInitialState?.Invoke(Studio.Current);
        Runtime = new FakeRuntimeInfo();
        LiveScene = new FakeLiveScene();
        Chat = new FakeChatFeed();
        Media = new FakeMediaLibrary();
        Media.Add("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.mp3", [1, 2, 3]);
        var builder = new WebHostBuilder()
            .ConfigureServices(services =>
            {
                services.AddRouting();
                services.AddSingleton<ISettingsService>(Settings);
                services.AddSingleton<ISecretStore>(Secrets);
                services.AddSingleton<IStudioStateProvider>(Studio);
                services.AddSingleton<IStudioService>(Studio);
                services.AddSingleton<IStreamRuntimeInfo>(Runtime);
                services.AddSingleton<ILiveSceneInfo>(LiveScene);
                services.AddSingleton<IChatFeed>(Chat);
                services.AddSingleton<IMediaLibrary>(Media);
                services.AddSingleton<TimeProvider>(Time);
                services.AddSingleton(NullLogger<OverlayHub>.Instance);
                services.AddStreamStudioOverlay();
            })
            .Configure(app =>
            {
                app.UseWebSockets();
                app.UseRouting();
                app.UseEndpoints(endpoints => endpoints.MapStreamStudioOverlay());
            });
        Server = new TestServer(builder);
        Hub = (OverlayHub)Server.Services.GetRequiredService<IOverlayInfo>();
        Feed = Server.Services.GetRequiredService<IOverlayFeed>();
        Events = Server.Services.GetRequiredService<IStudioEvents>();
        Token = Secrets.Get(SecretNames.OverlayToken)!;
    }

    public TestServer Server { get; }
    public OverlayHub Hub { get; }
    public IOverlayFeed Feed { get; }
    public IStudioEvents Events { get; }
    public FakeTimeProvider Time { get; }
    public InMemorySettings Settings { get; }
    public FakeSecretStore Secrets { get; }
    public InMemoryStudio Studio { get; }
    public FakeRuntimeInfo Runtime { get; }
    public FakeLiveScene LiveScene { get; }
    public FakeChatFeed Chat { get; }
    public FakeMediaLibrary Media { get; }
    public string Token { get; }

    public void Dispose()
    {
        Server.Dispose();
        Media.Dispose();
    }
}

internal sealed class TestWebSocket(int? blockAfterSends = null) : WebSocket, IAsyncDisposable
{
    private readonly CancellationTokenSource _closed = new();
    private int _sendCount;
    private bool _helloSent;
    private WebSocketCloseStatus? _closeStatus;
    private string? _closeDescription;
    private WebSocketState _state = WebSocketState.Open;

    public List<string> Sent { get; } = [];

    public bool CloseRequested { get; private set; }

    public override WebSocketCloseStatus? CloseStatus => _closeStatus;

    public override string? CloseStatusDescription => _closeDescription;

    public override WebSocketState State => _state;

    public override string? SubProtocol => null;

    public override void Abort()
    {
        _state = WebSocketState.Aborted;
        _closed.Cancel();
    }

    public override Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
    {
        CloseRequested = true;
        _closeStatus = closeStatus;
        _closeDescription = statusDescription;
        _state = WebSocketState.Closed;
        _closed.Cancel();
        return Task.CompletedTask;
    }

    public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) =>
        CloseAsync(closeStatus, statusDescription, cancellationToken);

    public override void Dispose() => _closed.Dispose();

    public async ValueTask DisposeAsync()
    {
        if (State == WebSocketState.Open)
        {
            await CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        }

        Dispose();
    }

    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken)
    {
        if (!_helloSent)
        {
            _helloSent = true;
            var bytes = Encoding.UTF8.GetBytes("{\"type\":\"hello\",\"obs\":false}");
            bytes.AsSpan().CopyTo(buffer.AsSpan());
            return Task.FromResult(new WebSocketReceiveResult(bytes.Length, WebSocketMessageType.Text, true));
        }

        return WaitForCloseAsync(cancellationToken);
    }

    public override async Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
    {
        _sendCount++;
        if (blockAfterSends is not null && _sendCount > blockAfterSends.Value)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, _closed.Token);
            return;
        }

        Sent.Add(Encoding.UTF8.GetString(buffer.Array!, buffer.Offset, buffer.Count));
    }

    private async Task<WebSocketReceiveResult> WaitForCloseAsync(CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closed.Token);
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, linked.Token);
        }
        catch (OperationCanceledException)
        {
        }

        return new WebSocketReceiveResult(0, WebSocketMessageType.Close, true, CloseStatus, CloseStatusDescription);
    }
}

internal sealed class FakeSecretStore : ISecretStore
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    public string? LoadWarning => null;
    public event EventHandler<string>? Changed;
    public string? Get(string name) => _values.TryGetValue(name, out var value) ? value : null;
    public bool Has(string name) => _values.ContainsKey(name);
    public void Set(string name, string? value)
    {
        if (string.IsNullOrEmpty(value)) { _values.Remove(name); }
        else { _values[name] = value; }
        Changed?.Invoke(this, name);
    }
}

internal sealed class FakeRuntimeInfo : IStreamRuntimeInfo
{
    public DateTimeOffset? LiveSince { get; set; }
    public event EventHandler? Changed;
    public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}

internal sealed class FakeLiveScene : ILiveSceneInfo
{
    public string? LiveScene { get; private set; }
    public DateTimeOffset? Since { get; private set; }
    public event EventHandler? Changed;
    public void Set(string? scene, DateTimeOffset? since)
    {
        LiveScene = scene;
        Since = since;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

internal sealed class FakeChatFeed : IChatFeed
{
    private readonly List<ChatMessage> _recent = [];
    public IReadOnlyList<ChatSourceStatus> Sources { get; } = [new(ChatPlatform.Twitch, ChatConnectionState.Connected, "sample_channel", null)];
    public int Watchers { get; private set; }
    public IReadOnlyList<ChatMessage> Recent => _recent;
    public IDisposable Watch() { Watchers++; return new Lease(this); }
    public event EventHandler<ChatMessage>? MessageReceived;
    public event EventHandler<ChatDeletion>? MessageDeleted;
    public event EventHandler? StateChanged;
    public void Add(ChatMessage message) { _recent.Add(message); MessageReceived?.Invoke(this, message); }
    public void Delete(ChatDeletion deletion) => MessageDeleted?.Invoke(this, deletion);
    public void RaiseState() => StateChanged?.Invoke(this, EventArgs.Empty);

    private sealed class Lease(FakeChatFeed owner) : IDisposable
    {
        private bool _closed;
        public void Dispose() { if (!_closed) { _closed = true; owner.Watchers--; } }
    }
}

internal sealed class FakeMediaLibrary : IMediaLibrary, IDisposable
{
    // A folder per test: test classes run in parallel, and a shared one gets deleted under the others.
    private readonly string _root = Path.Combine(AppContext.BaseDirectory, "overlay-test-media-" + Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, string> _paths = new(StringComparer.Ordinal);
    public FakeMediaLibrary() => Directory.CreateDirectory(_root);
    public void Add(string id, byte[] bytes)
    {
        var path = Path.Combine(_root, id);
        File.WriteAllBytes(path, bytes);
        _paths[id] = path;
    }

    public Task<MediaImportResult> ImportAsync(Stream content, string originalFileName, MediaKind? expected = null, CancellationToken cancellationToken = default) => Task.FromResult(MediaImportResult.Fail("Not used by these tests."));
    public Task<MediaImportResult> ImportFileAsync(string path, MediaKind? expected = null, CancellationToken cancellationToken = default) => Task.FromResult(MediaImportResult.Fail("Not used by these tests."));
    public string? GetPath(string? mediaId) => mediaId is not null && _paths.TryGetValue(mediaId, out var path) ? path : null;
    public void Delete(string? mediaId) { }
    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
