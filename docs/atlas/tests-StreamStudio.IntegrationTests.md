# tests/StreamStudio.IntegrationTests

[All projects](README.md) · [Reading guide](../repository-guide.md)

## tests/StreamStudio.IntegrationTests

| File | How to read it |
|---|---|
| [AssemblyInfo.cs](../../tests/StreamStudio.IntegrationTests/AssemblyInfo.cs) | These tests drive real MediaMTX/FFmpeg processes and browsers against real-time deadlines, so they run one at a |
| [ScaffoldTests.cs](../../tests/StreamStudio.IntegrationTests/ScaffoldTests.cs) | Declares ScaffoldTests. Methods to explore: IntegrationTestsAreOptIn. |
| [StreamStudio.IntegrationTests.csproj](../../tests/StreamStudio.IntegrationTests/StreamStudio.IntegrationTests.csproj) | Build definition for StreamStudio.IntegrationTests. References: StreamStudio.App.csproj, StreamStudio.Core.csproj, StreamStudio.Overlay.csproj, StreamStudio.Engine.csproj, StreamStudio.TestGame.csproj. |
| [TestPorts.cs](../../tests/StreamStudio.IntegrationTests/TestPorts.cs) | Ports for the newer end-to-end tests: 127.0.0.1 only, inside 19600-19699 by default, so Windows Firewall never asks and nothing is reachable from the network. Declares TestPorts. |

## tests/StreamStudio.IntegrationTests/Chat

| File | How to read it |
|---|---|
| [FakeTwitchChatServer.cs](../../tests/StreamStudio.IntegrationTests/Chat/FakeTwitchChatServer.cs) | A stand-in for Twitch's chat server, on 127.0.0.1:19800-19899 only, so chat tests never reach Twitch or anyone's real channel. It accepts Stream Studio's anonymous read-only sign-in, answers PING, records what it's sent, and sends whatever chat lines a test gives it. Declares FakeTwitchChatServer. |

## tests/StreamStudio.IntegrationTests/ChatPanel

| File | How to read it |
|---|---|
| [chat-panel.test.mjs](../../tests/StreamStudio.IntegrationTests/ChatPanel/chat-panel.test.mjs) | Start with: fakeList; fakeDotNet; withObservers. |

## tests/StreamStudio.IntegrationTests/Components

| File | How to read it |
|---|---|
| [JsModuleTests.cs](../../tests/StreamStudio.IntegrationTests/Components/JsModuleTests.cs) | How a component's script (the app's JsModule ) is let go of while the page is still busy with it: a call that hasn't gone yet never reaches the page afterwards, letting go never waits for the page, and the last call goes after the ones before it. Declares JsModuleTests. |
| [SoundSelectionTests.cs](../../tests/StreamStudio.IntegrationTests/Components/SoundSelectionTests.cs) | Declares SoundSelectionTests. Methods to explore: Tag\_filter\_marks\_partial\_groups\_and\_updates\_after\_group\_toggle\_and\_parameter\_changes, Reward\_editor\_watches\_studio\_and\_prunes\_a\_stale\_tag\_selection, Options\_keep\_button\_ids\_and\_restore\_linked\_or\_media\_only\_choices. |
| [SoundTrimEditorTests.cs](../../tests/StreamStudio.IntegrationTests/Components/SoundTrimEditorTests.cs) | Declares SoundTrimEditorTests. Methods to explore: An\_end\_only\_trim\_can\_be\_removed\_with\_the\_slider\_or\_whole\_sound, Returning\_to\_the\_saved\_end\_disables\_save\_and\_undo\_restores\_the\_saved\_trim, Removing\_an\_end\_keeps\_a\_saved\_start\_and\_reset\_can\_also\_clear\_the\_start. |
| [SoundboardDragDropTests.cs](../../tests/StreamStudio.IntegrationTests/Components/SoundboardDragDropTests.cs) | Declares SoundboardDragDropTests. Methods to explore: A\_group\_dropped\_on\_an\_occupied\_groups\_sound\_nests\_in\_that\_group, A\_sound\_dropped\_on\_another\_sound\_reorders\_before\_it, A\_sound\_dropped\_on\_another\_groups\_sound\_moves\_before\_it. |
| [YouTubeConnectTests.cs](../../tests/StreamStudio.IntegrationTests/Components/YouTubeConnectTests.cs) | Declares YouTubeConnectTests. Methods to explore: Saved\_credentials\_are\_restored\_only\_after\_leaving\_an\_active\_connection. |
| [sound-tag-filter.test.mjs](../../tests/StreamStudio.IntegrationTests/Components/sound-tag-filter.test.mjs) | Start with: group checkboxes reflect partial selection on every render, scoped to the filter; filter stays inside the scroll area and follows resize, scroll and group expansion. |
| [soundboard-drag.test.mjs](../../tests/StreamStudio.IntegrationTests/Components/soundboard-drag.test.mjs) | Pointer and payload tests for the Soundboard's floating drag interaction. |

## tests/StreamStudio.IntegrationTests/Engine

| File | How to read it |
|---|---|
| [BuiltInEffectsIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Engine/BuiltInEffectsIntegrationTests.cs) | Declares BuiltInEffectsIntegrationTests. Methods to explore: ChromaKeyAppliesLiveAndPersists, Services, CreateColorAsync. |
| [BuiltInEngineIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Engine/BuiltInEngineIntegrationTests.cs) | The built-in video engine end to end, the way the app runs it: the pinned OBS runtime installed from its official zip, StreamStudio.Engine.exe started and supervised, one-click Go Live through the relay to a platform (a local MediaMTX standing in for Twitch), then a clean... Declares BuiltInEngineIntegrationTests. |
| [CameraBusyE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Engine/CameraBusyE2ETests.cs) | Declares CameraBusyE2ETests. Methods to explore: BusyCameraLogBecomesFriendlyMessageAndTryAgainReactivatesSource, Services, CreateSafeColorAsync. |
| [CameraWindowFeedIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Engine/CameraWindowFeedIntegrationTests.cs) | The camera window with the real built-in engine, driven the way the app drives it: memory and a signal handed to the engine through EngineFrameFeedService, and the pictures read back out of that memory. Declares CameraWindowFeedIntegrationTests. |
| [DeviceSharingE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Engine/DeviceSharingE2ETests.cs) | Sharing one device on the real built-in engine. Two colour sources with the same settings stand in for two copies of one camera: sharing must leave both the normal picture and the TikTok picture of every scene pixel for pixel as they were, keep every item's settings, and Undo... Declares DeviceSharingE2ETests. |
| [EngineEditUndoE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Engine/EngineEditUndoE2ETests.cs) | Undo and redo of a source's settings, its effects and the mixer on the real built-in engine: undoing everything must leave the picture, the effects (kind, settings, order, on or off) and the volume and headphones exactly as they were. Declares EngineEditUndoE2ETests. |
| [EngineUndoE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Engine/EngineUndoE2ETests.cs) | Undo and redo of scene, source and item changes on the real built-in engine, which numbers a scene's items from 1 again when a deleted scene comes back. Declares EngineUndoE2ETests. |
| [GameAnotherWayE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Engine/GameAnotherWayE2ETests.cs) | "Show game another way" on the real engine: the stand-in must take the game's TikTok placement along, so the TikTok picture keeps its layout. Declares GameAnotherWayE2ETests. |
| [GameCaptureE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Engine/GameCaptureE2ETests.cs) | Game capture end to end: the built-in engine hooks a tiny Direct3D 11 game that the tests build (64-bit, and 32-bit under the 32-bit dotnet.exe when that's installed) and the captured picture is checked pixel by pixel. No real games and no anti-cheat. Declares GameCaptureE2ETests. |
| [KeptLog.cs](../../tests/StreamStudio.IntegrationTests/Engine/KeptLog.cs) | Keeps warnings and errors (with their exceptions) so a failed undo step can say why. Declares KeptLog. |
| [LayoutEditorPerfTests.SharpAndSmooth.cs](../../tests/StreamStudio.IntegrationTests/Engine/LayoutEditorPerfTests.SharpAndSmooth.cs) | 0.7.0's Sharp and smooth (1080p, 60 frames a second, 6000 kbps) live with the built-in engine, with TikTok's Best picture following Twitch (1080x1920, up to 60 frames a second), both to the test server on 127.0.0.1. Declares LayoutEditorPerfTests. |
| [LayoutEditorPerfTests.cs](../../tests/StreamStudio.IntegrationTests/Engine/LayoutEditorPerfTests.cs) | Live with the built-in engine while the layout is edited. Declares LayoutEditorPerfTests. |
| [MakeupFilterIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Engine/MakeupFilterIntegrationTests.cs) | The "Makeup and touch-up" video effect inside the real built-in engine: its shader compiles under libobs, the face models load, a real face is made up live and the look comes off again. Declares MakeupFilterIntegrationTests. |
| [ObsReimportDryRunTests.cs](../../tests/StreamStudio.IntegrationTests/Engine/ObsReimportDryRunTests.cs) | Declares ObsReimportDryRunTests. Methods to explore: RealDataDryRunSkipsUnlessFolderIsProvided, SyntheticDryRunPrintsOnlyCountsAndTypes, DryRunAsync. |
| [ObsReimportE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Engine/ObsReimportE2ETests.cs) | Declares ObsReimportE2ETests. Methods to explore: BringOverFromFakeObsKeepsStreamStudioWorkAndUndoRestoresBytes, BringOver, Services. |
| [TikTokChatMaskIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Engine/TikTokChatMaskIntegrationTests.cs) | Chat stays off TikTok's picture, with the real built-in engine: the part of Stream Studio's overlay page that its chat box sits on is left out of TikTok's picture (in a scene, and in a scene inside another scene), while the rest of the page, and the normal picture, still show... Declares TikTokChatMaskIntegrationTests. |

## tests/StreamStudio.IntegrationTests/EnginePreview

| File | How to read it |
|---|---|
| [engine-preview.test.mjs](../../tests/StreamStudio.IntegrationTests/EnginePreview/engine-preview.test.mjs) | Start with: newBuffer; writeFrame; nothing to draw before the engine shares a picture. |

## tests/StreamStudio.IntegrationTests/Overlay

| File | How to read it |
|---|---|
| [OverlayPlaywrightTests.cs](../../tests/StreamStudio.IntegrationTests/Overlay/OverlayPlaywrightTests.cs) | Declares OverlayPlaywrightTests, IntegrationOverlayHost, IntegrationSecrets, IntegrationRuntime, IntegrationLiveScene, IntegrationChat, IntegrationMedia. Methods to explore: StageRenders, ShowAndHideStickerUpdatesDomWithinOneSecondAndFades, RotatedStickerKeepsBoundingBoxDuringAndAfterAnimation. |
| [overlay-alert.test.mjs](../../tests/StreamStudio.IntegrationTests/Overlay/overlay-alert.test.mjs) | Start with: an alert from the app is drawn as it says; an alert without a usable id is not drawn; only a media file name from the app is used for the picture. |
| [overlay-chat.test.mjs](../../tests/StreamStudio.IntegrationTests/Overlay/overlay-chat.test.mjs) | Start with: every message shows its platform, with the logo served next to the overlay; messages from before platforms existed are Twitch chat, named in words; a platform without a logo shows its name instead. |
| [overlay-interop.test.mjs](../../tests/StreamStudio.IntegrationTests/Overlay/overlay-interop.test.mjs) | Start with: a preview whose page was left before it started is skipped without an error; a preview on the page starts, gets messages and goes away; a preview-only state replaces public overlay state without changing other messages. |
| [overlay-preview-sound.test.mjs](../../tests/StreamStudio.IntegrationTests/Overlay/overlay-preview-sound.test.mjs) | Start with: a sound plays from the preview address with its volume kept in range; boosted app previews enable anonymous CORS before assigning the virtual host source; app sound and editor previews share the selected boundaries. |
| [overlay-scenes.test.mjs](../../tests/StreamStudio.IntegrationTests/Overlay/overlay-scenes.test.mjs) | Start with: a text without a list of scenes is on every scene, and one with a list only on those scenes; a text kept to some scenes stays off the stream until the live scene is known; a scene intro ends its seconds after its scene went live. |
| [overlay-sound-confirmation.test.mjs](../../tests/StreamStudio.IntegrationTests/Overlay/overlay-sound-confirmation.test.mjs) | Start with: setup; only the end of playback confirms success; an error, rejected play, or stop reports failure once. |
| [sound-playback.test.mjs](../../tests/StreamStudio.IntegrationTests/Overlay/sound-playback.test.mjs) | Start with: near; setup; response. |

## tests/StreamStudio.IntegrationTests/Platforms

| File | How to read it |
|---|---|
| [FakeTwitchApiServer.cs](../../tests/StreamStudio.IntegrationTests/Platforms/FakeTwitchApiServer.cs) | A strict stand-in for Twitch's API on 127.0.0.1:19700-19799, for the end-to-end checks of 0.11.0's viewer count and stream title and 0.12.0's alerts. Declares FakeTwitchApiServer, FakeTwitchApiRequest, FakeTwitchSubscription. |
| [FakeTwitchEventSubServer.cs](../../tests/StreamStudio.IntegrationTests/Platforms/FakeTwitchEventSubServer.cs) | A stand-in for Twitch's EventSub WebSocket server (eventsub.wss.twitch.tv) on 127.0.0.1, in the Twitch stand-ins' 19700-19799, for the end-to-end checks of 0.12.0's alerts. Declares FakeTwitchEventSubServer, FakeEventSubSession. |

## tests/StreamStudio.IntegrationTests/Recording

| File | How to read it |
|---|---|
| [ReelForgeIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Recording/ReelForgeIntegrationTests.cs) | Declares ReelForgeIntegrationTests. Methods to explore: Bundled\_editor\_imports\_local\_recordings\_offline\_and\_keeps\_the\_editing\_project, Bundled\_editor\_adds\_soundboard\_sounds\_as\_back\_to\_back\_sound\_effects, WriteWave. |
| [ReelForgeSoundboardImportTests.cs](../../tests/StreamStudio.IntegrationTests/Recording/ReelForgeSoundboardImportTests.cs) | Declares ReelForgeSoundboardImportTests. Methods to explore: Dispose, Portable\_Soundboard\_backup\_adds\_its\_unique\_sounds\_and\_skips\_missing\_files, Stream\_Studio\_sounds\_are\_read\_only\_and\_repeated\_media\_is\_added\_once. |
| [StreamRecordingIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Recording/StreamRecordingIntegrationTests.cs) | Declares StreamRecordingIntegrationTests. Methods to explore: Clips\_the\_actual\_preceding\_five\_minutes\_with\_sound\_and\_preserves\_the\_original, Real\_capture\_copies\_a\_stream\_without\_changing\_its\_picture\_and\_finishes\_a\_local\_file, WaitRecordingAsync. |
| [reelforge-caption-guards.test.mjs](../../tests/StreamStudio.IntegrationTests/Recording/reelforge-caption-guards.test.mjs) | Start with: a reviewed model is always fetched at the reviewed version; any other version of a reviewed model is refused; other models and other places are refused. |
| [shallot-prompter.test.mjs](../../tests/StreamStudio.IntegrationTests/Recording/shallot-prompter.test.mjs) | Start with: teleprompter scrolls at its chosen speed, pauses, and resets; attaching a new story resets and stops the previous playback; clearing private content stops playback and clears both script views before capture is restored. |

## tests/StreamStudio.IntegrationTests/Relay

| File | How to read it |
|---|---|
| [RelayEngineIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Relay/RelayEngineIntegrationTests.cs) | Declares RelayEngineIntegrationTests. Methods to explore: RealBinariesRelayCopyAndVerticalAndMaskSecrets, RequiredFile, Start. |
| [RelaySecurityIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Relay/RelaySecurityIntegrationTests.cs) | The 0.8 security fixes against the real MediaMTX and FFmpeg, on 127.0.0.1 only (ports from TestPorts). Declares RelaySecurityIntegrationTests. |

## tests/StreamStudio.IntegrationTests/Shell

| File | How to read it |
|---|---|
| [AlertsE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/AlertsE2ETests.cs) | Opt-in end-to-end test of sound alerts (0.12.0), in the real, built app on the test's hidden desktop (see StudioAppTestBase). Declares AlertsE2ETests. |
| [AppUnderTest.cs](../../tests/StreamStudio.IntegrationTests/Shell/AppUnderTest.cs) | One copy of the real, built Stream Studio under test: started suspended on the hidden desktop, put in the test's job (so nothing it starts can outlive the test), then resumed. Declares AppUnderTest. |
| [CameraWindowE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/CameraWindowE2ETests.cs) | Opt-in end-to-end test of the camera window (0.14.0), in the real, built app on the test's hidden desktop (see StudioAppTestBase). Declares CameraWindowE2ETests. |
| [ChatPanelE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/ChatPanelE2ETests.cs) | Opt-in end-to-end test of the chat on the Studio page in the real, built app (see StudioAppTestBase). Chat comes from a stand-in Twitch chat server on 127.0.0.1:19800-19899, never from Twitch. Declares ChatPanelE2ETests. |
| [ChatWindowE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/ChatWindowE2ETests.cs) | Opt-in end-to-end test of the chat window she can put over a game (0.9.0), in the real, built app on the test's hidden desktop (see StudioAppTestBase). Declares ChatWindowE2ETests. |
| [E2ENative.cs](../../tests/StreamStudio.IntegrationTests/Shell/E2ENative.cs) | The Win32 calls the quit-paths test needs: a desktop of its own, starting programs on it, and its windows. Declares E2ENative. |
| [FaceLookEditorE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/FaceLookEditorE2ETests.cs) | Opt-in check of the Makeup and touch-up editor in the real, built app (see StudioAppTestBase). Declares FaceLookEditorE2ETests. |
| [HiddenDesktop.cs](../../tests/StreamStudio.IntegrationTests/Shell/HiddenDesktop.cs) | A desktop of the test's own that is never shown: the copies of Stream Studio (and OBS) under test open their windows there, so nothing appears, takes focus or makes a sound on the real desktop, which may be captured live. Declares HiddenDesktop, TestPorts. |
| [KickCallbackTests.cs](../../tests/StreamStudio.IntegrationTests/Shell/KickCallbackTests.cs) | Declares KickCallbackTests. Methods to explore: Callback\_accepts\_only\_the\_expected\_loopback\_host\_and\_single\_parameters. |
| [LayoutEditorE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/LayoutEditorE2ETests.cs) | Opt-in end-to-end tests of the layout editor in the real, built app (see StudioAppTestBase), with the mouse and the keyboard: dragging, snapping to the middle with its guide, Ctrl to drag without snapping, arrow-key nudges, Ctrl+Z and Ctrl+Y, Ctrl+click to select more than... Declares LayoutEditorE2ETests. |
| [NewWindowGuardE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/NewWindowGuardE2ETests.cs) | The page can't open a new window to an address the link policy refuses (opt-in). Declares NewWindowGuardE2ETests. |
| [NewsCaptureProtectionTests.cs](../../tests/StreamStudio.IntegrationTests/Shell/NewsCaptureProtectionTests.cs) | Declares NewsCaptureProtectionTests. Methods to explore: DocumentReplacementRetiresOnlyAcquisitionsFromThePreviousDocument, FailedProtectionDoesNotCreateAnAcquisition, SameDocumentNavigationKeepsTheVisibleScriptProtected. |
| [PortableObs.cs](../../tests/StreamStudio.IntegrationTests/Shell/PortableObs.cs) | Small portable OBS copies for the quit tests, unpacked from the official zip into the test's own folder. They keep their settings next to themselves, so her own OBS settings are never read or written. Declares PortableObs. |
| [ProblemsAndLogsE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/ProblemsAndLogsE2ETests.cs) | Opt-in end-to-end test of the problem notes in the real, built app: after a run that never said goodbye the page shows the calm "closed unexpectedly" message, and Settings has the Problems and logs card with its switches. The screenshots (STREAMSTUDIO\_SHOTS\_DIR) show both. Declares ProblemsAndLogsE2ETests. |
| [QuitPathsFixture.cs](../../tests/StreamStudio.IntegrationTests/Shell/QuitPathsFixture.cs) | Everything the quit-path tests share: a copy of the built app with its own data root, fake profile folders and ports in 127.0.0.1:19500-19599; the pinned tools; a hidden desktop; a local MediaMTX standing in for Twitch; and stand-ins for the other apps on her PC (Streamlabs'... Declares QuitPathsFixture. |
| [QuitPathsIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Shell/QuitPathsIntegrationTests.cs) | Opt-in end-to-end checks that every way of quitting Stream Studio closes everything it started, and nothing else. Declares QuitPathsIntegrationTests. |
| [ReconcilingWindowHostTests.cs](../../tests/StreamStudio.IntegrationTests/Shell/ReconcilingWindowHostTests.cs) | How a pop-out window's host catches its window up (the app's ReconcilingWindowHost ): on the window's own thread, always to the latest call, once for calls that came while that thread was busy, and quietly unless the window went by itself. Declares ReconcilingWindowHostTests. |
| [RecordPageE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/RecordPageE2ETests.cs) | The Record page in the real app (opt-in): records a video without going live, marks a moment, pauses and resumes, stops, then prepares it for ReelForge from the page and finds it on Editing. Pictures go to STREAMSTUDIO\_SHOTS\_DIR. Declares RecordPageE2ETests. |
| [RecorderE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/RecorderE2ETests.cs) | Opt-in end-to-end test of the sound recorder (0.13.0), in the real, built app on the test's hidden desktop (see StudioAppTestBase). Declares RecorderE2ETests. |
| [SceneSwitcherE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/SceneSwitcherE2ETests.cs) | Choosing scenes in the real, built app (opt-in, see StudioAppTestBase), with three scenes and a "Shorts" group. Tiles control output on Studio and Go Live, while Edit selects an off-air scene. Pictures go to STREAMSTUDIO\_SHOTS\_DIR. Declares SceneSwitcherE2ETests. |
| [ScreenshotTourTests.cs](../../tests/StreamStudio.IntegrationTests/Shell/ScreenshotTourTests.cs) | Opt-in tour of the new screens, for the pull request, with made-up OBS and Streamlabs files (see StudioAppTestBase). Nothing is ever added, brought over or copied: every window is closed instead. Declares ScreenshotTourTests. |
| [ShallotStudioE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/ShallotStudioE2ETests.cs) | Opt-in end-to-end smoke test of News (ShallotStudio in code) in the real, built app (made-up data only): Broadcast, Editions and Scripts draw, edition edits and removals can be taken back with Undo, and the theme can be changed. Declares ShallotStudioE2ETests. |
| [SoundboardUiTests.cs](../../tests/StreamStudio.IntegrationTests/Shell/SoundboardUiTests.cs) | The native soundboard naming and recorder controls; no window is shown and no audio device is opened. Declares SoundboardUiTests. |
| [SoundboardWindowE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/SoundboardWindowE2ETests.cs) | Opt-in end-to-end test of the pop-out soundboard (0.10.0), in the real, built app on the test's hidden desktop (see StudioAppTestBase). Its sounds are silent, at volume 0, and only play in the app, where the page's player is stood in for, so nothing is ever heard. Declares SoundboardWindowE2ETests. |
| [StartupToolsCheckE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/StartupToolsCheckE2ETests.cs) | Opt-in: only the copy of Stream Studio that opens checks the tools. The real, built app runs on a hidden desktop with its own data folder and the pinned tools. Declares StartupToolsCheckE2ETests. |
| [StickerMakerE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/StickerMakerE2ETests.cs) | Declares StickerMakerE2ETests. Methods to explore: StreamPictureStaysInItsFrameAndCanBeUsed. |
| [StreamQualityE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/StreamQualityE2ETests.cs) | Opt-in end-to-end test of Stream quality on the Settings page, in the real, built app with the built-in engine (see StudioAppTestBase). Declares StreamQualityE2ETests. |
| [StudioAppTestBase.cs](../../tests/StreamStudio.IntegrationTests/Shell/StudioAppTestBase.cs) | The real, built app for opt-in end-to-end tests: on a hidden desktop with its own data folder, profile folders and 127.0.0.1 ports, and pretend cameras (STREAMSTUDIO\_TEST\_FAKE\_DEVICES), so nothing on screen is real. Declares StudioAppTestBase. |
| [TextBannersE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/TextBannersE2ETests.cs) | Text &amp; banners and the Scenes list in the real app (opt-in), with three scenes in the engine: texts that belong to one scene or several, the social media bar and its accounts, the live scene deciding what shows, and selecting a scene on the Studio page before showing or... Declares TextBannersE2ETests. |
| [TwitchE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/TwitchE2ETests.cs) | Opt-in end-to-end test of seeing the viewer count and changing the stream title on Twitch (0.11.0), in the real, built app on the test's hidden desktop (see StudioAppTestBase). Declares TwitchE2ETests. |
| [UndoAcrossAreasE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Shell/UndoAcrossAreasE2ETests.cs) | Edits across the soundboard, stickers and widgets, taken back and put back with the header buttons and Ctrl+Z / Ctrl+Y. Declares UndoAcrossAreasE2ETests. |
| [YouTubeCallbackTests.cs](../../tests/StreamStudio.IntegrationTests/Shell/YouTubeCallbackTests.cs) | Declares YouTubeCallbackTests. Methods to explore: Callback\_accepts\_only\_expected\_host\_and\_single\_parameters. |
| [error-bridges.test.mjs](../../tests/StreamStudio.IntegrationTests/Shell/error-bridges.test.mjs) | Start with: load; the app page posts a problem with the prefix, cut short; the app page stops after twenty and never throws without the app. |
| [item-shortcuts.test.mjs](../../tests/StreamStudio.IntegrationTests/Shell/item-shortcuts.test.mjs) | Start with: el; the card itself gets its shortcuts; the three-dots button of the card gets them too. |
| [new-window-guard.test.mjs](../../tests/StreamStudio.IntegrationTests/Shell/new-window-guard.test.mjs) | Start with: loadPage; the guard listens first, for clicks and for middle-clicks; a plain link meant for this window is left to the app. |
| [sticker-maker.test.mjs](../../tests/StreamStudio.IntegrationTests/Shell/sticker-maker.test.mjs) | Start with: a picture that loads after the page let the editor go starts nothing, but open still says what it was. |

## tests/StreamStudio.IntegrationTests/StageEditor

| File | How to read it |
|---|---|
| [obs-arrange.test.mjs](../../tests/StreamStudio.IntegrationTests/StageEditor/obs-arrange.test.mjs) | Start with: the outline around several things covers turned ones by their corners; a turned thing is only hit inside its turned box; a group snaps by the edge of its outline and shows one guide. |
| [stage-editor-math.test.mjs](../../tests/StreamStudio.IntegrationTests/StageEditor/stage-editor-math.test.mjs) | Start with: an editor whose page was left before it started is skipped without an error; resize uses rotated local axes and keeps opposite edge fixed; rotation snaps to fifteen degrees. |

## tests/StreamStudio.IntegrationTests/Streamlabs

| File | How to read it |
|---|---|
| [StreamlabsImportE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Streamlabs/StreamlabsImportE2ETests.cs) | Declares StreamlabsImportE2ETests. Methods to explore: StreamlabsImportDryRunLoadsSafeSourcesAndKeepsSecretsOutOfFiles, RealDataDryRunPrintsOnlyCountsAndTypes, SyntheticDryRunOutputContainsNoNamesUrlsTokensOrPaths. |

## tests/StreamStudio.IntegrationTests/Tools

| File | How to read it |
|---|---|
| [ToolsIntegrationTests.cs](../../tests/StreamStudio.IntegrationTests/Tools/ToolsIntegrationTests.cs) | Declares ToolsIntegrationTests. Methods to explore: Dispose, OfficialResearchZipsImportAndVersionCheck, ResearchFfmpegCanBeUsedAsCustomFfmpeg. |
| [VelopackToolMigrationE2ETests.cs](../../tests/StreamStudio.IntegrationTests/Tools/VelopackToolMigrationE2ETests.cs) | Declares VelopackToolMigrationE2ETests. Methods to explore: SetupUpdateMovesDownloadedToolsOutOfTheVelopackRoot, Dispose, EnsureVpkAsync. |

## tests/StreamStudio.IntegrationTests/Updates

| File | How to read it |
|---|---|
| [AppUpdateBannerTests.cs](../../tests/StreamStudio.IntegrationTests/Updates/AppUpdateBannerTests.cs) | Declares AppUpdateBannerTests. Methods to explore: Status\_region\_is\_present\_before\_and\_after\_an\_update\_becomes\_ready, StatusContent, AssertButton. |
| [AppUpdateCheckTests.cs](../../tests/StreamStudio.IntegrationTests/Updates/AppUpdateCheckTests.cs) | Declares AppUpdateCheckTests. Methods to explore: Automatic\_check\_does\_not\_contact\_the\_feed\_when\_ineligible, Automatic\_check\_rechecks\_eligibility\_before\_downloading, A\_pending\_download\_is\_offered\_without\_an\_automatic\_feed\_check. |
| [AppUpdateServiceTests.cs](../../tests/StreamStudio.IntegrationTests/Updates/AppUpdateServiceTests.cs) | Declares AppUpdateServiceTests. Methods to explore: Update\_requires\_uncontrolled\_obs\_stream\_to\_stop, A\_committing\_update\_stops\_a\_stream\_that\_was\_not\_live\_during\_the\_first\_guard, A\_session\_started\_during\_editor\_approval\_is\_rechecked\_before\_scheduling. |
| [AppUpdateWorkerTests.cs](../../tests/StreamStudio.IntegrationTests/Updates/AppUpdateWorkerTests.cs) | Declares AppUpdateWorkerTests. Methods to explore: Starting\_a\_stream\_quietly\_cancels\_the\_automatic\_check, Stopping\_the\_host\_still\_cancels\_the\_worker\_check, Recording\_alone\_keeps\_the\_automatic\_check\_eligible. |
| [VelopackFeedTests.cs](../../tests/StreamStudio.IntegrationTests/Updates/VelopackFeedTests.cs) | Declares VelopackFeedTests. Methods to explore: Cancelling\_a\_feed\_read\_cancels\_the\_underlying\_request, A\_feed\_failure\_is\_awaited\_and\_headers\_are\_preserved. |
