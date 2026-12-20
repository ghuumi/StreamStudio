using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;
using StreamStudio.Core;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Chat;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Platforms.Twitch.Chat;
using StreamStudio.Core.Tests.Storage;
using StreamStudio.IntegrationTests.Chat;
using StreamStudio.Overlay;

namespace StreamStudio.IntegrationTests.Overlay;

public sealed class OverlayPlaywrightTests
{
    internal const string PngId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.png";
    internal const string Mp3Id = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.mp3";
    internal const string WavId = "cccccccccccccccccccccccccccccccc.wav";

    [Fact]
    public async Task StageRenders()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator(".ss-stage")).ToBeVisibleAsync(Visible());
    }

    [Fact]
    public async Task ShowAndHideStickerUpdatesDomWithinOneSecondAndFades()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Stickers, s => s.Stickers.Add(new Sticker { Id = "sticker", MediaId = PngId, Visible = true, ShownAt = DateTimeOffset.UtcNow, Box = new LayoutBox { X = 700, Y = 260, Width = 240, Height = 180, Rotation = 18 } }));
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator("[data-item-id='sticker']")).ToBeVisibleAsync(Visible());

        // The exit animation lasts ~260 ms, which can fall between two Playwright polls, so record it as it happens.
        await page.EvaluateAsync("""
            () => {
              window.__sawStickerExit = false;
              new MutationObserver(() => {
                if (document.querySelector("[data-item-id='sticker'] .ss-exit")) { window.__sawStickerExit = true; }
              }).observe(document.body, { subtree: true, childList: true, attributes: true, attributeFilter: ['class'] });
            }
            """);
        fx.Studio.Update(StudioAreas.Stickers, s => s.Stickers[0].Visible = false);
        await page.WaitForFunctionAsync("() => window.__sawStickerExit === true", null, new PageWaitForFunctionOptions { Timeout = 1000 });
        await Assertions.Expect(page.Locator("[data-item-id='sticker']")).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions { Timeout = 1000 });

        fx.Studio.Update(StudioAreas.Stickers, s => { s.Stickers[0].Visible = true; s.Stickers[0].ShownAt = DateTimeOffset.UtcNow; });
        await Assertions.Expect(page.Locator("[data-item-id='sticker']")).ToBeVisibleAsync(Visible());
        await page.EvaluateAsync("() => window.__ssRenderer.setOptions({ animations: false })");
        fx.Studio.Update(StudioAreas.Stickers, s => s.Stickers[0].Visible = false);
        await Assertions.Expect(page.Locator("[data-item-id='sticker']")).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions { Timeout = 1000 });
    }

    [Fact]
    public async Task RotatedStickerKeepsBoundingBoxDuringAndAfterAnimation()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        fx.Studio.Update(StudioAreas.Stickers, s => s.Stickers.Add(new Sticker { Id = "rotated", MediaId = PngId, Visible = true, ShownAt = DateTimeOffset.UtcNow, Animation = ShowAnimation.Pop, Box = new LayoutBox { X = 760, Y = 300, Width = 260, Height = 150, Rotation = 35 } }));
        var locator = page.Locator("[data-item-id='rotated']");
        await Assertions.Expect(locator).ToBeVisibleAsync(Visible());
        var during = await locator.BoundingBoxAsync();
        await page.WaitForTimeoutAsync(600);
        var after = await locator.BoundingBoxAsync();
        Assert.NotNull(during);
        Assert.NotNull(after);
        Assert.InRange(Math.Abs(during!.Width - after!.Width), 0, 2);
        Assert.InRange(Math.Abs(during.Height - after.Height), 0, 2);
    }

    [Fact]
    public async Task GoalProgressUpdatesWithinOneSecond()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Goals, s => s.Goals.Add(new Goal { Id = "goal", Title = "Followers", Current = 2, Target = 10, Visible = true }));
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator("text=Followers  2 / 10")).ToBeVisibleAsync(Visible());
        fx.Studio.Update(StudioAreas.Goals, s => s.Goals[0].Current = 7);
        await Assertions.Expect(page.Locator("text=Followers  7 / 10")).ToBeVisibleAsync(Visible());
    }

    [Fact]
    public async Task RingGoalShowsTrackAndKeepsItsLabelInsideTheBox()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Goals, s =>
        {
            s.Goals.Add(new Goal { Id = "ring-empty", Title = "Sub goal", Current = 0, Target = 50, Unit = "subs", Style = GoalStyle.Ring, Visible = true, Box = new LayoutBox { X = 700, Y = 120, Width = 200, Height = 240 } });
            s.Goals.Add(new Goal { Id = "ring-part", Title = "Follower goal", Current = 32, Target = 50, Unit = "followers", Style = GoalStyle.Ring, Visible = true, Box = new LayoutBox { X = 1000, Y = 120, Width = 200, Height = 240 } });
        });
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator("[data-item-id='ring-part'] .ss-goal-ring")).ToBeVisibleAsync(Visible());
        await Assertions.Expect(page.Locator("[data-item-id='ring-empty'] .ss-goal-ring-track")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("[data-item-id='ring-empty'] .ss-goal-ring-fill")).ToHaveCSSAsync("opacity", "0");
        await Assertions.Expect(page.Locator("[data-item-id='ring-part'] .ss-goal-ring-fill")).ToHaveCSSAsync("opacity", "1");
        foreach (var id in new[] { "ring-empty", "ring-part" })
        {
            var item = await page.Locator($"[data-item-id='{id}']").BoundingBoxAsync();
            var label = await page.Locator($"[data-item-id='{id}'] .ss-goal-label").BoundingBoxAsync();
            Assert.NotNull(item);
            Assert.NotNull(label);
            Assert.True(label!.X >= item!.X - 1 && label.X + label.Width <= item.X + item.Width + 1, $"{id}: label spans {label.X:0}-{label.X + label.Width:0} but its box is {item.X:0}-{item.X + item.Width:0}");
        }
        if (ShotsDir() is { } shots)
        {
            Directory.CreateDirectory(shots);
            await ApplyBusyBackgroundAsync(page);
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shots, "goal-rings.png"), FullPage = true });
        }
    }

    [Fact]
    public async Task TickerScrolls()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Texts, s => s.Texts.Add(new TextItem { Id = "ticker", Kind = TextKind.Ticker, Text = "Welcome to Stream Studio", Visible = true, Box = new LayoutBox { X = 560, Y = 920, Width = 800, Height = 80 } }));
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator(".ss-ticker-text")).ToBeVisibleAsync(Visible());
        var before = await page.Locator(".ss-ticker-text").EvaluateAsync<string>("e => getComputedStyle(e).transform");
        await page.WaitForTimeoutAsync(700);
        var after = await page.Locator(".ss-ticker-text").EvaluateAsync<string>("e => getComputedStyle(e).transform");
        Assert.NotEqual(before, after);
    }

    [Fact]
    public async Task TextsShowOnlyInTheirScenesAsTheLiveSceneChanges()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.LiveScene.Set("Game", DateTimeOffset.UtcNow);
        fx.Studio.Update(StudioAreas.Texts, s =>
        {
            s.Texts.Add(new TextItem { Id = "everywhere", Kind = TextKind.Banner, Text = "On every scene", Visible = true, Box = new LayoutBox { X = 100, Y = 100, Width = 560, Height = 100 } });
            s.Texts.Add(new TextItem { Id = "game", Kind = TextKind.Banner, Text = "Game only", Scenes = ["Game"], Visible = true, Box = new LayoutBox { X = 100, Y = 300, Width = 560, Height = 100 } });
            s.Texts.Add(new TextItem { Id = "break", Kind = TextKind.Banner, Text = "Break only", Scenes = ["Break"], Visible = true, Box = new LayoutBox { X = 100, Y = 500, Width = 560, Height = 100 } });
            s.Texts.Add(new TextItem { Id = "nowhere", Kind = TextKind.Banner, Text = "On no scene", Scenes = [], Visible = true, Box = new LayoutBox { X = 100, Y = 700, Width = 560, Height = 100 } });
        });
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator("[data-item-id='game']")).ToBeVisibleAsync(Visible());
        await Assertions.Expect(page.Locator("[data-item-id='everywhere']")).ToBeVisibleAsync(Visible());
        await Assertions.Expect(page.Locator("[data-item-id='break']")).ToHaveCountAsync(0, Soon());
        await Assertions.Expect(page.Locator("[data-item-id='nowhere']")).ToHaveCountAsync(0, Soon());

        fx.LiveScene.Set("Break", DateTimeOffset.UtcNow);
        await Assertions.Expect(page.Locator("[data-item-id='break']")).ToBeVisibleAsync(new() { Timeout = 2000 });
        await Assertions.Expect(page.Locator("[data-item-id='game']")).ToHaveCountAsync(0, Soon());
        await Assertions.Expect(page.Locator("[data-item-id='everywhere']")).ToBeVisibleAsync(Visible());
        await Assertions.Expect(page.Locator("[data-item-id='nowhere']")).ToHaveCountAsync(0, Soon());

        // The text for the new scene comes in with its animation; the one on every scene just stays.
        await Assertions.Expect(page.Locator("[data-item-id='break'] .ss-item-inner")).ToHaveClassAsync(new Regex("ss-anim-slide"));
        await Assertions.Expect(page.Locator("[data-item-id='everywhere'] .ss-item-inner")).Not.ToHaveClassAsync(new Regex("ss-anim-"));
    }

    [Fact]
    public async Task SceneTitleNamesItsSceneThenGoesAndComesBackWhenTheSceneDoes()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Texts, s => s.Texts.Add(new TextItem { Id = "title", Kind = TextKind.Banner, Text = "Now: {scene}", SceneIntroSeconds = 2, Visible = true, Box = new LayoutBox { X = 100, Y = 100, Width = 800, Height = 100 } }));
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);

        // The scene goes on air once the page is connected, so a slow browser start can't use up its two-second intro.
        await EventuallyAsync(() => fx.App.Services.GetRequiredService<IOverlayInfo>().BrowserClientCount == 1);
        fx.LiveScene.Set("Just chatting", DateTimeOffset.UtcNow);
        await Assertions.Expect(page.Locator("[data-item-id='title'] .ss-banner-text")).ToHaveTextAsync("Now: Just chatting", new() { Timeout = 2000 });
        await Assertions.Expect(page.Locator("[data-item-id='title']")).ToHaveCountAsync(0, new() { Timeout = 6000 });

        fx.LiveScene.Set("Playing", DateTimeOffset.UtcNow);
        await Assertions.Expect(page.Locator("[data-item-id='title'] .ss-banner-text")).ToHaveTextAsync("Now: Playing", new() { Timeout = 2000 });
        await Assertions.Expect(page.Locator("[data-item-id='title'] .ss-item-inner")).ToHaveClassAsync(new Regex("ss-anim-slide"));
        await Assertions.Expect(page.Locator("[data-item-id='title']")).ToHaveCountAsync(0, new() { Timeout = 6000 });
    }

    [Fact]
    public async Task TextStaysWhenItsSceneComesBackBeforeItHasFadedOut()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Texts, s => s.Texts.Add(new TextItem { Id = "game", Kind = TextKind.Banner, Text = "Game only", Scenes = ["Game"], Visible = true, Box = new LayoutBox { X = 100, Y = 300, Width = 560, Height = 100 } }));
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenPreviewPageAsync(browser, fx);
        // Drawn the way the stream draws it, following the scene on air, with no other messages coming in.
        await page.EvaluateAsync("() => window.__ssRenderer.setOptions({ showHidden: false, showSafeZone: false })");
        string StateOn(string scene, int seq) => JsonSerializer.Serialize(new { type = "state", seq, serverTime = DateTimeOffset.UtcNow, liveSince = (DateTimeOffset?)null, scene, sceneSince = DateTimeOffset.UtcNow, state = fx.Studio.Current }, StudioJson.Wire);

        // Game, Break and Game again, all at once, so the text is back before its 260 ms fade-out has ended.
        var wasFading = await page.EvaluateAsync<bool>("""
            messages => new Promise(resolve => {
              window.__ssRenderer.handleMessage(messages[0]);
              window.__ssRenderer.handleMessage(messages[1]);
              const fading = document.querySelector("[data-item-id='game']")?.classList.contains('ss-exiting') === true;
              window.__ssRenderer.handleMessage(messages[2]);
              // Timers run in order, so the fade-out's own timer has run by the time this one does.
              setTimeout(() => resolve(fading), 600);
            })
            """, new[] { StateOn("Game", 2), StateOn("Break", 3), StateOn("Game", 4) });
        Assert.True(wasFading, "The text didn't start to fade out when its scene went off air.");

        var game = page.Locator("[data-item-id='game']");
        await Assertions.Expect(game).ToBeVisibleAsync(Visible());
        await Assertions.Expect(game).Not.ToHaveClassAsync(new Regex("ss-exiting"));
        await Assertions.Expect(game.Locator(".ss-banner-text")).ToHaveTextAsync("Game only");
    }

    [Fact]
    public async Task SocialBarScrollsOrStandsStillAndShowsEachAccount()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.All, s =>
        {
            s.Socials.Add(new SocialLink { Id = "tw", Network = "twitch", Handle = "sample_channel" });
            s.Socials.Add(new SocialLink { Id = "yt", Network = "youtube", Handle = "sample" });
            s.Socials.Add(new SocialLink { Id = "off", Network = "kick", Handle = "switched_off", Enabled = false });
            s.Texts.Add(new TextItem { Id = "scrolling", Kind = TextKind.Socials, SocialLayout = SocialLayout.Scroll, Visible = true, Box = new LayoutBox { X = 100, Y = 300, Width = 900, Height = 84 }, Style = new TextStyle { FontSize = 40 } });
            s.Texts.Add(new TextItem { Id = "still", Kind = TextKind.Socials, SocialLayout = SocialLayout.Static, Visible = true, Box = new LayoutBox { X = 100, Y = 500, Width = 900, Height = 84 }, Style = new TextStyle { FontSize = 40 } });
        });
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator("[data-item-id='scrolling'] .ss-social")).ToHaveCountAsync(2, Soon());
        await Assertions.Expect(page.Locator("[data-item-id='still'] .ss-social")).ToHaveCountAsync(2, Soon());

        // Twitch has its logo; a network without one is a name in a coloured badge. A switched-off account isn't shown.
        await Assertions.Expect(page.Locator("[data-item-id='still'] [data-network='twitch'] img.ss-social-icon")).ToHaveCountAsync(1, Soon());
        await Assertions.Expect(page.Locator("[data-item-id='still'] [data-network='twitch'] .ss-social-label")).ToHaveTextAsync("sample_channel");
        await Assertions.Expect(page.Locator("[data-item-id='still'] [data-network='youtube'] .ss-social-badge")).ToHaveTextAsync("YouTube");
        await Assertions.Expect(page.Locator("[data-item-id='still'] [data-network='youtube'] .ss-social-label")).ToHaveTextAsync("@sample");
        await Assertions.Expect(page.Locator("[data-item-id='still'] [data-network='kick']")).ToHaveCountAsync(0, Soon());
        Assert.True(await page.Locator("[data-item-id='still'] img.ss-social-icon").EvaluateAsync<bool>("e => e.complete && e.naturalWidth > 0"), "The Twitch logo didn't load.");

        // The standing bar sits still inside its box; the scrolling one moves.
        var item = await page.Locator("[data-item-id='still']").BoundingBoxAsync();
        Assert.NotNull(item);
        foreach (var entry in await page.Locator("[data-item-id='still'] .ss-social").AllAsync())
        {
            var box = await entry.BoundingBoxAsync();
            Assert.NotNull(box);
            Assert.True(box!.X >= item!.X - 1 && box.X + box.Width <= item.X + item.Width + 1, $"An account sticks out of the standing bar: {box.X:0}+{box.Width:0} in {item.X:0}+{item.Width:0}");
        }

        Assert.Equal("none", await page.Locator("[data-item-id='still'] .ss-socials-strip").EvaluateAsync<string>("e => getComputedStyle(e).animationName"));
        var strip = page.Locator("[data-item-id='scrolling'] .ss-socials-strip");
        var before = await strip.EvaluateAsync<string>("e => getComputedStyle(e).transform");
        await page.WaitForTimeoutAsync(700);
        var after = await strip.EvaluateAsync<string>("e => getComputedStyle(e).transform");
        Assert.NotEqual(before, after);

        if (ShotsDir() is { } shots)
        {
            Directory.CreateDirectory(shots);
            await ApplyBusyBackgroundAsync(page);
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shots, "social-bars.png"), FullPage = true });
        }
    }

    [Fact]
    public async Task SocialBarStaysOffTheStreamUntilThereIsAnAccountToShow()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Texts, s => s.Texts.Add(new TextItem { Id = "bar", Kind = TextKind.Socials, SocialLayout = SocialLayout.Static, Visible = true, Box = new LayoutBox { X = 100, Y = 900, Width = 900, Height = 84 }, Style = new TextStyle { FontSize = 40 } }));
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator("[data-item-id='bar']")).ToHaveCountAsync(0, Soon());

        fx.Studio.Update(StudioAreas.Socials, s => s.Socials.Add(new SocialLink { Id = "tw", Network = "twitch", Handle = "sample_channel" }));
        await Assertions.Expect(page.Locator("[data-item-id='bar'] .ss-social")).ToHaveCountAsync(1, new() { Timeout = 2000 });

        fx.Studio.Update(StudioAreas.Socials, s => s.Socials[0].Enabled = false);
        await Assertions.Expect(page.Locator("[data-item-id='bar']")).ToHaveCountAsync(0, new() { Timeout = 2000 });
    }

    [Fact]
    public async Task ScreenTurnsOnAndOff()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Screens, s => s.Screens.Add(new Screen { Id = "screen", Title = "Be right back", Subtitle = "Stretch and hydrate" }));
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        fx.Studio.Update(StudioAreas.Screens, s => s.ActiveScreenId = "screen");
        await Assertions.Expect(page.Locator("text=Be right back")).ToBeVisibleAsync(Visible());
        fx.Studio.Update(StudioAreas.Screens, s => s.ActiveScreenId = null);
        await Assertions.Expect(page.Locator("text=Be right back")).Not.ToBeVisibleAsync(Visible());
    }

    [Fact]
    public async Task CountdownTicks()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Timers, s => s.Timers.Add(new StreamTimer { Id = "timer", Kind = TimerKind.Countdown, DurationMs = 60_000, State = TimerRunState.Running, RunningSince = DateTimeOffset.UtcNow, Visible = true }));
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator(".ss-timer-value")).ToBeVisibleAsync(Visible());
        var before = await page.Locator(".ss-timer-value").TextContentAsync();
        await page.WaitForTimeoutAsync(1250);
        var after = await page.Locator(".ss-timer-value").TextContentAsync();
        Assert.NotEqual(before, after);
    }

    [Fact]
    public async Task TimerTextShrinksToFitSmallBoxesButKeepsItsSizeWhenItFits()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Timers, s =>
        {
            s.Timers.Add(new StreamTimer { Id = "default", Label = "Starting in", Kind = TimerKind.Countdown, DurationMs = 300_000, Visible = true, Box = new LayoutBox { X = 200, Y = 100, Width = 420, Height = 140 } });
            s.Timers.Add(new StreamTimer { Id = "small", Label = "Be right back timer", Kind = TimerKind.Countdown, DurationMs = 3_900_000, Visible = true, Style = new TextStyle { FontSize = 110 }, Box = new LayoutBox { X = 800, Y = 100, Width = 260, Height = 90 } });
        });
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator("[data-item-id='small'] .ss-timer-value")).ToHaveTextAsync("1:05:00", new() { Timeout = 15_000 });
        await Assertions.Expect(page.Locator("[data-item-id='default'] .ss-item-inner")).ToHaveCSSAsync("font-size", "72px");
        var shrunk = await page.Locator("[data-item-id='small'] .ss-item-inner").EvaluateAsync<double>("e => parseFloat(getComputedStyle(e).fontSize)");
        Assert.InRange(shrunk, 10, 60);
        foreach (var id in new[] { "default", "small" })
        {
            var item = await page.Locator($"[data-item-id='{id}']").BoundingBoxAsync();
            Assert.NotNull(item);
            foreach (var part in new[] { ".ss-timer-label", ".ss-timer-value" })
            {
                var box = await page.Locator($"[data-item-id='{id}'] {part}").BoundingBoxAsync();
                Assert.NotNull(box);
                Assert.True(box!.X >= item!.X - 1 && box.X + box.Width <= item.X + item.Width + 1 && box.Y >= item.Y - 1 && box.Y + box.Height <= item.Y + item.Height + 1,
                    $"{id} {part}: {box.X:0},{box.Y:0} {box.Width:0}x{box.Height:0} is outside its box {item.X:0},{item.Y:0} {item.Width:0}x{item.Height:0}");
            }
        }
        if (ShotsDir() is { } shots)
        {
            Directory.CreateDirectory(shots);
            await ApplyBusyBackgroundAsync(page);
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shots, "timer-fit.png"), FullPage = true });
        }
    }

    [Fact]
    public async Task BannerTextShrinksToFitItsBoxButNeverBelowHalfSize()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Texts, s =>
        {
            var template = StreamStudio.Core.Presentation.Widgets.TextWidgetTemplates.Create(StreamStudio.Core.Presentation.Widgets.TextWidgetTemplates.All[0]);
            template.Id = "template";
            s.Texts.Add(template);
            s.Texts.Add(new TextItem { Id = "short", Kind = TextKind.Banner, Text = "Hi", Visible = true, Box = new LayoutBox { X = 100, Y = 300, Width = 560, Height = 100 } });
            s.Texts.Add(new TextItem { Id = "medium", Kind = TextKind.Banner, Text = "New video every Friday at 6 pm", Visible = true, Box = new LayoutBox { X = 100, Y = 450, Width = 560, Height = 100 } });
            s.Texts.Add(new TextItem { Id = "long", Kind = TextKind.Banner, Text = "Thanks for hanging out tonight, see you all again next Friday at 6 pm", Visible = true, Box = new LayoutBox { X = 100, Y = 600, Width = 560, Height = 100 } });
        });
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        await Assertions.Expect(page.Locator("[data-item-id='short'] .ss-item-inner")).ToHaveCSSAsync("font-size", "48px");
        foreach (var id in new[] { "template", "medium" })
        {
            var fits = await page.Locator($"[data-item-id='{id}'] .ss-banner-text").EvaluateAsync<bool>("e => e.scrollWidth <= e.clientWidth + 1");
            Assert.True(fits, $"{id} banner text is cut off");
        }
        var medium = await page.Locator("[data-item-id='medium'] .ss-item-inner").EvaluateAsync<double>("e => parseFloat(getComputedStyle(e).fontSize)");
        Assert.InRange(medium, 25, 47);
        await Assertions.Expect(page.Locator("[data-item-id='long'] .ss-item-inner")).ToHaveCSSAsync("font-size", "24px");

        fx.Studio.Update(StudioAreas.Texts, s => s.Texts.First(t => t.Id == "short").Text = "Hi again, this banner is now much longer");
        await Assertions.Expect(page.Locator("[data-item-id='short'] .ss-banner-text")).ToHaveTextAsync("Hi again, this banner is now much longer", new() { Timeout = 5_000 });
        var grown = await page.Locator("[data-item-id='short'] .ss-item-inner").EvaluateAsync<double>("e => parseFloat(getComputedStyle(e).fontSize)");
        Assert.InRange(grown, 24, 47);
        if (ShotsDir() is { } shots)
        {
            Directory.CreateDirectory(shots);
            await ApplyBusyBackgroundAsync(page);
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shots, "banner-fit.png"), FullPage = true });
        }
    }

    [Fact]
    public async Task SoundWithObsStubCreatesAndPlaysAudioElement()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.Soundboards[0].Sounds.Add(new SoundItem { Id = "sound", MediaId = Mp3Id }));
        await using var browser = await LaunchBrowserAsync(withAudioStub: true);
        var page = await OpenOverlayAsync(browser, fx, audio: true);
        fx.Events.PlaySound("sound");
        await page.WaitForFunctionAsync("() => window.__played.length > 0", null, new PageWaitForFunctionOptions { Timeout = 1000 });
    }

    [Fact]
    public async Task RewardSoundWaitsForBrowserPlaybackCompletion()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.SoundsOnStream = true);
        await using var browser = await LaunchBrowserAsync(withAudioStub: true);
        var page = await OpenOverlayAsync(browser, fx, audio: true);
        var info = fx.App.Services.GetRequiredService<IOverlayInfo>();
        await EventuallyAsync(() => info.ObsClientCount == 1);
        var playback = fx.App.Services.GetRequiredService<IConfirmedSoundPlayback>();

        var result = playback.PlayAsync("reward-test", Mp3Id, 0.5, CancellationToken.None);
        await page.WaitForFunctionAsync("() => window.__sounds.length === 1", null, new PageWaitForFunctionOptions { Timeout = 5000 });
        Assert.False(result.IsCompleted);
        Assert.Equal(0, await page.Locator(".ss-alert").CountAsync());
        await page.EvaluateAsync("() => window.__sounds[0].onended()");
        Assert.True(await result.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task RewardSoundCompletesWithRealBrowserAudio()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Soundboards, s => s.SoundsOnStream = true);
        await using var browser = await LaunchBrowserAsync(allowAutoplay: true);
        var context = await browser.NewContextAsync();
        await context.AddInitScriptAsync("window.obsstudio = {};");
        await OpenOverlayAsync(browser, fx);
        await EventuallyAsync(() => fx.App.Services.GetRequiredService<IOverlayInfo>().ObsClientCount == 1);
        var playback = fx.App.Services.GetRequiredService<IConfirmedSoundPlayback>();
        Assert.True(await playback.PlayAsync("real-reward-test", WavId, 0.5, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task HtmlInChatRendersAsText()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        fx.Studio.Update(StudioAreas.Chat, s => s.Chat.Enabled = true);
        await using var browser = await LaunchBrowserAsync();
        var page = await OpenOverlayAsync(browser, fx);
        fx.Chat.Add(new ChatMessage("m1", "viewer", "Viewer", "#ff00aa", [new ChatFragment("<script>bad()</script>")], ["vip"], false, DateTimeOffset.UtcNow, ChatPlatform.Twitch));
        await Assertions.Expect(page.Locator("text=<script>bad()</script>")).ToBeVisibleAsync(Visible());
        Assert.Equal(0, await page.Locator("script", new PageLocatorOptions { HasTextString = "bad()" }).CountAsync());
    }

    [Fact]
    public async Task TwitchChatFromALocalStandInShowsWithItsLogoAndRemovalsApply()
    {
        AssertIntegration();
        await using var twitch = await FakeTwitchChatServer.StartAsync();
        Assert.InRange(twitch.Port, FakeTwitchChatServer.FirstPort, FakeTwitchChatServer.LastPort);
        await using var fx = await IntegrationOverlayHost.StartAsync(twitch.Uri);
        var feed = fx.App.Services.GetRequiredService<IChatFeed>();

        // Nothing connects while nothing shows chat, and Twitch is the only chat read.
        await Task.Delay(300);
        Assert.Equal(0, twitch.Connections);
        Assert.Equal([ChatPlatform.Twitch], feed.Sources.Select(s => s.Platform));

        fx.Studio.Update(StudioAreas.Chat, s => { s.Chat.Enabled = true; s.Chat.Channel = "studio_e2e_channel"; });
        Assert.Equal("studio_e2e_channel", await twitch.WaitForJoinAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains("PASS SCHMOOPIIE", twitch.Received);
        Assert.Contains(twitch.Received, l => l.StartsWith("NICK justinfan", StringComparison.Ordinal));
        await twitch.SendAsync(":tmi.twitch.tv ROOMSTATE #studio_e2e_channel");
        await EventuallyAsync(() => feed.Sources.Single().State == ChatConnectionState.Connected);

        await using var browser = await LaunchBrowserAsync();
        var context = await browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 720 } });
        var page = await context.NewPageAsync();
        var outside = new List<string>();
        // Emote pictures come from Twitch's picture server: answer them here, so the test never leaves this PC.
        await page.RouteAsync(url => !url.StartsWith(fx.Url, StringComparison.Ordinal), async route =>
        {
            lock (outside) outside.Add(route.Request.Url);
            if (route.Request.Url.StartsWith("https://static-cdn.jtvnw.net/emoticons/", StringComparison.Ordinal))
            {
                await route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "image/png", BodyBytes = OnePixelPng });
            }
            else
            {
                await route.AbortAsync();
            }
        });
        var response = await page.GotoAsync(fx.Url + "/overlay?token=" + fx.Token);
        Assert.Equal(200, response?.Status);
        await page.Locator(".ss-stage").WaitForAsync(new LocatorWaitForOptions { Timeout = 1000 });

        await twitch.SendAsync("@badges=moderator/1;color=#22C55E;display-name=HelpfulMod;emotes=25:6-10;id=m1 :helpfulmod!helpfulmod@helpfulmod.tmi.twitch.tv PRIVMSG #studio_e2e_channel :hello Kappa");
        await twitch.SendAsync("@display-name=Viewer;id=m2 :viewer!viewer@viewer.tmi.twitch.tv PRIVMSG #studio_e2e_channel :first");
        await twitch.SendAsync("@display-name=Viewer;id=m3 :viewer!viewer@viewer.tmi.twitch.tv PRIVMSG #studio_e2e_channel :second");
        await twitch.SendAsync("@display-name=Other;id=m4 :other!other@other.tmi.twitch.tv PRIVMSG #studio_e2e_channel :stays");

        var rows = page.Locator(".ss-chat-message");
        await Assertions.Expect(rows).ToHaveCountAsync(4, Soon());
        var first = page.Locator(".ss-chat-message[data-message-id='m1']");
        await Assertions.Expect(first).ToHaveAttributeAsync("data-platform", "twitch");
        var logo = first.Locator("img.ss-chat-platform");
        await Assertions.Expect(logo).ToHaveAttributeAsync("alt", "Twitch");
        await Assertions.Expect(logo).ToHaveAttributeAsync("src", new Regex("/overlay/assets/platform-twitch\\.svg$"));
        await page.WaitForFunctionAsync("() => { const img = document.querySelector(\".ss-chat-message[data-message-id='m1'] img.ss-chat-platform\"); return !!img && img.complete && img.naturalWidth > 0; }", null, new PageWaitForFunctionOptions { Timeout = 2000 });
        await Assertions.Expect(first.Locator(".ss-chat-badge-mod")).ToHaveTextAsync("MOD");
        await Assertions.Expect(first.Locator(".ss-chat-name")).ToHaveCSSAsync("color", "rgb(34, 197, 94)");
        await Assertions.Expect(first.Locator("img.ss-chat-emote")).ToHaveAttributeAsync("src", "https://static-cdn.jtvnw.net/emoticons/v2/25/default/dark/2.0");
        await Assertions.Expect(page.Locator(".ss-chat-message[data-platform='twitch'] img.ss-chat-platform[alt='Twitch']")).ToHaveCountAsync(4, Soon());

        // A deleted message, then a timeout: only those messages go.
        await twitch.SendAsync("@login=viewer;target-msg-id=m2 :tmi.twitch.tv CLEARMSG #studio_e2e_channel :first");
        await Assertions.Expect(page.Locator(".ss-chat-message[data-message-id='m2']")).ToHaveCountAsync(0, Soon());
        await twitch.SendAsync("@ban-duration=600 :tmi.twitch.tv CLEARCHAT #studio_e2e_channel :viewer");
        await Assertions.Expect(page.Locator(".ss-chat-message[data-message-id='m3']")).ToHaveCountAsync(0, Soon());
        await Assertions.Expect(rows).ToHaveCountAsync(2, Soon());

        // The logos can be hidden on stream.
        fx.Studio.Update(StudioAreas.Chat, s => s.Chat.ShowPlatformLogos = false);
        await Assertions.Expect(page.Locator(".ss-chat-message img.ss-chat-platform")).ToHaveCountAsync(0, Soon());
        await Assertions.Expect(rows).ToHaveCountAsync(2, Soon());

        // A chat clear empties the box.
        await twitch.SendAsync(":tmi.twitch.tv CLEARCHAT #studio_e2e_channel");
        await Assertions.Expect(rows).ToHaveCountAsync(0, Soon());

        // Turning the chat box off closes the connection. Only the emote server was asked for anything outside.
        fx.Studio.Update(StudioAreas.Chat, s => s.Chat.Enabled = false);
        await EventuallyAsync(() => twitch.OpenConnections == 0);
        Assert.Equal(1, twitch.Connections);
        Assert.DoesNotContain(twitch.Received, l => l.StartsWith("PRIVMSG", StringComparison.Ordinal));
        lock (outside)
        {
            Assert.NotEmpty(outside);
            Assert.All(outside, url => Assert.StartsWith("https://static-cdn.jtvnw.net/emoticons/", url, StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task WrongTokenReturns401()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        await using var browser = await LaunchBrowserAsync();
        var page = await browser.NewPageAsync();
        var response = await page.GotoAsync(fx.Url + "/overlay?token=wrong");
        Assert.Equal(401, response?.Status);
    }

    [Fact]
    public async Task ForeignOriginWebSocketIsRejected()
    {
        AssertIntegration();
        await using var fx = await IntegrationOverlayHost.StartAsync();
        using var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("Origin", "http://evil.example");
        await Assert.ThrowsAnyAsync<WebSocketException>(() => ws.ConnectAsync(new Uri(fx.Url.Replace("http://", "ws://", StringComparison.Ordinal) + "/overlay/ws?token=" + fx.Token), CancellationToken.None));
    }

    [Fact]
    public async Task ScreenshotPolishScenarios()
    {
        AssertIntegration();
        var shotDir = ShotsDir() ?? Path.Combine(AppContext.BaseDirectory, "shots", "overlay");
        Directory.CreateDirectory(shotDir);
        var oldStage = Path.Combine(shotDir, "overlay-stage.png");
        if (File.Exists(oldStage)) { File.Delete(oldStage); }

        await using (var fx = await IntegrationOverlayHost.StartAsync())
        {
            ConfigureAllItems(fx.Studio);
            var chat1 = new ChatMessage("c1", "mod", "Moderator", "#60a5fa", [new ChatFragment("Welcome in! "), new ChatFragment("Kappa", "25")], ["moderator"], false, DateTimeOffset.UtcNow, ChatPlatform.Twitch);
            var chat2 = new ChatMessage("c2", "vip", "VIP Viewer", "#f472b6", [new ChatFragment("waves hello")], ["vip", "subscriber"], true, DateTimeOffset.UtcNow, ChatPlatform.Twitch);
            fx.Chat.Add(chat1);
            fx.Chat.Add(chat2);
            await using var browser = await LaunchBrowserAsync();
            var page = await OpenPreviewPageAsync(browser, fx);
            await ApplyBusyBackgroundAsync(page);
            await SendPreviewChatAsync(page, chat1);
            await SendPreviewChatAsync(page, chat2);
            await page.WaitForFunctionAsync("() => { const img = document.querySelector(\"[data-item-id='sticker'] img\"); return img && img.naturalWidth > 0; }", null, new PageWaitForFunctionOptions { Timeout = 1000 });
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shotDir, "all-items-safe-zone.png"), FullPage = true });
            var obsPage = await OpenOverlayAsync(browser, fx);
            await ApplyBusyBackgroundAsync(obsPage);
            await obsPage.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shotDir, "all-items-obs.png"), FullPage = true });
            fx.Studio.Update(StudioAreas.Screens, s => s.ActiveScreenId = "brb");
            await Assertions.Expect(obsPage.Locator("text=Be right back")).ToBeVisibleAsync(Visible());
            await obsPage.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shotDir, "brb-screen-timer.png"), FullPage = true });
        }

        await using (var fx = await IntegrationOverlayHost.StartAsync())
        {
            fx.Studio.Update(StudioAreas.Goals, s => s.Goals.Add(new Goal { Id = "goal", Title = "Follower goal", Current = 100, Target = 100, Visible = true, Box = new LayoutBox { X = 680, Y = 90, Width = 560, Height = 120 } }));
            await using var browser = await LaunchBrowserAsync();
            var page = await OpenOverlayAsync(browser, fx);
            await ApplyBusyBackgroundAsync(page);
            fx.Events.Celebrate("goal");
            await page.WaitForTimeoutAsync(500);
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shotDir, "goal-celebration.png"), FullPage = true });
            await Assertions.Expect(page.Locator(".ss-celebration")).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions { Timeout = 4000 });
        }

        await using (var fx = await IntegrationOverlayHost.StartAsync())
        {
            fx.Studio.Update(StudioAreas.Chat, s => { s.Chat.Enabled = true; s.Chat.Box = new LayoutBox { X = 1120, Y = 180, Width = 690, Height = 650 }; s.Chat.FadeAfterSeconds = 30; });
            fx.Chat.Add(new ChatMessage("m1", "streamer", "Alex", "#EF4444", [new ChatFragment("Okay chat, final run starts now "), new ChatFragment("Kappa", "25")], ["broadcaster"], false, DateTimeOffset.UtcNow, ChatPlatform.Twitch));
            fx.Chat.Add(new ChatMessage("m2", "mod", "HelpfulMod", "#22C55E", [new ChatFragment("Please keep spoilers out of chat - this sentence is intentionally long so we can verify wrapping in the bubble.")], ["moderator"], false, DateTimeOffset.UtcNow, ChatPlatform.Twitch));
            fx.Chat.Add(new ChatMessage("m3", "vip", "SparkleVIP", "#EC4899", [new ChatFragment("this overlay looks cute")], ["vip"], true, DateTimeOffset.UtcNow, ChatPlatform.Twitch));
            fx.Chat.Add(new ChatMessage("m4", "sub", "Subscriber", "#A78BFA", [new ChatFragment("Love the new alerts!")], ["subscriber"], false, DateTimeOffset.UtcNow, ChatPlatform.Twitch));
            fx.Chat.Add(new ChatMessage("m5", "viewer", "Viewer", "#FBBF24", [new ChatFragment("emote check "), new ChatFragment("PogChamp", "305954156")], [], false, DateTimeOffset.UtcNow, ChatPlatform.Twitch));
            fx.Chat.Add(new ChatMessage("m6", "founder", "Founder", "#60A5FA", [new ChatFragment("Founder badge reporting in")], ["founder"], false, DateTimeOffset.UtcNow, ChatPlatform.Twitch));
            await using var browser = await LaunchBrowserAsync();
            var page = await OpenOverlayAsync(browser, fx);
            await ApplyBusyBackgroundAsync(page);
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shotDir, "chat-badges-emote-action.png"), FullPage = true });
        }

        await using (var fx = await IntegrationOverlayHost.StartAsync())
        {
            fx.Studio.Update(StudioAreas.Texts, s =>
            {
                s.Texts.Add(new TextItem { Id = "lower", Kind = TextKind.LowerThird, Text = "Alex Example", Subtitle = "Cozy chaos stream", Visible = true, Box = new LayoutBox { X = 120, Y = 760, Width = 620, Height = 128 } });
                s.Texts.Add(new TextItem { Id = "banner", Kind = TextKind.Banner, Text = "New video every Friday", Visible = true, Box = new LayoutBox { X = 730, Y = 600, Width = 620, Height = 82 } });
                s.Texts.Add(new TextItem { Id = "ticker", Kind = TextKind.Ticker, Text = "Thanks for hanging out - hydrate check - clips are welcome", Visible = true, Box = new LayoutBox { X = 500, Y = 960, Width = 920, Height = 74 } });
            });
            await using var browser = await LaunchBrowserAsync();
            var page = await OpenOverlayAsync(browser, fx);
            await ApplyBusyBackgroundAsync(page);
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shotDir, "lower-third-banner-ticker.png"), FullPage = true });
        }

        await using (var fx = await IntegrationOverlayHost.StartAsync())
        {
            fx.Studio.Update(StudioAreas.Stickers, s => s.Stickers.Add(new Sticker { Id = "missing", MediaId = "cccccccccccccccccccccccccccccccc.png", Visible = true, Box = new LayoutBox { X = 760, Y = 320, Width = 400, Height = 260, Rotation = -8 } }));
            await using var browser = await LaunchBrowserAsync();
            var page = await OpenOverlayAsync(browser, fx);
            await ApplyBusyBackgroundAsync(page);
            await page.EvaluateAsync("() => window.__ssRenderer.setOptions({ showHidden: true })");
            await Assertions.Expect(page.Locator("text=File missing")).ToBeVisibleAsync(Visible());
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(shotDir, "missing-media-preview.png"), FullPage = true });
        }
    }

    private static void ConfigureAllItems(InMemoryStudio studio)
    {
        studio.Update(StudioAreas.All, s =>
        {
            s.Chat.Enabled = true;
            s.Chat.Box = new LayoutBox { X = 1375, Y = 250, Width = 490, Height = 560 };
            s.Stickers.Add(new Sticker { Id = "sticker", MediaId = PngId, Visible = true, ShownAt = DateTimeOffset.UtcNow, Box = new LayoutBox { X = 835, Y = 280, Width = 250, Height = 250, Rotation = -12 } });
            s.Goals.Add(new Goal { Id = "goal", Title = "Follower goal", Current = 64, Target = 100, Visible = true, Box = new LayoutBox { X = 685, Y = 70, Width = 430, Height = 108 } });
            s.Timers.Add(new StreamTimer { Id = "timer", Label = "BRB timer", Kind = TimerKind.Countdown, DurationMs = 300_000, State = TimerRunState.Running, RunningSince = DateTimeOffset.UtcNow, Visible = true, Box = new LayoutBox { X = 1250, Y = 70, Width = 360, Height = 110 } });
            s.Texts.Add(new TextItem { Id = "banner", Kind = TextKind.Banner, Text = "New video every Friday", Visible = true, Box = new LayoutBox { X = 690, Y = 705, Width = 610, Height = 78 } });
            s.Texts.Add(new TextItem { Id = "lower", Kind = TextKind.LowerThird, Text = "Alex Example", Subtitle = "Cozy chaos stream", Visible = true, Box = new LayoutBox { X = 120, Y = 800, Width = 620, Height = 126 } });
            s.Texts.Add(new TextItem { Id = "ticker", Kind = TextKind.Ticker, Text = "Thanks for hanging out - hydrate check - clips are welcome", Visible = true, Box = new LayoutBox { X = 860, Y = 945, Width = 920, Height = 68 } });
            s.Screens.Add(new Screen { Id = "brb", Title = "Be right back", Subtitle = "Stretch, hydrate, and I'll be back soon", TimerId = "timer" });
        });
    }

    private static async Task ApplyBusyBackgroundAsync(IPage page)
    {
        await page.AddStyleTagAsync(new PageAddStyleTagOptions { Content = @"
          .streamstudio-overlay-page {
            background:
              radial-gradient(circle at 18% 24%, rgba(236,72,153,.42), transparent 22%),
              radial-gradient(circle at 78% 18%, rgba(59,130,246,.38), transparent 24%),
              radial-gradient(circle at 72% 78%, rgba(34,197,94,.28), transparent 23%),
              linear-gradient(135deg, #111827 0%, #24163f 48%, #0f172a 100%) !important;
          }
          .streamstudio-overlay-page::before {
            content: """"; position: fixed; inset: 0; pointer-events: none;
            background:
              linear-gradient(25deg, transparent 0 16%, rgba(255,255,255,.08) 16% 17%, transparent 17% 38%, rgba(255,255,255,.06) 38% 39%, transparent 39%),
              radial-gradient(circle at 42% 62%, rgba(255,255,255,.10), transparent 9%);
          }" });
    }

    private static void AssertIntegration() => Assert.SkipUnless(Environment.GetEnvironmentVariable("STREAMSTUDIO_INTEGRATION") == "1", "Overlay integration tests are opt-in.");

    private static LocatorAssertionsToBeVisibleOptions Visible() => new() { Timeout = 1000 };

    private static LocatorAssertionsToHaveCountOptions Soon() => new() { Timeout = 2000 };

    private static readonly byte[] OnePixelPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private static async Task EventuallyAsync(Func<bool> condition)
    {
        var stop = DateTimeOffset.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.True(DateTimeOffset.UtcNow < stop, "Timed out waiting.");
            await Task.Delay(20);
        }
    }

    /// <summary>Optional folder for review screenshots (STREAMSTUDIO_SHOTS_DIR); null when not set.</summary>
    private static string? ShotsDir() => Environment.GetEnvironmentVariable("STREAMSTUDIO_SHOTS_DIR") is { Length: > 0 } dir ? Path.Combine(dir, "overlay") : null;

    private static async Task<IBrowser> LaunchBrowserAsync(bool withAudioStub = false, bool allowAutoplay = false)
    {
        var playwright = await Playwright.CreateAsync();
        var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "msedge", Headless = true, Args = allowAutoplay ? ["--autoplay-policy=no-user-gesture-required"] : [] });
        if (withAudioStub)
        {
            var context = await browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 720 } });
            await context.AddInitScriptAsync("window.obsstudio = {}; window.__played = []; window.__sounds = []; window.Audio = function(src){ this.volume=1; this.loop=false; this.pause=function(){}; this.play=function(){ window.__played.push(this.src); return Promise.resolve(); }; if (src !== undefined) { this.src=src; } window.__sounds.push(this); }; ");
        }

        return browser;
    }

    private static async Task<IPage> OpenOverlayAsync(IBrowser browser, IntegrationOverlayHost fx, bool audio = false)
    {
        var context = browser.Contexts.Count > 0 ? browser.Contexts[0] : await browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 720 } });
        var page = await context.NewPageAsync();
        var response = await page.GotoAsync(fx.Url + "/overlay?token=" + fx.Token + (audio ? "&audio=1" : ""));
        Assert.Equal(200, response?.Status);
        await page.Locator(".ss-stage").WaitForAsync(new LocatorWaitForOptions { Timeout = 1000 });
        return page;
    }

    private static async Task<IPage> OpenPreviewPageAsync(IBrowser browser, IntegrationOverlayHost fx)
    {
        var context = browser.Contexts.Count > 0 ? browser.Contexts[0] : await browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 720 } });
        var page = await context.NewPageAsync();
        await RoutePreviewMediaAsync(page, fx);
        await page.SetContentAsync("<!doctype html><html><head></head><body class=\"streamstudio-overlay-page\"><div id=\"streamstudio-overlay-root\"></div></body></html>");
        await page.AddStyleTagAsync(new PageAddStyleTagOptions { Url = fx.Url + "/overlay/assets/overlay.css" });
        await page.AddScriptTagAsync(new PageAddScriptTagOptions { Url = fx.Url + "/overlay/assets/overlay-renderer.js" });
        await page.EvaluateAsync("baseUrl => { window.__ssRenderer = window.StreamStudioOverlay.create(document.getElementById('streamstudio-overlay-root'), { audio: false, showSafeZone: true, showHidden: true, animations: true, mediaBaseUrl: baseUrl, mediaQuery: '', version: 'test-preview' }); }", MediaUrls.PreviewBaseUrl);
        var stateMessage = JsonSerializer.Serialize(new { type = "state", seq = 1, serverTime = DateTimeOffset.UtcNow, liveSince = (DateTimeOffset?)null, state = fx.Studio.Current }, StudioJson.Wire);
        await page.EvaluateAsync("message => window.__ssRenderer.handleMessage(message)", stateMessage);
        await page.Locator(".ss-stage").WaitForAsync(new LocatorWaitForOptions { Timeout = 1000 });
        return page;
    }

    private static Task SendPreviewChatAsync(IPage page, ChatMessage message)
    {
        var json = JsonSerializer.Serialize(new { type = "chat", message }, StudioJson.Wire);
        return page.EvaluateAsync("message => window.__ssRenderer.handleMessage(message)", json);
    }

    private static Task RoutePreviewMediaAsync(IPage page, IntegrationOverlayHost fx) =>
        page.RouteAsync("https://streamstudio-media.example/**", async route =>
        {
            var id = Uri.UnescapeDataString(Path.GetFileName(new Uri(route.Request.Url).AbsolutePath));
            var path = fx.GetMediaPath(id);
            if (path is null)
            {
                await route.FulfillAsync(new RouteFulfillOptions { Status = 404 });
                return;
            }

            await route.FulfillAsync(new RouteFulfillOptions { Path = path, ContentType = ContentTypeFor(path) });
        });

    private static string ContentTypeFor(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".mp3" => "audio/mpeg",
        _ => "application/octet-stream",
    };
}

internal sealed class IntegrationOverlayHost : IAsyncDisposable
{
    private readonly IntegrationMedia _media;

    private IntegrationOverlayHost(WebApplication app, int port, InMemoryStudio studio, IntegrationSecrets secrets, IntegrationChat chat, IStudioEvents events, IntegrationMedia media, IntegrationLiveScene liveScene)
    {
        App = app;
        Port = port;
        Studio = studio;
        Secrets = secrets;
        Chat = chat;
        Events = events;
        LiveScene = liveScene;
        _media = media;
    }

    public WebApplication App { get; }
    public int Port { get; }
    public InMemoryStudio Studio { get; }
    public IntegrationSecrets Secrets { get; }
    public IntegrationChat Chat { get; }
    public IStudioEvents Events { get; }
    public IntegrationLiveScene LiveScene { get; }
    public string Url => "http://127.0.0.1:" + Port;
    public string Token => Secrets.Get(SecretNames.OverlayToken)!;
    public string? GetMediaPath(string mediaId) => _media.GetPath(mediaId);

    /// <param name="twitchChatServer">When set, the real chat feed reads Twitch chat from this local stand-in for
    /// Twitch's chat server instead of the test's own messages.</param>
    public static async Task<IntegrationOverlayHost> StartAsync(Uri? twitchChatServer = null)
    {
        var port = GetFreePort();
        OverlayRegistration.SelectPort(port);
        var studio = new InMemoryStudio();
        var secrets = new IntegrationSecrets();
        var chat = new IntegrationChat();
        var media = new IntegrationMedia();
        var liveScene = new IntegrationLiveScene();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseKestrel(o => o.Listen(IPAddress.Loopback, port));
        builder.Services.AddRouting();
        builder.Services.AddSingleton<ISettingsService>(new InMemorySettings(new AppSettings { Overlay = new OverlaySettings { Port = port } }));
        builder.Services.AddSingleton<ISecretStore>(secrets);
        builder.Services.AddSingleton<IStudioStateProvider>(studio);
        builder.Services.AddSingleton<IStudioService>(studio);
        builder.Services.AddSingleton<IStreamRuntimeInfo>(new IntegrationRuntime());
        builder.Services.AddSingleton<ILiveSceneInfo>(liveScene);
        if (twitchChatServer is null)
        {
            builder.Services.AddSingleton<IChatFeed>(chat);
        }
        else
        {
            builder.Services.AddStreamStudioChat();
            builder.Services.AddSingleton(new TwitchChatOptions { Endpoint = twitchChatServer });
        }

        builder.Services.AddSingleton<IMediaLibrary>(media);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(NullLogger<OverlayHub>.Instance);
        builder.Services.AddStreamStudioOverlay();
        var app = builder.Build();
        app.UseWebSockets();
        app.MapStreamStudioOverlay();
        await app.StartAsync();
        return new IntegrationOverlayHost(app, port, studio, secrets, chat, app.Services.GetRequiredService<IStudioEvents>(), media, liveScene);
    }

    public async ValueTask DisposeAsync()
    {
        await App.DisposeAsync();
        _media.Dispose();
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

internal sealed class IntegrationSecrets : ISecretStore
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    public string? LoadWarning => null;
    public event EventHandler<string>? Changed;
    public string? Get(string name) => _values.TryGetValue(name, out var value) ? value : null;
    public bool Has(string name) => _values.ContainsKey(name);
    public void Set(string name, string? value) { if (string.IsNullOrEmpty(value)) { _values.Remove(name); } else { _values[name] = value; } Changed?.Invoke(this, name); }
}

internal sealed class IntegrationRuntime : IStreamRuntimeInfo
{
    public DateTimeOffset? LiveSince => DateTimeOffset.UtcNow.AddMinutes(-3);
    public event EventHandler? Changed { add { } remove { } }
}

internal sealed class IntegrationLiveScene : ILiveSceneInfo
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

internal sealed class IntegrationChat : IChatFeed
{
    private readonly List<ChatMessage> _recent = [];
    public IReadOnlyList<ChatSourceStatus> Sources { get; } = [new(ChatPlatform.Twitch, ChatConnectionState.Connected, "sample_channel", null)];
    public IReadOnlyList<ChatMessage> Recent => _recent;
    public event EventHandler<ChatMessage>? MessageReceived;
    public event EventHandler<ChatDeletion>? MessageDeleted { add { } remove { } }
    public event EventHandler? StateChanged { add { } remove { } }
    public IDisposable Watch() => new Lease();
    public void Add(ChatMessage message) { _recent.Add(message); MessageReceived?.Invoke(this, message); }

    private sealed class Lease : IDisposable
    {
        public void Dispose()
        {
        }
    }
}

internal sealed class IntegrationMedia : IMediaLibrary, IDisposable
{
    private readonly string _root = Path.Combine(Directory.GetCurrentDirectory(), "integration-media-" + Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, string> _paths = new(StringComparer.Ordinal);

    public IntegrationMedia()
    {
        Directory.CreateDirectory(_root);
        Add(OverlayPlaywrightTests.PngId, CreateStickerPng());
        Add(OverlayPlaywrightTests.Mp3Id, [0x49, 0x44, 0x33, 0x03]);
        using var wav = new MemoryStream();
        using (var writer = new BinaryWriter(wav, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            const int samples = 4000;
            writer.Write("RIFF"u8); writer.Write(36 + samples * 2); writer.Write("WAVEfmt "u8);
            writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(16000);
            writer.Write(32000); writer.Write((short)2); writer.Write((short)16);
            writer.Write("data"u8); writer.Write(samples * 2); writer.Write(new byte[samples * 2]);
        }
        Add(OverlayPlaywrightTests.WavId, wav.ToArray());
    }

    public void Add(string id, byte[] bytes)
    {
        var path = Path.Combine(_root, id);
        File.WriteAllBytes(path, bytes);
        _paths[id] = path;
    }

    public Task<MediaImportResult> ImportAsync(Stream content, string originalFileName, MediaKind? expected = null, CancellationToken cancellationToken = default) => Task.FromResult(MediaImportResult.Fail("Not used."));
    public Task<MediaImportResult> ImportFileAsync(string path, MediaKind? expected = null, CancellationToken cancellationToken = default) => Task.FromResult(MediaImportResult.Fail("Not used."));
    public string? GetPath(string? mediaId) => mediaId is not null && _paths.TryGetValue(mediaId, out var path) ? path : null;
    public void Delete(string? mediaId) { }
    public void Dispose() { if (Directory.Exists(_root)) { Directory.Delete(_root, recursive: true); } }

    private static byte[] CreateStickerPng()
    {
        const int size = 180;
        var rgba = new byte[size * size * 4];
        var star = new (double X, double Y)[10];
        for (var i = 0; i < star.Length; i++)
        {
            var radius = i % 2 == 0 ? 76d : 34d;
            var angle = -Math.PI / 2d + i * Math.PI / 5d;
            star[i] = (size / 2d + Math.Cos(angle) * radius, size / 2d + Math.Sin(angle) * radius);
        }

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (!Contains(star, x + 0.5, y + 0.5))
                {
                    continue;
                }

                var offset = (y * size + x) * 4;
                rgba[offset] = (byte)(255 - x / 3);
                rgba[offset + 1] = (byte)(85 + y / 3);
                rgba[offset + 2] = 245;
                rgba[offset + 3] = 236;
            }
        }

        using var png = new MemoryStream();
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        using (var ihdr = new MemoryStream())
        {
            WriteUInt32(ihdr, size);
            WriteUInt32(ihdr, size);
            ihdr.WriteByte(8);
            ihdr.WriteByte(6);
            ihdr.WriteByte(0);
            ihdr.WriteByte(0);
            ihdr.WriteByte(0);
            WriteChunk(png, "IHDR", ihdr.ToArray());
        }

        using (var raw = new MemoryStream())
        {
            for (var y = 0; y < size; y++)
            {
                raw.WriteByte(0);
                raw.Write(rgba, y * size * 4, size * 4);
            }

            using var compressed = new MemoryStream();
            using (var z = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
            {
                raw.Position = 0;
                raw.CopyTo(z);
            }

            WriteChunk(png, "IDAT", compressed.ToArray());
        }

        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    private static bool Contains((double X, double Y)[] polygon, double x, double y)
    {
        var inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            var pi = polygon[i];
            var pj = polygon[j];
            if (((pi.Y > y) != (pj.Y > y)) && x < (pj.X - pi.X) * (y - pi.Y) / (pj.Y - pi.Y) + pi.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        WriteUInt32(stream, (uint)data.Length);
        var name = System.Text.Encoding.ASCII.GetBytes(type);
        stream.Write(name);
        stream.Write(data);
        WriteUInt32(stream, Crc32(name, data));
    }

    private static void WriteUInt32(Stream stream, int value) => WriteUInt32(stream, (uint)value);

    private static void WriteUInt32(Stream stream, uint value)
    {
        stream.WriteByte((byte)(value >> 24));
        stream.WriteByte((byte)(value >> 16));
        stream.WriteByte((byte)(value >> 8));
        stream.WriteByte((byte)value);
    }

    private static uint Crc32(byte[] name, byte[] data)
    {
        var crc = 0xffffffffu;
        foreach (var b in name)
        {
            crc = UpdateCrc(crc, b);
        }

        foreach (var b in data)
        {
            crc = UpdateCrc(crc, b);
        }

        return ~crc;
    }

    private static uint UpdateCrc(uint crc, byte value)
    {
        crc ^= value;
        for (var k = 0; k < 8; k++)
        {
            crc = (crc & 1) == 1 ? 0xedb88320u ^ (crc >> 1) : crc >> 1;
        }

        return crc;
    }
}
