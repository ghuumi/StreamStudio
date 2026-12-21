using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using StreamStudio.Core;
using StreamStudio.Core.Hotkeys;
using StreamStudio.Core.Presentation.Shortcuts;
using StreamStudio.Core.Presentation.Sounds;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.IntegrationTests.Shell;

/// <summary>
/// Opt-in end-to-end test of the pop-out soundboard (0.10.0), in the real, built app on the test's hidden desktop (see
/// <see cref="StudioAppTestBase"/>). Its sounds are silent, at volume 0, and only play in the app, where the page's
/// player is stood in for, so nothing is ever heard. It checks that a click on the Soundboard page plays a sound; that
/// her sound keys wait while she isn't live or testing them, and say so on the Soundboard and Shortcuts pages; popping
/// the window out and closing it from the Soundboard page; how the window is set up (always on top, never the active
/// window, not in Alt+Tab or on the taskbar, and taking clicks); where it opens; that it's left out of screen captures
/// when Windows allows it on the hidden desktop; that moved onto a screen with other scaling and back, it's resized for
/// each without becoming the active window (when the PC has such a screen); how hard Stream Studio works with it open;
/// that sound names never reach the log; and that it opens again at start where she left it, moved fully onto the
/// screen, on her first board when the one she picked is gone, and is still remembered as open after Stream Studio
/// quits. Global shortcuts are shared with her real desktop, so this test never goes live and never presses Test keys:
/// the sound's key (Ctrl+Alt+Shift+F24) is never taken.
/// </summary>
public sealed class SoundboardWindowE2ETests : StudioAppTestBase
{
    private const string WindowTitle = "Stream Studio soundboard";
    private const string SkipReason = "Set STREAMSTUDIO_INTEGRATION=1 to test the pop-out soundboard in the real app.";

    /// <summary>Only ever in a sound's name, so finding it in a log means a sound name was logged.</summary>
    private const string NameOnlyWord = "zebrahonk";

    private const string SoundName = "Airhorn " + NameOnlyWord;

    /// <summary>A key no keyboard has, and only ever set, never taken: the test never goes live or tests its keys.</summary>
    private const string SoundKey = "Ctrl+Alt+Shift+F24";

    /// <summary>The board she picked in the pop-out last time, deleted since.</summary>
    private const string GoneBoardId = "gone-board";

    private const string TileShownScript = """
        name => [...document.querySelectorAll('section.sound-grid button.sound-tile strong')].some(el => el.textContent.trim() === name)
        """;

    private const string ClickTileScript = """
        name => {
            for (const tile of document.querySelectorAll('section.sound-grid button.sound-tile')) {
                if ((tile.querySelector('strong')?.textContent || '').trim() !== name) continue;
                tile.click();
                return true;
            }
            return false;
        }
        """;

    /// <summary>Stands in for the page's player, so nothing is ever heard, and counts what it was asked to play.</summary>
    private const string HookPlayScript = """
        () => {
            window.__ssPlays = [];
            HTMLMediaElement.prototype.play = function () {
                window.__ssPlays.push({ volume: this.volume });
                return Promise.resolve();
            };
            return true;
        }
        """;

    private const string PlaysScript = "() => JSON.stringify(window.__ssPlays || [])";

    /// <summary>What the Soundboard page says about her sound keys.</summary>
    private const string KeysStatusScript = """
        () => {
            for (const row of document.querySelectorAll('section.top-controls .ss-row')) {
                if ((row.querySelector('strong')?.textContent || '').trim() !== 'Sound keys') continue;
                return (row.querySelector('span.ss-muted')?.textContent || '').replace(/\s+/g, ' ').trim();
            }
            return '';
        }
        """;

    private const string ButtonShownScript = """
        ([scope, text]) => {
            const root = scope ? document.querySelector(scope) : document;
            if (!root) return false;
            return [...root.querySelectorAll('fluent-button, button')].some(el => {
                if ((el.textContent || '').replace(/\s+/g, ' ').trim() !== text) return false;
                const box = el.getBoundingClientRect();
                return box.width > 0 && box.height > 0;
            });
        }
        """;

    /// <summary>The Shortcuts page's other shortcuts, as JSON.</summary>
    private const string OtherRowsScript = """
        () => JSON.stringify([...document.querySelectorAll('ul.other-list li.other-row')].map(row => ({
            name: (row.querySelector('.other-name')?.textContent || '').trim(),
            keys: (row.querySelector('.ss-kbd')?.textContent || '').replace(/\s+/g, ' ').trim(),
            note: (row.querySelector('.other-note')?.textContent || '').replace(/\s+/g, ' ').trim(),
            problem: (row.querySelector('.other-problem')?.textContent || '').replace(/\s+/g, ' ').trim(),
        })))
        """;

    private const string TextStartsScript = """
        text => [...document.querySelectorAll('p.ss-muted')].some(el => el.textContent.replace(/\s+/g, ' ').trim().startsWith(text))
        """;

    /// <summary>The layout's “Something went wrong on this page.”</summary>
    private const string ErrorPageScript = "() => !!document.querySelector('section.page-error')";

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    protected override string RootPrefix => "ss0100-soundboard-e2e-";

    /// <summary>Each test copy of Stream Studio is closed within a minute of starting: a slower test is ended and fails.</summary>
    protected override TimeSpan? AppTimeLimit => TimeSpan.FromSeconds(58);

    [Fact(Timeout = 600000)]
    public async Task PopsTheSoundboardOutIntoAWindowOverTheGame()
    {
        await RunAppAsync(SkipReason, () => Prepare(), PopOutAsync, TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 600000)]
    public async Task DroppingAGroupOnASoundTileMovesItIntoThatSoundsGroup()
    {
        await RunAppAsync(SkipReason, () =>
        {
            WriteSettings(s => s.VideoEngine = VideoEngineKind.OwnObs);
            var state = StudioState.CreateDefault();
            var board = state.Soundboards[0];
            board.Groups = [new SoundGroup { Id = "target", Name = "Target" }, new SoundGroup { Id = "source", Name = "Source" }];
            board.Sounds =
            [
                new SoundItem { Id = "first", Name = "First", GroupId = "target" },
                new SoundItem { Id = "second", Name = "Second", GroupId = "target" },
                new SoundItem { Id = "unassigned", Name = "Unassigned sound" },
            ];
            JsonFile.Save(Paths.StudioFile, state);
        }, async ct =>
        {
            await NavigateAsync("/soundboard");
            await WaitForAsync("() => !!document.querySelector('.sound-group[data-item-id=\"target\"] summary')", TimeSpan.FromSeconds(30), "the target group", ct);
            await Page.Locator(".sound-group[data-item-id='target'] > details > summary").ClickAsync();
            await WaitForAsync("() => !!document.querySelector('.sound-tile-wrap[data-item-id=\"first\"]')", TimeSpan.FromSeconds(10), "the group's sounds", ct);

            await DragVisuallyAsync(".sound-tile-wrap[data-item-id='second']", ".sound-tile-wrap[data-item-id='first']", ct);
            await WaitForAsync("() => document.querySelector('.sound-group[data-item-id=\"target\"] .sound-tile-wrap')?.dataset.itemId === 'second'", TimeSpan.FromSeconds(10), "the reordered sound", ct);

            await Page.Locator(".sound-group[data-item-id='source'] > details > summary").DragToAsync(Page.Locator(".sound-tile-wrap[data-item-id='first']"));
            await WaitForAsync("() => !!document.querySelector('.sound-group[data-item-id=\"target\"] .group-content .sound-group[data-item-id=\"source\"]')", TimeSpan.FromSeconds(10), "the nested group", ct);
            const string arrows = """
                () => ['target', 'source'].map(id =>
                    getComputedStyle(document.querySelector(`.sound-group[data-item-id="${id}"] > details > summary`), '::before').content.replaceAll('"', ''))
                """;
            Assert.Equal(["▾", "▸"], await Page.EvaluateAsync<string[]>(arrows));
            await Page.Locator(".sound-group[data-item-id='source'] > details > summary").ClickAsync();
            await WaitForAsync("() => document.querySelector('.sound-group[data-item-id=\"source\"] > details').open", TimeSpan.FromSeconds(10), "the subgroup to open", ct);
            Assert.Equal(["▾", "▾"], await Page.EvaluateAsync<string[]>(arrows));
            await Page.Locator(".sound-group[data-item-id='source'] > details > summary").ClickAsync();
            await WaitForAsync("() => !document.querySelector('.sound-group[data-item-id=\"source\"] > details').open", TimeSpan.FromSeconds(10), "the subgroup to close", ct);
            Assert.Equal(["▾", "▸"], await Page.EvaluateAsync<string[]>(arrows));

            await Page.Locator(".sound-group[data-item-id='source'] > details > summary").DragToAsync(Page.Locator(".sound-tile-wrap[data-item-id='unassigned']"));
            await WaitForAsync("() => !document.querySelector('.sound-group[data-item-id=\"target\"] .group-content .sound-group[data-item-id=\"source\"]') && !!document.querySelector('.sound-group[data-item-id=\"source\"]')", TimeSpan.FromSeconds(10), "the group back at the root", ct);
        }, TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 600000)]
    public async Task PointerDropsOpenAClosedDestinationGroup()
    {
        await RunAppAsync(SkipReason, () =>
        {
            WriteSettings(s => s.VideoEngine = VideoEngineKind.OwnObs);
            var state = StudioState.CreateDefault();
            var board = state.Soundboards[0];
            board.Groups = [new SoundGroup { Id = "target", Name = "Target" }, new SoundGroup { Id = "source", Name = "Source" }];
            board.Sounds = [new SoundItem { Id = "sound", Name = "Sound" }];
            JsonFile.Save(Paths.StudioFile, state);
        }, async ct =>
        {
            await NavigateAsync("/soundboard");
            await WaitForAsync("() => !!document.querySelector('.sound-group[data-item-id=\"target\"] summary')", TimeSpan.FromSeconds(30), "the target group", ct);
            await DragVisuallyAsync(".sound-tile-wrap[data-item-id='sound']", ".sound-group[data-item-id='target'] > details > summary", ct);
            await WaitForAsync("() => document.querySelector('.sound-group[data-item-id=\"target\"] > details').open && !!document.querySelector('.sound-group[data-item-id=\"target\"] .sound-tile-wrap[data-item-id=\"sound\"]')", TimeSpan.FromSeconds(10), "the sound in the open destination", ct);

            await Page.Locator(".sound-group[data-item-id='target'] > details > summary").ClickAsync();
            await WaitForAsync("() => !document.querySelector('.sound-group[data-item-id=\"target\"] > details').open", TimeSpan.FromSeconds(10), "the destination to close", ct);
            await DragVisuallyAsync(".sound-group[data-item-id='source'] > details > summary", ".sound-group[data-item-id='target'] button[aria-label='Edit group Target']", ct, "group");
            await WaitForAsync("() => document.querySelector('.sound-group[data-item-id=\"target\"] > details').open && !!document.querySelector('.sound-group[data-item-id=\"target\"] .group-content .sound-group[data-item-id=\"source\"]')", TimeSpan.FromSeconds(10), "the group in the open destination", ct);
        }, TestContext.Current.CancellationToken);
    }

    private async Task DragVisuallyAsync(string sourceSelector, string targetSelector, CancellationToken ct, string kind = "sound")
    {
        var source = Page.Locator(sourceSelector);
        var target = Page.Locator(targetSelector);
        await source.ScrollIntoViewIfNeededAsync();
        var from = await source.BoundingBoxAsync() ?? throw new InvalidOperationException($"Couldn't find the drag source: {sourceSelector}.");
        await Page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await Page.Mouse.DownAsync();
        try
        {
            await Page.Mouse.MoveAsync(from.X + from.Width / 2 + 12, from.Y + from.Height / 2, new MouseMoveOptions { Steps = 2 });
            await WaitForAsync(
                $"() => !!document.querySelector('.soundboard-drag-preview.soundboard-{kind}-preview')",
                TimeSpan.FromSeconds(5),
                "the floating sound card",
                ct);

            await target.ScrollIntoViewIfNeededAsync();
            var to = await target.BoundingBoxAsync() ?? throw new InvalidOperationException($"Couldn't find the drop target: {targetSelector}.");
            await Page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + to.Height / 2, new MouseMoveOptions { Steps = 8 });
            await WaitForAsync(
                "() => !!document.querySelector('.soundboard-drop-before, .soundboard-drop-inside')",
                TimeSpan.FromSeconds(5),
                "the highlighted drop target",
                ct);
        }
        finally
        {
            await Page.Mouse.UpAsync();
        }

        await WaitForAsync("() => !document.querySelector('.soundboard-drag-preview')", TimeSpan.FromSeconds(5), "the floating card to settle", ct);
    }

    [Fact(Timeout = 600000)]
    public async Task OpensAgainWhereSheLeftItWhenItWasOpenAsStreamStudioQuit()
    {
        E2ENative.Box main = default;
        var scale = 1.0;
        await RunAppAsync(SkipReason, () =>
        {
            main = E2ENative.InScreenPixels(E2ENative.MainScreen);
            scale = E2ENative.MainScreenScale();
            Assert.True(main.Width > 0 && main.Height > 0, "Couldn't read the main screen.");
            Prepare(s =>
            {
                s.SoundboardWindow.Open = true;
                s.SoundboardWindow.BoardId = GoneBoardId;

                // Mostly past the right edge of the main screen, as after a screen was moved or its scaling changed.
                s.SoundboardWindow.Placement = new WindowPlacement { Left = main.Right - 150, Top = main.Top + 200, Width = 400, Height = 340 };
            });
        }, ct => OpensAgainAsync(main, scale, ct), TestContext.Current.CancellationToken);
    }

    private async Task PopOutAsync(CancellationToken ct)
    {
        var keys = HotkeyGesture.TryParse(SoundKey, out var gesture, out _) ? gesture.ToFriendlyString() : throw new InvalidOperationException("The test's sound key can't be read.");

        // Her sounds on the Soundboard page. A click plays one in the app, as “Only me” says: silent, at volume 0, and
        // the page's player is stood in for anyway.
        await NavigateAsync("/soundboard");
        await WaitForAsync(TileShownScript, TimeSpan.FromSeconds(30), "the sound buttons", ct, SoundName);
        Assert.True(await Page.EvaluateAsync<bool>(HookPlayScript), "Couldn't stand in for the page's player.");
        Assert.True(await Page.EvaluateAsync<bool>(ClickTileScript, SoundName), "Couldn't click the sound.");
        await WaitForAsync("() => (window.__ssPlays || []).length >= 1", TimeSpan.FromSeconds(10), "the sound to play", ct);
        var plays = JsonSerializer.Deserialize<Play[]>(await Page.EvaluateAsync<string>(PlaysScript), Web) ?? [];
        Assert.Equal(0.0, Assert.Single(plays).Volume);
        Log("A click on the Soundboard page played the sound in the app, at volume 0.");

        // She isn't live or testing, so her sound keys wait and the game keeps them. Test keys is there; this test never presses it.
        await WaitForAsync($"text => (({KeysStatusScript})()) === text", TimeSpan.FromSeconds(10), "the Soundboard page to say her sound keys are waiting", ct, SoundKeysPresenter.Off);
        await WaitForAsync(ButtonShownScript, TimeSpan.FromSeconds(10), "the “Test keys” button", ct, new object?[] { "section.top-controls", SoundKeysPresenter.TestLabel });
        Log($"The Soundboard page says: “{SoundKeysPresenter.Off}”");

        // “Pop out” at the top of the Soundboard page.
        await WaitForAsync(ButtonShownScript, TimeSpan.FromSeconds(10), "the “Pop out” button", ct, new object?[] { ".ss-page-actions", SoundboardWindowPresenter.PopOutLabel });
        Assert.Empty(await SoundboardWindowsAsync());
        Assert.True(await Page.EvaluateAsync<bool>(ClickButtonScript, new object?[] { ".ss-page-actions", SoundboardWindowPresenter.PopOutLabel, false }), "Couldn't press “Pop out”.");
        await WaitForAsync(ButtonShownScript, TimeSpan.FromSeconds(10), "the button to say “Close pop-out”", ct, new object?[] { ".ss-page-actions", SoundboardWindowPresenter.PopInLabel });
        var handle = await WaitForSoundboardWindowAsync(TimeSpan.FromSeconds(20), ct);
        var opened = await ReadSoundboardWindowAsync(handle);
        Log($"The soundboard window opened: {opened}.");
        AssertStyle(opened.ExStyle);
        Assert.True(opened.Screen.Contains(opened.Box), $"The soundboard window ({opened.Box}) should be all on its screen ({opened.Screen}).");
        Assert.Equal(opened.Main, opened.Screen);
        var spot = await DefaultSpotAsync(opened.Main);
        Assert.True(
            Near(opened.Box.Left, spot.Left) && Near(opened.Box.Top, spot.Top) && Near(opened.Box.Width, spot.Width) && Near(opened.Box.Height, spot.Height),
            $"The soundboard window ({opened.Box}) should open on the left of the main screen, {spot.Width}x{spot.Height} at ({spot.Left},{spot.Top}).");
        Log($"A click on its middle would go to {opened.AtCentreName} on the hidden desktop.");
        await WaitForSettingsAsync(s => s.SoundboardWindow.Open, "the soundboard window to be remembered as open", ct);

        // Left out of screen captures, so viewers never see it, as far as Windows allows on the hidden desktop.
        var captureLog = await WaitForLogAsync(text => text.Contains("out of screen captures", StringComparison.Ordinal), "the soundboard window's screen-capture line in the log", ct);
        var keptOut = captureLog.Contains("Soundboard window is left out of screen captures and screenshots.", StringComparison.Ordinal);
        var desktop = Desktop;
        var affinity = await desktop.RunAsync(() => E2ENative.DisplayAffinity(handle));
        if (keptOut && affinity is { } value)
        {
            Assert.Equal(E2ENative.WdaExcludeFromCapture, value);
        }

        Log($"On the hidden desktop it's {(keptOut ? "left out of screen captures" : "not left out of screen captures")}; its display affinity reads {(affinity is { } read ? $"0x{read:X}" : "unknown")}.");

        var openUsage = await MeasureAsync(TimeSpan.FromSeconds(8), ct);
        Log($"Idle with the pop-out open, Stream Studio used {openUsage}.");

        // One press on a sound in the window, made through UI Automation so no mouse, key or cursor of hers is touched.
        Assert.True(await PressInSoundboardWindowAsync(handle, SoundName), "Couldn't press the sound in the soundboard window.");
        await WaitForAsync("() => (window.__ssPlays || []).length >= 2", TimeSpan.FromSeconds(10), "the sound pressed in the soundboard window to play", ct);
        var popOutPlays = JsonSerializer.Deserialize<Play[]>(await Page.EvaluateAsync<string>(PlaysScript), Web) ?? [];
        Assert.Equal(2, popOutPlays.Length);
        Assert.Equal(0.0, popOutPlays[1].Volume);
        Log("A press on the sound in the soundboard window played it in the app, at volume 0.");

        // Up onto a screen with other scaling and back, as when she drags it to her second screen.
        await MovesAcrossScalingAsync(handle, ct);

        // The page closes it.
        Assert.True(await Page.EvaluateAsync<bool>(ClickButtonScript, new object?[] { ".ss-page-actions", SoundboardWindowPresenter.PopInLabel, false }), "Couldn't press “Close pop-out”.");
        await WaitForAsync(ButtonShownScript, TimeSpan.FromSeconds(10), "the button to say “Pop out” again", ct, new object?[] { ".ss-page-actions", SoundboardWindowPresenter.PopOutLabel });
        await WaitForNoSoundboardWindowAsync(ct);
        await WaitForSettingsAsync(s => !s.SoundboardWindow.Open, "the soundboard window to be remembered as closed", ct);
        Log("The Soundboard page closed the soundboard window.");

        // The Shortcuts page lists the sound's key as waiting for her to go live or test, not as a problem.
        await NavigateAsync("/shortcuts");
        await WaitForAsync("() => document.querySelectorAll('ul.other-list li.other-row').length > 0", TimeSpan.FromSeconds(20), "the other shortcuts on the Shortcuts page", ct);
        var rows = JsonSerializer.Deserialize<OtherRow[]>(await Page.EvaluateAsync<string>(OtherRowsScript), Web) ?? [];
        var row = Assert.Single(rows, r => r.Name == SoundName);
        Assert.Equal(keys, row.Keys);
        Assert.Equal(HotkeyBindingMapper.StandbyMessage, row.Note);
        Assert.Equal(string.Empty, row.Problem);
        Assert.True(await Page.EvaluateAsync<bool>(TextStartsScript, ShortcutsPresenter.SoundKeysNote), "The Shortcuts page should say when sound keys work.");
        Log($"The Shortcuts page lists {keys} with “{row.Note}”");

        // The log says what the window did, but never a sound's name; and no key was ever taken.
        var log = await WaitForLogAsync(text => text.Contains("It was drawn", StringComparison.Ordinal), "the soundboard window's last line in the log", ct);
        Assert.Equal(1, Regex.Count(log, Regex.Escape("Soundboard window opened.")));
        var drawn = Regex.Match(log, @"It was drawn (\d+) times and played (\d+) sounds");
        Assert.True(drawn.Success, "The soundboard window should say how often it was drawn.");
        var renders = int.Parse(drawn.Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.InRange(renders, 1, 5);
        Assert.Equal("1", drawn.Groups[2].Value);
        Assert.DoesNotContain("made the active window", log, StringComparison.Ordinal);
        Assert.DoesNotContain("Couldn't keep Windows from making the soundboard window active", log, StringComparison.Ordinal);
        Assert.DoesNotContain("Sound keys: test started.", log, StringComparison.Ordinal);
        Assert.DoesNotContain("Sound key: played a sound.", log, StringComparison.Ordinal);
        Assert.DoesNotContain(NameOnlyWord, log, StringComparison.OrdinalIgnoreCase);
        Log($"While it was open, the soundboard window was drawn {renders} times: only when something on it changed.");
        var refused = log.Split('\n').Select(line => line.Trim()).Where(line => line.Contains("Kept the soundboard window from becoming the active window", StringComparison.Ordinal)).ToArray();
        Log(refused.Length > 0 ? string.Join(" ", refused) : "Windows never tried to make the soundboard window the active window.");

        Assert.False(await Page.EvaluateAsync<bool>(ErrorPageScript), "“Something went wrong on this page.” is showing.\n" + AppLogTail(15));
        Assert.Empty(PageErrors());
        Log($"Stream Studio and everything it started used {AppCpuTime.TotalSeconds:0.0} s of processor time in all.");
        LogRunTime();
    }

    private async Task OpensAgainAsync(E2ENative.Box main, double scale, CancellationToken ct)
    {
        // It was open when Stream Studio last quit: it opens again at start without her asking, moved fully onto the screen.
        var handle = await WaitForSoundboardWindowAsync(TimeSpan.FromSeconds(60), ct);
        var window = await ReadSoundboardWindowAsync(handle);
        Log($"The soundboard window opened at start: {window}.");
        AssertStyle(window.ExStyle);
        Assert.True(window.Screen.Contains(window.Box), $"The soundboard window ({window.Box}) should be all on its screen ({window.Screen}).");
        // A big, sharp screen makes the window's smallest size bigger than what she saved, and the window keeps to it.
        var width = Math.Max(400, (int)Math.Ceiling(WindowPlacementMath.SoundboardWindowMinWidth * scale));
        var height = Math.Max(340, (int)Math.Ceiling(WindowPlacementMath.SoundboardWindowMinHeight * scale));
        Assert.InRange(window.Box.Width, width - 1, width + 1);
        Assert.InRange(window.Box.Height, height - 1, height + 1);
        if (window.Screen == main)
        {
            Assert.Equal(main.Right, window.Box.Right);
            Assert.Equal(main.Top + 200, window.Box.Top);
        }

        Assert.True(ReadSettings().SoundboardWindow.Open);

        // The page knows it's open. The board she picked is gone, so it shows her first one, and nothing went wrong.
        await NavigateAsync("/soundboard");
        await WaitForAsync(TileShownScript, TimeSpan.FromSeconds(30), "the sound buttons", ct, SoundName);
        await WaitForAsync(ButtonShownScript, TimeSpan.FromSeconds(10), "the “Close pop-out” button", ct, new object?[] { ".ss-page-actions", SoundboardWindowPresenter.PopInLabel });
        Assert.Equal(handle, Assert.Single(await SoundboardWindowsAsync()));

        // Her X quits Stream Studio: the pop-out goes too, and is remembered as open for next time.
        LogRunTime();
        await CloseAppAsync(TimeSpan.FromSeconds(30), ct);
        var settings = ReadSettings();
        Assert.True(settings.SoundboardWindow.Open, "The soundboard window was open when Stream Studio quit, so it should open again next time.");
        var log = AppLogText();
        Assert.Contains("Soundboard window opened.", log, StringComparison.Ordinal);
        Assert.Contains("Soundboard window closed because Stream Studio is quitting.", log, StringComparison.Ordinal);
        Assert.DoesNotContain("made the active window", log, StringComparison.Ordinal);
        Assert.DoesNotContain(NameOnlyWord, log, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(PageErrors());
        Log("Stream Studio quit; the soundboard window went with it and is remembered as open.");
    }

    /// <summary>
    /// Writes the test's settings, a scene, and her sounds: two on her first board (one with a key), one on a board for
    /// raids and an empty board. They're silent, at volume 0, and play only in the app.
    /// </summary>
    private void Prepare(Action<AppSettings>? more = null)
    {
        WriteSettings(more);
        WriteScene();
        Directory.CreateDirectory(Paths.MediaDir);
        var state = StudioState.CreateDefault();
        state.SoundsOnStream = false;
        state.MasterVolume = 0;
        var first = state.Soundboards[0];
        first.Sounds.Add(new SoundItem { Name = SoundName, Emoji = "📯", Color = "#D97706", MediaId = WriteSilentSound(), Volume = 0, Hotkey = SoundKey });
        first.Sounds.Add(new SoundItem { Name = "Drumroll", MediaId = WriteSilentSound(), Volume = 0 });
        state.Soundboards.Add(new Soundboard { Name = "Raid board", Sounds = [new SoundItem { Name = "Raid horn", MediaId = WriteSilentSound(), Volume = 0 }] });
        state.Soundboards.Add(new Soundboard { Name = "Empty board" });
        JsonFile.Save(Paths.StudioFile, state);
    }

    /// <summary>Half a second of silence, as a WAV in the app's media folder; returns its media id.</summary>
    private string WriteSilentSound()
    {
        const int rate = 48000, samples = rate / 2;
        var id = MediaIds.New(".wav");
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + samples * 2);
            writer.Write("WAVE"u8);
            writer.Write("fmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(samples * 2);
            writer.Write(new byte[samples * 2]);
        }

        File.WriteAllBytes(Path.Combine(Paths.MediaDir, id), stream.ToArray());
        return id;
    }

    private void WriteScene()
    {
        Directory.CreateDirectory(Paths.EngineDir);
        File.WriteAllText(Paths.EngineScenesFile, ChatPanelE2ETests.Collection().ToJsonString(Indented));
        File.WriteAllText(Paths.EngineSettingsFile, EngineSettingsJson);
    }

    private static void AssertStyle(long style)
    {
        Assert.True((style & E2ENative.WsExTopmost) != 0, "The soundboard window should stay on top.");
        Assert.True((style & E2ENative.WsExNoActivate) != 0, "The soundboard window should never take the keyboard from the game.");
        Assert.True((style & E2ENative.WsExToolWindow) != 0, "The soundboard window should stay out of Alt+Tab and off the taskbar.");
        Assert.True((style & E2ENative.WsExAppWindow) == 0, "The soundboard window shouldn't be on the taskbar.");
        Assert.True((style & E2ENative.WsExLayered) != 0, "The soundboard window should have its see-through corners.");
        Assert.True((style & E2ENative.WsExTransparent) == 0, "The soundboard window should take clicks.");
    }

    /// <summary>Where it opens when she never moved it: the left side of the main screen, sized for its scaling.</summary>
    private async Task<WindowPlacement> DefaultSpotAsync(E2ENative.Box main)
    {
        var desktop = Desktop;
        var screens = await desktop.RunAsync(() => E2ENative.InScreenPixels(E2ENative.Screens));
        var dpi = screens.FirstOrDefault(s => s.Box == main)?.Dpi ?? 0;
        return WindowPlacementMath.SoundboardWindow(null, [new ScreenBounds(main.Left, main.Top, main.Width, main.Height)], dpi > 0 ? dpi / 96.0 : 1);
    }

    /// <summary>Presses the button named <paramref name="name"/> in the window through UI Automation, from a thread on the hidden desktop.</summary>
    private Task<bool> PressInSoundboardWindowAsync(nint handle, string name) => Desktop.RunAsync(() =>
    {
        var window = System.Windows.Automation.AutomationElement.FromHandle(handle);
        var button = window.FindFirst(
            System.Windows.Automation.TreeScope.Descendants,
            new System.Windows.Automation.AndCondition(
                new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty, System.Windows.Automation.ControlType.Button),
                new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.NameProperty, name)));
        if (button is null || !button.TryGetCurrentPattern(System.Windows.Automation.InvokePattern.Pattern, out var pattern)) return false;
        ((System.Windows.Automation.InvokePattern)pattern).Invoke();
        return true;
    });

    private static bool Near(int value, double wanted) => Math.Abs(value - wanted) <= 2;

    /// <summary>
    /// Moves the window onto a screen with other scaling and back, as when she drags it to her second screen: each time,
    /// it's resized for that screen's scaling, without becoming the active window (the log check at the end makes sure).
    /// Skipped when every screen has the same scaling, as on the build machines, and only noted when Windows doesn't
    /// change its scaling on the hidden desktop.
    /// </summary>
    private async Task MovesAcrossScalingAsync(nint handle, CancellationToken ct)
    {
        var desktop = Desktop;
        var (screens, start, dpi) = await desktop.RunAsync(() => E2ENative.InScreenPixels(() =>
            (E2ENative.Screens(), E2ENative.WindowBox(handle), E2ENative.ScreenDpiOf(handle))));
        var other = dpi == 0 ? null : screens.FirstOrDefault(s => s.Dpi > 0 && s.Dpi != dpi);
        if (other is null)
        {
            Log($"No screen has other scaling ({string.Join("; ", screens)}), so the soundboard window wasn't moved between scalings.");
            return;
        }

        // Onto the other screen, keeping its size in pixels: it's resized for that screen's scaling.
        var width = ChatWindowDrag.Rescale(start.Width, dpi, other.Dpi);
        var height = ChatWindowDrag.Rescale(start.Height, dpi, other.Dpi);
        var (there, resized) = await MoveSoundboardWindowAsync(handle, other.Box.Left + 40, other.Box.Top + 40, 0, 0, box => Near(box.Width, width) && Near(box.Height, height), ct);
        if (resized)
        {
            Log($"Moved from {start} at {dpi} dpi onto the screen {other}, the soundboard window became {there}.");

            // Back where it was: its usual size again.
            var (back, usual) = await MoveSoundboardWindowAsync(handle, start.Left, start.Top, 0, 0, box => Near(box.Width, start.Width) && Near(box.Height, start.Height), ct);
            Assert.True(usual, $"Moved back from the screen {other}, the soundboard window should be {start.Width}x{start.Height} again, not {back}.\n{AppLogTail(15)}");
            Log($"Moved back, it became {back}.");
        }
        else
        {
            Log($"Moved onto the screen {other}, the soundboard window stayed {there}: Windows didn't change its scaling on the hidden desktop.");
        }

        // Exactly where it was.
        var (exact, same) = await MoveSoundboardWindowAsync(handle, start.Left, start.Top, start.Width, start.Height, box => box == start, ct);
        Assert.True(same, $"The soundboard window should be back at {start}, not {exact}.\n{AppLogTail(15)}");
    }

    /// <summary>
    /// Moves the window to (<paramref name="left"/>, <paramref name="top"/>) in screen pixels, and sizes it too unless
    /// <paramref name="width"/> is 0, without activating it; then waits up to 4 s for <paramref name="done"/>.
    /// </summary>
    private async Task<(E2ENative.Box Box, bool Done)> MoveSoundboardWindowAsync(nint handle, int left, int top, int width, int height, Func<E2ENative.Box, bool> done, CancellationToken ct)
    {
        var desktop = Desktop;
        Assert.True(
            await desktop.RunAsync(() => E2ENative.InScreenPixels(() => E2ENative.MoveWindow(handle, left, top, width, height))),
            $"Couldn't move the soundboard window to ({left},{top}).");
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var box = (await ReadSoundboardWindowAsync(handle)).Box;
            if (done(box)) return (box, true);
            if (watch.Elapsed > TimeSpan.FromSeconds(4)) return (box, false);
            await Task.Delay(100, ct);
        }
    }

    /// <summary>
    /// How much of one processor core Stream Studio's own process (not its page, the engine or the relay) used over
    /// <paramref name="duration"/> while nothing happened, and its memory at the end.
    /// </summary>
    private async Task<Usage> MeasureAsync(TimeSpan duration, CancellationToken ct)
    {
        using var app = Process.GetProcessById(AppProcessId);
        app.Refresh();
        var before = app.TotalProcessorTime;
        var watch = Stopwatch.StartNew();
        await Task.Delay(duration, ct);
        app.Refresh();
        var used = app.TotalProcessorTime - before;
        return new Usage(used.TotalMilliseconds / watch.Elapsed.TotalMilliseconds * 100, app.WorkingSet64, app.PrivateMemorySize64);
    }

    /// <summary>How long the test's copy of Stream Studio has been running (it's ended at <see cref="AppTimeLimit"/>).</summary>
    private void LogRunTime()
    {
        using var app = Process.GetProcessById(AppProcessId);
        Log($"Stream Studio has been running for {(DateTime.Now - app.StartTime).TotalSeconds:0.0} s.");
    }

    /// <summary>The app's soundboard windows showing on the hidden desktop (there should never be more than one).</summary>
    private Task<nint[]> SoundboardWindowsAsync()
    {
        var desktop = Desktop;
        var processId = AppProcessId;
        return desktop.RunAsync(() => desktop.Windows()
            .Where(handle => E2ENative.ProcessIdOf(handle) == processId
                && E2ENative.IsWindowVisible(handle)
                && string.Equals(E2ENative.Title(handle), WindowTitle, StringComparison.Ordinal)
                && E2ENative.ClassName(handle).StartsWith("HwndWrapper[", StringComparison.Ordinal))
            .ToArray());
    }

    private async Task<nint> WaitForSoundboardWindowAsync(TimeSpan timeout, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var windows = await SoundboardWindowsAsync();
            Assert.True(windows.Length <= 1, $"{windows.Length} soundboard windows are showing; there should only ever be one.");
            if (windows.Length == 1) return windows[0];
            if (watch.Elapsed > timeout) throw new TimeoutException($"The soundboard window didn't show within {timeout.TotalSeconds:0} s.\n{AppLogTail(20)}");
            await Task.Delay(200, ct);
        }
    }

    private async Task WaitForNoSoundboardWindowAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        while ((await SoundboardWindowsAsync()).Length > 0)
        {
            if (watch.Elapsed > TimeSpan.FromSeconds(15)) throw new TimeoutException($"The soundboard window didn't close.\n{AppLogTail(20)}");
            await Task.Delay(200, ct);
        }
    }

    /// <summary>How the window is set up and where it is, in screen pixels, and what a click on its middle would reach.</summary>
    private Task<WindowFacts> ReadSoundboardWindowAsync(nint handle)
    {
        var desktop = Desktop;
        return desktop.RunAsync(() => E2ENative.InScreenPixels(() =>
        {
            var box = E2ENative.WindowBox(handle);
            var atCentre = E2ENative.WindowAt(box.CentreX, box.CentreY);
            var name = atCentre == 0 ? "nothing"
                : atCentre == handle ? "the soundboard window"
                : $"“{E2ENative.Title(atCentre)}” ({E2ENative.ClassName(atCentre)})";
            return new WindowFacts(E2ENative.ExStyle(handle), box, E2ENative.ScreenOf(handle), E2ENative.MainScreen(), atCentre, name);
        }));
    }

    private AppSettings ReadSettings()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return JsonSerializer.Deserialize<AppSettings>(QuitPathsFixture.ReadShared(Paths.SettingsFile), StudioJson.File)
                    ?? throw new InvalidDataException("settings.json is empty.");
            }
            catch (Exception ex) when (attempt < 30 && ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                // Stream Studio is saving it right now.
                Thread.Sleep(100);
            }
        }
    }

    private async Task<AppSettings> WaitForSettingsAsync(Func<AppSettings, bool> done, string what, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var settings = ReadSettings();
            if (done(settings)) return settings;
            if (watch.Elapsed > TimeSpan.FromSeconds(10)) throw new TimeoutException($"Timed out waiting for {what}.\n{AppLogTail(15)}");
            await Task.Delay(200, ct);
        }
    }

    /// <summary>Everything in the app's logs.</summary>
    private string AppLogText()
    {
        var logs = new DirectoryInfo(Paths.LogsDir);
        return logs.Exists
            ? string.Join('\n', logs.GetFiles().OrderBy(f => f.Name, StringComparer.Ordinal).Select(f => QuitPathsFixture.ReadShared(f.FullName)))
            : string.Empty;
    }

    private async Task<string> WaitForLogAsync(Func<string, bool> done, string what, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var text = AppLogText();
            if (done(text)) return text;
            if (watch.Elapsed > TimeSpan.FromSeconds(10)) throw new TimeoutException($"Timed out waiting for {what}.\n{AppLogTail(20)}");
            await Task.Delay(200, ct);
        }
    }

    /// <summary>Errors that pages caught, from the app's log (each shows “Something went wrong on this page.”).</summary>
    private string[] PageErrors() => AppLogText().Split('\n')
        .Where(line => line.Contains(" ERR ", StringComparison.Ordinal) && line.Contains("ErrorBoundary", StringComparison.Ordinal))
        .Select(line => line.Trim())
        .ToArray();

    private sealed record Play(double Volume);

    private sealed record OtherRow(string Name, string Keys, string Note, string Problem);

    private sealed record Usage(double CorePercent, long WorkingSet, long PrivateBytes)
    {
        public override string ToString() => string.Create(
            CultureInfo.InvariantCulture,
            $"{CorePercent:0.00}% of one processor core ({CorePercent / Environment.ProcessorCount:0.000}% of the whole PC), {WorkingSet / 1048576.0:0} MB of memory ({PrivateBytes / 1048576.0:0} MB its own)");
    }

    private sealed record WindowFacts(long ExStyle, E2ENative.Box Box, E2ENative.Box Screen, E2ENative.Box Main, nint AtCentre, string AtCentreName)
    {
        public override string ToString() => $"{Box} on a {Screen.Width}x{Screen.Height} screen, extended style 0x{ExStyle:X8}";
    }
}
