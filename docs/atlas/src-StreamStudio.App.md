# src/StreamStudio.App

[All projects](README.md) · [Reading guide](../repository-guide.md)

## src/StreamStudio.App

| File | How to read it |
|---|---|
| [App.xaml](../../src/StreamStudio.App/App.xaml) | WPF Application for App; defines native resources or visual structure. |
| [App.xaml.cs](../../src/StreamStudio.App/App.xaml.cs) | Declares App. Methods to explore: OnStartup, ShutdownGracefullyAsync, QuitAsync. |
| [MainWindow.xaml](../../src/StreamStudio.App/MainWindow.xaml) | WPF Window for MainWindow; defines native resources or visual structure. |
| [MainWindow.xaml.cs](../../src/StreamStudio.App/MainWindow.xaml.cs) | Declares MainWindow. Methods to explore: ProtectNewsFromCapture, KeepNewsOutOfCaptures, RestoreNewsCaptureVisibility. |
| [Program.cs](../../src/StreamStudio.App/Program.cs) | Declares Program. Methods to explore: Main, WaitForOpenCopy, WaitForLockOrShown. |
| [StreamStudio.App.csproj](../../src/StreamStudio.App/StreamStudio.App.csproj) | Build definition for StreamStudio.App. References: StreamStudio.Core.csproj, StreamStudio.Overlay.csproj, StreamStudio.Engine.csproj. |
| [WebViewRuntimeWindow.xaml](../../src/StreamStudio.App/WebViewRuntimeWindow.xaml) | WPF Window for WebViewRuntimeWindow; defines native resources or visual structure. |
| [WebViewRuntimeWindow.xaml.cs](../../src/StreamStudio.App/WebViewRuntimeWindow.xaml.cs) | Declares WebViewRuntimeWindow. Methods to explore: Download\_Click, Close\_Click. |
| [app.manifest](../../src/StreamStudio.App/app.manifest) | Windows process manifest; read alongside the owning project file. |

## src/StreamStudio.App/Assets

| File | How to read it |
|---|---|
| [StreamStudio-live.ico](../../src/StreamStudio.App/Assets/StreamStudio-live.ico) | Tray icon for the live state. |
| [StreamStudio-problem.ico](../../src/StreamStudio.App/Assets/StreamStudio-problem.ico) | Tray icon for a problem state. |
| [StreamStudio.ico](../../src/StreamStudio.App/Assets/StreamStudio.ico) | Primary Windows app icon; used by the app project and shell. |

## src/StreamStudio.App/Components/GoLive

| File | How to read it |
|---|---|
| [DestinationHelp.razor](../../src/StreamStudio.App/Components/GoLive/DestinationHelp.razor) | Blazor component or shared Razor directives. |
| [DestinationHelp.razor.css](../../src/StreamStudio.App/Components/GoLive/DestinationHelp.razor.css) | Scoped styles for DestinationHelp.razor. |
| [EngineOfferCard.razor](../../src/StreamStudio.App/Components/GoLive/EngineOfferCard.razor) | Blazor component or shared Razor directives. Go Live: the one-time offer to stream without OBS, for people who set up Stream Studio before it had its own video engine. Uses ISettingsService, IRelayEngine, IObsController, NavigationManager, IToastService. |
| [EngineOfferCard.razor.css](../../src/StreamStudio.App/Components/GoLive/EngineOfferCard.razor.css) | Scoped styles for EngineOfferCard.razor. |
| [RecordingControls.razor](../../src/StreamStudio.App/Components/GoLive/RecordingControls.razor) | Blazor component or shared Razor directives. Uses ISettingsService, IStreamRecording, IVoiceClips, IRelayEngine, IOfflineRecording, ClipChanges, IUndoHistory. |
| [RecordingControls.razor.css](../../src/StreamStudio.App/Components/GoLive/RecordingControls.razor.css) | Scoped styles for RecordingControls.razor. |
| [ServerSecurityNote.razor](../../src/StreamStudio.App/Components/GoLive/ServerSecurityNote.razor) | Blazor component or shared Razor directives. Whether a destination's server keeps the stream key private on the way, with a one-click switch when it could. |
| [ServerSecurityNote.razor.css](../../src/StreamStudio.App/Components/GoLive/ServerSecurityNote.razor.css) | Scoped styles for ServerSecurityNote.razor. |

## src/StreamStudio.App/Components

| File | How to read it |
|---|---|
| [JsModule.cs](../../src/StreamStudio.App/Components/JsModule.cs) | One of the page's scripts (under wwwroot/js) that a component uses: imported the first time it's needed and let go of when the component goes. By then the page may have gone (the window closed or reloaded), so letting go never throws. Declares JsModule. |
| [ModelComponent.cs](../../src/StreamStudio.App/Components/ModelComponent.cs) | The base of a component drawn from a page model (a PageModel ): the model is made for this component and goes with it, and the component draws again whenever the model says so. The markup copies Model.State once at its start and draws that copy. Declares ModelComponent. |
| [Routes.razor](../../src/StreamStudio.App/Components/Routes.razor) | Blazor component or shared Razor directives. |
| [SubscribingComponent.cs](../../src/StreamStudio.App/Components/SubscribingComponent.cs) | The base of a component that draws what services tell it. It listens with Watch (or Listen ) and stops listening by itself when it goes. Declares SubscribingComponent. |
| [UiInterop.cs](../../src/StreamStudio.App/Components/UiInterop.cs) | Declares IUiInterop, UiInterop. Methods to explore: FocusAsync, ScrollToTopAsync, RevealAsync. |
| [_Imports.razor](../../src/StreamStudio.App/Components/_Imports.razor) | Blazor component or shared Razor directives. |

## src/StreamStudio.App/Components/Layout

| File | How to read it |
|---|---|
| [AppUpdateBanner.razor](../../src/StreamStudio.App/Components/Layout/AppUpdateBanner.razor) | Blazor component or shared Razor directives. Uses IAppUpdateService, IUiInterop, ILogger&lt;AppUpdateBanner&gt;. |
| [AppUpdateBanner.razor.css](../../src/StreamStudio.App/Components/Layout/AppUpdateBanner.razor.css) | Scoped styles for AppUpdateBanner.razor. |
| [EngineNoticeBanner.razor](../../src/StreamStudio.App/Components/Layout/EngineNoticeBanner.razor) | Blazor component or shared Razor directives. Messages from the built-in video engine at the top of every page: it stopped and was restarted (and whether she's live again), a scenes backup was loaded, a source couldn't load. Notices stay until she dismisses them. Uses IEngineSupervisor, ISettingsService, IUiInterop, ILogger&lt;EngineNoticeBanner&gt;. |
| [EngineNoticeBanner.razor.css](../../src/StreamStudio.App/Components/Layout/EngineNoticeBanner.razor.css) | Scoped styles for EngineNoticeBanner.razor. |
| [MainLayout.razor](../../src/StreamStudio.App/Components/Layout/MainLayout.razor) | Blazor component or shared Razor directives. Inside the themed shell, so its text follows the theme like the other dialogs. Uses ISettingsService, IRelayEngine, IObsController, ISecretMasker, IClipboardService, IShellNavigationRegistry, NavigationManager, IUiInterop, IOverlayFeed, IToastService, IStudioService. |
| [NavMenu.razor](../../src/StreamStudio.App/Components/Layout/NavMenu.razor) | Blazor component or shared Razor directives. Uses IRelayEngine, IMagicMirrorWindow, IObsController, IToolsManager, IEngineSupervisor, ISettingsService, TimeProvider. |
| [NavMenu.razor.css](../../src/StreamStudio.App/Components/Layout/NavMenu.razor.css) | Scoped styles for NavMenu.razor. |
| [PreviousRunBanner.razor](../../src/StreamStudio.App/Components/Layout/PreviousRunBanner.razor) | Blazor component or shared Razor directives. Shown once at the top of every page after Stream Studio closed unexpectedly last time. Stays until she dismisses it. Uses PreviousRunNotice, NavigationManager. |
| [PreviousRunBanner.razor.css](../../src/StreamStudio.App/Components/Layout/PreviousRunBanner.razor.css) | Scoped styles for PreviousRunBanner.razor. |

## src/StreamStudio.App/Components/Obs

| File | How to read it |
|---|---|
| [ObsSetupChecklist.razor](../../src/StreamStudio.App/Components/Obs/ObsSetupChecklist.razor) | Blazor component or shared Razor directives. |
| [ObsSetupChecklist.razor.css](../../src/StreamStudio.App/Components/Obs/ObsSetupChecklist.razor.css) | Scoped styles for ObsSetupChecklist.razor. |

## src/StreamStudio.App/Components/Pages

| File | How to read it |
|---|---|
| [About.razor](../../src/StreamStudio.App/Components/Pages/About.razor) | Page at /about. Uses IToolsManager, IShellService, ISettingsService. |
| [About.razor.css](../../src/StreamStudio.App/Components/Pages/About.razor.css) | Scoped styles for About.razor. |
| [Alerts.razor](../../src/StreamStudio.App/Components/Pages/Alerts.razor) | Page at /alerts. Alerts (0.12.0): a sound, and a popup on stream, for Twitch follows, subs, cheers, raids and more. Nothing here shows or logs a token; viewers' names and words only ever show as plain text. Uses IStudioService, IAlertQueue, ITwitchAlerts, ITwitchAccount, IMediaLibrary, NavigationManager. |
| [Alerts.razor.css](../../src/StreamStudio.App/Components/Pages/Alerts.razor.css) | Scoped styles for Alerts.razor. |
| [BringOver.razor](../../src/StreamStudio.App/Components/Pages/BringOver.razor) | Page at /bring-over. Uses ISceneImportBringOver, IUndoHistory, ISettingsService, IToastService, IDialogService, NavigationManager. |
| [BringOver.razor.css](../../src/StreamStudio.App/Components/Pages/BringOver.razor.css) | Scoped styles for BringOver.razor. The same card layout as the video engine setup screen. |
| [CameraWindowPage.razor](../../src/StreamStudio.App/Components/Pages/CameraWindowPage.razor) | Page at /camera-window. The camera window: her camera, or everything viewers see, in a window of its own for TikTok LIVE Studio to capture, because only one app can use a camera at a time. The window itself is drawn by CameraWindowHost. Uses ICameraWindow, IObsStudio, IObsController, ISettingsService. |
| [CameraWindowPage.razor.css](../../src/StreamStudio.App/Components/Pages/CameraWindowPage.razor.css) | Scoped styles for CameraWindowPage.razor. The camera window page: the window's controls on the left, how to show it in TikTok LIVE Studio on the right. |
| [ChatOverlay.razor](../../src/StreamStudio.App/Components/Pages/ChatOverlay.razor) | Page at /chat. Another way to lock and unlock it, for when the shortcut can't be used. Uses IStudioService, IChatFeed, IChatWindow, IChatWindowOnStream, IOverlayFeed, IOverlayInfo, ISettingsService, ITikTokChatGuard, NavigationManager, TimeProvider. |
| [ChatOverlay.razor.css](../../src/StreamStudio.App/Components/Pages/ChatOverlay.razor.css) | Scoped styles for ChatOverlay.razor. |
| [CloudFiles.razor](../../src/StreamStudio.App/Components/Pages/CloudFiles.razor) | Page at /cloud-files. Cloud files: everything the cloud library holds, as folders and a list that keeps itself up to date while the page is open. Looking only reads the library's list. Resync videos and Clear videos start from here, and sending is held while a stream or recording is running. |
| [CloudFiles.razor.css](../../src/StreamStudio.App/Components/Pages/CloudFiles.razor.css) | Scoped styles for CloudFiles.razor. |
| [CloudFilesList.razor](../../src/StreamStudio.App/Components/Pages/CloudFilesList.razor) | Blazor component or shared Razor directives. The files in the folder chosen on the Cloud files page. It redraws only when the list, folder, search or order changes, so upload progress elsewhere on the page never repaints a long table. |
| [CloudFilesList.razor.css](../../src/StreamStudio.App/Components/Pages/CloudFilesList.razor.css) | Scoped styles for CloudFilesList.razor. |
| [CloudLibraryPage.razor](../../src/StreamStudio.App/Components/Pages/CloudLibraryPage.razor) | Page at /cloud-library. Uses ICloudAccountStore, CloudLibraryConnectionLookup, MsalCloudSignIn, CloudSyncService, CloudSyncJournal, IStudioActivity, IClipboardService, IShellService, ILogger&lt;CloudLibraryPage&gt;. |
| [CloudLibraryPage.razor.css](../../src/StreamStudio.App/Components/Pages/CloudLibraryPage.razor.css) | Scoped styles for CloudLibraryPage.razor. |
| [CloudSettingsCard.razor](../../src/StreamStudio.App/Components/Pages/CloudSettingsCard.razor) | Blazor component or shared Razor directives. Uses SettingsTransferService, IShellService, ILogger&lt;CloudSettingsCard&gt;. |
| [CloudSettingsCard.razor.css](../../src/StreamStudio.App/Components/Pages/CloudSettingsCard.razor.css) | Scoped styles for CloudSettingsCard.razor. |
| [EngineSetup.razor](../../src/StreamStudio.App/Components/Pages/EngineSetup.razor) | Page at /engine-setup. Uses IObsImport, IUndoHistory, IToolsManager, ISettingsService, IRelayEngine, IObsController, IObsProcess, AppPaths, NavigationManager, IToastService, ILogger&lt;EngineSetup&gt;. |
| [EngineSetup.razor.css](../../src/StreamStudio.App/Components/Pages/EngineSetup.razor.css) | Scoped styles for EngineSetup.razor. |
| [GoLive.razor](../../src/StreamStudio.App/Components/Pages/GoLive.razor) | Page at /. Uses NavigationManager, IDialogService, IClipboardService. |
| [GoLive.razor.css](../../src/StreamStudio.App/Components/Pages/GoLive.razor.css) | Scoped styles for GoLive.razor. |
| [Goals.razor](../../src/StreamStudio.App/Components/Pages/Goals.razor) | Page at /goals. Uses IStudioService, IStudioEvents, IOverlayInfo, IMediaLibrary. |
| [Goals.razor.css](../../src/StreamStudio.App/Components/Pages/Goals.razor.css) | Scoped styles for Goals.razor. |
| [KickConnect.razor](../../src/StreamStudio.App/Components/Pages/KickConnect.razor) | Page at /kick. Uses IKickChatSettings, IChatFeed, NavigationManager, IKickAccount, IOverlayInfo, IShellService, IClipboardService. |
| [MagicMirrorRoot.razor](../../src/StreamStudio.App/Components/Pages/MagicMirrorRoot.razor) | Blazor component or shared Razor directives. Uses IObsStudio, ISettingsService, ILogger&lt;MagicMirrorRoot&gt;. |
| [MagicMirrorRoot.razor.css](../../src/StreamStudio.App/Components/Pages/MagicMirrorRoot.razor.css) | Scoped styles for MagicMirrorRoot.razor. |
| [News.razor](../../src/StreamStudio.App/Components/Pages/News.razor) | Page at /shallot. Uses IShallotService, IStudioService, IObsStudio, IOfflineRecording, IRelayEngine, IToastService, IJSRuntime, TimeProvider, ILogger&lt;News&gt;, MainWindow, NavigationManager. |
| [News.razor.css](../../src/StreamStudio.App/Components/Pages/News.razor.css) | Scoped styles for News.razor. A dim control room with a literal paper rundown: the scene, cue and script can be scanned without a cursor. Each theme only changes the custom properties below (and The Glomerulus adds its letterhead), never the layout. |
| [NewsAbout.razor](../../src/StreamStudio.App/Components/Pages/NewsAbout.razor) | Page at /shallot/about. Uses IShallotService. |
| [NewsAbout.razor.css](../../src/StreamStudio.App/Components/Pages/NewsAbout.razor.css) | Scoped styles for NewsAbout.razor. |
| [NewsEditions.razor](../../src/StreamStudio.App/Components/Pages/NewsEditions.razor) | Page at /shallot/editions. Uses IShallotService, IObsStudio, IOfflineRecording, IToastService, NavigationManager, TimeProvider. |
| [NewsEditions.razor.css](../../src/StreamStudio.App/Components/Pages/NewsEditions.razor.css) | Scoped styles for NewsEditions.razor. |
| [NewsScripts.razor](../../src/StreamStudio.App/Components/Pages/NewsScripts.razor) | Page at /shallot/scripts. Uses IShallotService, IOfflineRecording, IJSRuntime, IToastService, TimeProvider, ILogger&lt;NewsScripts&gt;, MainWindow. |
| [NewsScripts.razor.css](../../src/StreamStudio.App/Components/Pages/NewsScripts.razor.css) | Scoped styles for NewsScripts.razor. |
| [ObsSetup.razor](../../src/StreamStudio.App/Components/Pages/ObsSetup.razor) | Page at /obs. Uses IObsController, IDialogService, ISettingsService, ISecretStore, ISecretMasker, IRelayEngine, IOverlayInfo, IShellService, NavigationManager, ILogger&lt;ObsSetup&gt;. |
| [ObsSetup.razor.css](../../src/StreamStudio.App/Components/Pages/ObsSetup.razor.css) | Scoped styles for ObsSetup.razor. |
| [Record.razor](../../src/StreamStudio.App/Components/Pages/Record.razor) | Page at /record. Uses IOfflineRecording, IObsController. |
| [Record.razor.css](../../src/StreamStudio.App/Components/Pages/Record.razor.css) | Scoped styles for Record.razor. The record room: the picture and sound on the left; the recorder on the right, like Go Live. |
| [Recordings.razor](../../src/StreamStudio.App/Components/Pages/Recordings.razor) | Page at /recordings. Uses IStreamRecording, IOfflineRecording, IReelForgeEditor, IRelayEngine, IShellService, ILogger&lt;Recordings&gt;. |
| [Recordings.razor.css](../../src/StreamStudio.App/Components/Pages/Recordings.razor.css) | Scoped styles for Recordings.razor. |
| [Screens.razor](../../src/StreamStudio.App/Components/Pages/Screens.razor) | Page at /screens. Uses IStudioService, IMediaLibrary, ISettingsService. |
| [Screens.razor.css](../../src/StreamStudio.App/Components/Pages/Screens.razor.css) | Scoped styles for Screens.razor. |
| [SettingsPage.razor](../../src/StreamStudio.App/Components/Pages/SettingsPage.razor) | Page at /settings. Uses IFilePickerService, IShellService, IDialogService, IToastService, IClipboardService, NavigationManager. |
| [SettingsPage.razor.css](../../src/StreamStudio.App/Components/Pages/SettingsPage.razor.css) | Scoped styles for SettingsPage.razor. |
| [Shortcuts.razor](../../src/StreamStudio.App/Components/Pages/Shortcuts.razor) | Page at /shortcuts. Uses ISettingsService, IObsStudio, IHotkeyService. |
| [Shortcuts.razor.css](../../src/StreamStudio.App/Components/Pages/Shortcuts.razor.css) | Scoped styles for Shortcuts.razor. |
| [SoundRewards.razor](../../src/StreamStudio.App/Components/Pages/SoundRewards.razor) | Blazor component or shared Razor directives. Uses IStudioService, IUndoHistory, ITwitchAccount, ITwitchSoundRewards, RewardChanges, ITwitchAlerts, IAlertQueue, IMediaLibrary, IOverlayInfo, NavigationManager. |
| [SoundRewards.razor.css](../../src/StreamStudio.App/Components/Pages/SoundRewards.razor.css) | Scoped styles for SoundRewards.razor. |
| [Soundboard.razor](../../src/StreamStudio.App/Components/Pages/Soundboard.razor) | Page at /soundboard. Uses IStudioService, IStudioEvents, IOverlayInfo, IMediaLibrary, IUndoHistory, ISettingsService, ISoundboardWindow, ISoundKeys, TimeProvider, IUiInterop, CloudSyncService, IToastService, IJSRuntime. |
| [Soundboard.razor.css](../../src/StreamStudio.App/Components/Pages/Soundboard.razor.css) | Scoped styles for Soundboard.razor. |
| [StickerMaker.razor](../../src/StreamStudio.App/Components/Pages/StickerMaker.razor) | Page at /sticker-maker. Turns a picture (from a file or a moment grabbed from the stream) into a sticker, a Twitch emote, or both. Cropping, clearing the background and shaping happen in the page (js/sticker-maker.js); saving goes through the media library (stickers) and IEmoteExporter (emote files). Uses IJSRuntime, IObsPreview, IMediaLibrary, IStudioService, IEmoteExporter, IShellService. |
| [StickerMaker.razor.css](../../src/StreamStudio.App/Components/Pages/StickerMaker.razor.css) | Scoped styles for StickerMaker.razor. |
| [Stickers.razor](../../src/StreamStudio.App/Components/Pages/Stickers.razor) | Page at /stickers. Uses IStudioService, IStudioEvents, IOverlayInfo, IMediaLibrary, IUndoHistory, TimeProvider. |
| [Stickers.razor.css](../../src/StreamStudio.App/Components/Pages/Stickers.razor.css) | Scoped styles for Stickers.razor. |
| [StudioPage.razor](../../src/StreamStudio.App/Components/Pages/StudioPage.razor) | Page at /studio. The Studio: the place to change the stream. What viewers see, the scenes, what's in the scene, moving and resizing things on the picture, the sound and the stream quality. OBS does the work in the background. Uses ILogger&lt;StudioPage&gt;, IObsStudio, IObsPreview, IObsProcess, ISettingsService, IStreamingAppDetector, IToastService, EngineChanges, ILayoutHistory, ITikTokLayout. |
| [StudioPage.razor.css](../../src/StreamStudio.App/Components/Pages/StudioPage.razor.css) | Scoped styles for StudioPage.razor. |
| [TextBanners.razor](../../src/StreamStudio.App/Components/Pages/TextBanners.razor) | Page at /text. Uses IStudioService, IOverlayInfo, IObsStudio, ILiveSceneInfo, TimeProvider. |
| [TextBanners.razor.css](../../src/StreamStudio.App/Components/Pages/TextBanners.razor.css) | Scoped styles for TextBanners.razor. |
| [Timers.razor](../../src/StreamStudio.App/Components/Pages/Timers.razor) | Page at /timers. Uses IStudioService, IStudioEvents, IOverlayInfo, IRelayEngine, IMediaLibrary, TimeProvider. |
| [Timers.razor.css](../../src/StreamStudio.App/Components/Pages/Timers.razor.css) | Scoped styles for Timers.razor. |
| [TwitchConnect.razor](../../src/StreamStudio.App/Components/Pages/TwitchConnect.razor) | Page at /twitch. Connect Twitch (0.11.0): sign in with a code she approves in her browser, through Stream Studio's own Twitch app. Under Advanced she can register an app of her own and paste its Client ID instead (the steps walk her through it). Uses ITwitchAccount, ITwitchAlerts, IStudioStateProvider, IShellService, IClipboardService, IDialogService, NavigationManager, ILogger&lt;TwitchConnect&gt;. |
| [TwitchConnect.razor.css](../../src/StreamStudio.App/Components/Pages/TwitchConnect.razor.css) | Scoped styles for TwitchConnect.razor. |
| [Welcome.razor](../../src/StreamStudio.App/Components/Pages/Welcome.razor) | Page at /welcome. Uses ISettingsService, ISecretStore, IToolsManager, IFilePickerService, IRelayEngine, IObsController, IOverlayInfo, IShellService, NavigationManager, TimeProvider, ILogger&lt;Welcome&gt;. |
| [Welcome.razor.css](../../src/StreamStudio.App/Components/Pages/Welcome.razor.css) | Scoped styles for Welcome.razor. |
| [YouTubeConnect.razor](../../src/StreamStudio.App/Components/Pages/YouTubeConnect.razor) | Page at /youtube. Uses IYouTubeAccount, IOverlayInfo, IShellService, IChatFeed. |

## src/StreamStudio.App/Components/Platforms

| File | How to read it |
|---|---|
| [NavViewerCount.razor](../../src/StreamStudio.App/Components/Platforms/NavViewerCount.razor) | Blazor component or shared Razor directives. Her viewer count under her live status in the menu (0.11.0), so she sees it on every page while she's live: only the number or "Starting…". Nothing when she isn't live or nothing's connected. Only in the app: never on stream. Uses IEnumerable&lt;IChannelPlatform&gt;. |
| [NavViewerCount.razor.css](../../src/StreamStudio.App/Components/Platforms/NavViewerCount.razor.css) | Scoped styles for NavViewerCount.razor. |
| [StreamTitleBox.razor](../../src/StreamStudio.App/Components/Platforms/StreamTitleBox.razor) | Blazor component or shared Razor directives. One platform's stream title (0.11.0): what it is now, a box to change it, and Update title. It works whether she's live or not. What she types is never replaced by a reload she didn't ask for. Plain text only: Core trims it and drops control characters before anything is sent. Uses ILogger&lt;StreamTitleBox&gt;. |
| [StreamTitleBox.razor.css](../../src/StreamStudio.App/Components/Platforms/StreamTitleBox.razor.css) | Scoped styles for StreamTitleBox.razor. |
| [StreamTitleCard.razor](../../src/StreamStudio.App/Components/Platforms/StreamTitleCard.razor) | Blazor component or shared Razor directives. "Stream title" on Go Live: her title on each platform Stream Studio can change it on, and one short line for each platform she has turned on that it can't. Another platform is another IChannelPlatform: this card doesn't change. Uses IEnumerable&lt;IChannelPlatform&gt;, ISettingsService. |
| [ViewerCountLine.razor](../../src/StreamStudio.App/Components/Platforms/ViewerCountLine.razor) | Blazor component or shared Razor directives. Her viewer count on each platform while she's live (0.11.0), next to her live status on Go Live, or a small link to connect the platform. Only in the app: never on stream. It isn't announced on every change (the hero around it is). Uses IEnumerable&lt;IChannelPlatform&gt;, ISettingsService. |
| [ViewerCountLine.razor.css](../../src/StreamStudio.App/Components/Platforms/ViewerCountLine.razor.css) | Scoped styles for ViewerCountLine.razor. |

## src/StreamStudio.App/Components/Recording

| File | How to read it |
|---|---|
| [OfflineRecordingCard.razor](../../src/StreamStudio.App/Components/Recording/OfflineRecordingCard.razor) | Blazor component or shared Razor directives. Uses IOfflineRecording, IObsController, IObsAudio, IRelayEngine, ISettingsService, IToolsManager. |
| [OfflineRecordingCard.razor.css](../../src/StreamStudio.App/Components/Recording/OfflineRecordingCard.razor.css) | Scoped styles for OfflineRecordingCard.razor. |

## src/StreamStudio.App/Components/Shared

| File | How to read it |
|---|---|
| [ActionButton.razor](../../src/StreamStudio.App/Components/Shared/ActionButton.razor) | Blazor component or shared Razor directives. A button for something that takes a moment: it shows a spinner while it works, ignores a second click until it is done, and names its shortcut in the tooltip. |
| [AppUpdateSettings.razor](../../src/StreamStudio.App/Components/Shared/AppUpdateSettings.razor) | Blazor component or shared Razor directives. Uses ISettingsService, IAppUpdateService. |
| [AppUpdateSettings.razor.css](../../src/StreamStudio.App/Components/Shared/AppUpdateSettings.razor.css) | Scoped styles for AppUpdateSettings.razor. |
| [ChipKind.cs](../../src/StreamStudio.App/Components/Shared/ChipKind.cs) | Declares ChipKind. |
| [CloseChoiceHost.razor](../../src/StreamStudio.App/Components/Shared/CloseChoiceHost.razor) | Blazor component or shared Razor directives. What the window's X does: asked once after the update (quit, or keep running in the tray), and every time while live. Rendered once, in MainLayout; MainWindow asks through CloseQuestions. Uses CloseQuestions, ISettingsService, IUiInterop, ILogger&lt;CloseChoiceHost&gt;. |
| [CopyField.razor](../../src/StreamStudio.App/Components/Shared/CopyField.razor) | Blazor component or shared Razor directives. A read-only value with a Copy button (e.g. the OBS server and stream key). Secret values are hidden until "Show" is pressed, and are never written to the page while hidden. Uses IClipboardService. |
| [DropZone.razor](../../src/StreamStudio.App/Components/Shared/DropZone.razor) | Blazor component or shared Razor directives. Drag-and-drop target plus a Browse button. Files dropped anywhere inside arrive through the WPF shell (data-drop-zone → IFileDropService) as real file paths, so validation happens in C#. Uses IFileDropService, IFilePickerService, ISoundRecorder, IRecordingLibrary, IUiInterop, IToastService, ILogger&lt;DropZone&gt;. |
| [EditVideoOptions.razor](../../src/StreamStudio.App/Components/Shared/EditVideoOptions.razor) | Blazor component or shared Razor directives. Uses ICommentaryEditPlanner, IReelForgeEditor, ILogger&lt;EditVideoOptions&gt;. |
| [EditVideoOptions.razor.css](../../src/StreamStudio.App/Components/Shared/EditVideoOptions.razor.css) | Scoped styles for EditVideoOptions.razor. |
| [EmptyState.razor](../../src/StreamStudio.App/Components/Shared/EmptyState.razor) | Blazor component or shared Razor directives. Friendly "nothing here yet" panel with one clear next step. |
| [EnumSelect.razor](../../src/StreamStudio.App/Components/Shared/EnumSelect.razor) | Blazor component or shared Razor directives. A drop-down listing every member of an enum. Picking one reports it through ValueChanged. |
| [GlomerulusMark.razor](../../src/StreamStudio.App/Components/Shared/GlomerulusMark.razor) | Blazor component or shared Razor directives. The Glomerulus's mark: blood comes in at the top left, the capillary tuft filters it inside Bowman's capsule, and one gold drop of TRUTH leaves through the tubule. Decorative, so screen readers skip it; the parent sets its size. |
| [HelpTip.razor](../../src/StreamStudio.App/Components/Shared/HelpTip.razor) | Blazor component or shared Razor directives. A round "?" button that explains something in plain words. The tip shows on hover and on keyboard focus. |
| [HistoryButtons.razor](../../src/StreamStudio.App/Components/Shared/HistoryButtons.razor) | Blazor component or shared Razor directives. Undo and Redo at the top of every page. They share one history with Ctrl+Z / Ctrl+Y and are disabled while a change is being made or when there's nothing to take back. A greyed next change says why in its tooltip. Uses IUndoHistory, ChangeFeedback, TimeProvider. |
| [HotkeyRecorder.razor](../../src/StreamStudio.App/Components/Shared/HotkeyRecorder.razor) | Blazor component or shared Razor directives. Records a global shortcut. BindingId must match HotkeyBindingMapper ids ("sound:{id}", "sticker:{id}", "sticker-group:{id}", "text:{id}", "screen:{id}", "app:stop-all-sounds", "app:clear-screen", "app:mute-mic", "app:go-live", "app:stop-streaming", "app:chat-window",... Uses IHotkeyService. |
| [ItemMenu.razor](../../src/StreamStudio.App/Components/Shared/ItemMenu.razor) | Blazor component or shared Razor directives. The menu every list item shares: Rename, Duplicate, Delete, Move up and Move down, each only where it makes sense. Uses IJSRuntime. |
| [OverlayStatus.razor](../../src/StreamStudio.App/Components/Shared/OverlayStatus.razor) | Blazor component or shared Razor directives. "Overlay in OBS: connected / not connected", with a link to the OBS setup page while it's not connected. Put it in a tool page's PageHeader Actions so every page shows the same thing. Uses IOverlayInfo. |
| [PageHeader.razor](../../src/StreamStudio.App/Components/Shared/PageHeader.razor) | Blazor component or shared Razor directives. The top of every page: one h1 (FocusOnNavigate moves focus to it), a short plain-language description and optional actions on the right. |
| [PopoverMenu.razor](../../src/StreamStudio.App/Components/Shared/PopoverMenu.razor) | Blazor component or shared Razor directives. A small menu that opens where she right-clicked or under a button. It uses the browser's popover, so it sits above everything, closes on Esc or a click elsewhere, and gives focus back where it was. popover-menu.js places it and moves focus with the arrow keys. Uses IJSRuntime. |
| [PopoverMenu.razor.css](../../src/StreamStudio.App/Components/Shared/PopoverMenu.razor.css) | Scoped styles for PopoverMenu.razor. |
| [RecordingsPicker.razor](../../src/StreamStudio.App/Components/Shared/RecordingsPicker.razor) | Blazor component or shared Razor directives. My recordings: every sound recorded in Stream Studio, in one list that the Record button on every page can use. DropZone shows this only while it's open. A recording can be played, renamed, deleted or used; a zone that takes several sounds can use several at once. Uses IRecordingLibrary, RecordingLibraryChanges, IRecordingPlayer, ISoundboardImporter, IUiInterop, ILogger&lt;RecordingsPicker&gt;. |
| [RecordingsPicker.razor.css](../../src/StreamStudio.App/Components/Shared/RecordingsPicker.razor.css) | Scoped styles for RecordingsPicker.razor. |
| [SecretField.razor](../../src/StreamStudio.App/Components/Shared/SecretField.razor) | Blazor component or shared Razor directives. An input for a secret (stream key, password). Hidden by default, with Show/Hide and Paste buttons. ValueChanged fires on every edit and on Paste; the page decides when to save. Uses IClipboardService. |
| [SoundSelection.cs](../../src/StreamStudio.App/Components/Shared/SoundSelection.cs) | Soundboard options use button IDs; media IDs are kept only for legacy or imported choices. Declares SoundSelection, SoundChoice. |
| [SoundTagFilter.razor](../../src/StreamStudio.App/Components/Shared/SoundTagFilter.razor) | Blazor component or shared Razor directives. Uses IStudioService, IJSRuntime. |
| [SoundTagFilter.razor.css](../../src/StreamStudio.App/Components/Shared/SoundTagFilter.razor.css) | Scoped styles for SoundTagFilter.razor. |
| [SoundTrimEditor.razor](../../src/StreamStudio.App/Components/Shared/SoundTrimEditor.razor) | Blazor component or shared Razor directives. Uses IJSRuntime, ILogger&lt;SoundTrimEditor&gt;. |
| [SoundTrimEditor.razor.css](../../src/StreamStudio.App/Components/Shared/SoundTrimEditor.razor.css) | Scoped styles for SoundTrimEditor.razor. |
| [StatusChip.razor](../../src/StreamStudio.App/Components/Shared/StatusChip.razor) | Blazor component or shared Razor directives. A small coloured status label ("Live", "Retrying", "Ready", ...). Colour is never the only signal: the text always says the state too. |
| [UndoHost.razor](../../src/StreamStudio.App/Components/Shared/UndoHost.razor) | Blazor component or shared Razor directives. The undo bar (bottom centre). Rendered once, in MainLayout. Ctrl+Z undoes the newest change anywhere (the one global history); Ctrl+Y or Ctrl+Shift+Z redoes it. Uses ChangeFeedback, IUiInterop. |
| [VideoEngineChoice.razor](../../src/StreamStudio.App/Components/Shared/VideoEngineChoice.razor) | Blazor component or shared Razor directives. What makes the picture and sound: Stream Studio's built-in video engine or her own OBS. A radio group of two cards; the parent decides what a choice does, and may ask first or say no. |
| [VideoEngineChoice.razor.css](../../src/StreamStudio.App/Components/Shared/VideoEngineChoice.razor.css) | Scoped styles for VideoEngineChoice.razor. |

## src/StreamStudio.App/Components/Studio

| File | How to read it |
|---|---|
| [AddSourceDialog.razor](../../src/StreamStudio.App/Components/Studio/AddSourceDialog.razor) | Blazor component or shared Razor directives. "Add a source": pick what to add, then set it up in plain words. Cameras, screens, windows and microphones come from OBS's own lists, and nothing shows to viewers until it's in place. Uses IFilePickerService, IToastService. |
| [AddSourceDialog.razor.css](../../src/StreamStudio.App/Components/Studio/AddSourceDialog.razor.css) | Scoped styles for AddSourceDialog.razor. |
| [ArrangeLayer.razor](../../src/StreamStudio.App/Components/Studio/ArrangeLayer.razor) | Blazor component or shared Razor directives. Move, resize and crop things on the live picture, drawn over LivePicture's frame in canvas pixels (the frame always has the picture's shape). Uses IObsStudio, IJSRuntime, ILayoutHistory, ITikTokLayout, IToastService. |
| [ArrangeLayer.razor.css](../../src/StreamStudio.App/Components/Studio/ArrangeLayer.razor.css) | Scoped styles for ArrangeLayer.razor. Covers LivePicture's frame exactly; positions are percentages of the picture. |
| [ArrangeTools.razor](../../src/StreamStudio.App/Components/Studio/ArrangeTools.razor) | Blazor component or shared Razor directives. The panel beside the picture while arranging. It works on whatever is selected on the picture or under "What's in this scene": quick layouts and "My layouts", lining things up, turning and flipping, front to back, how a picture fills its box, exact numbers and crop. Uses ILayoutLibrary, ISettingsService. |
| [ArrangeTools.razor.css](../../src/StreamStudio.App/Components/Studio/ArrangeTools.razor.css) | Scoped styles for ArrangeTools.razor. The arrange panel. One look for every button so it stays calm: quiet panel colors, an accent ring for what's on. |
| [AudioMixer.razor](../../src/StreamStudio.App/Components/Studio/AudioMixer.razor) | Blazor component or shared Razor directives. The sound mixer: a live level bar, volume, mute and "hear it in my headphones" for every sound source, plus one-click mic clean-up. On Go Live (Compact) it shows only what viewers hear, with mute and levels. Uses IObsAudio, ISettingsService, EngineChanges. |
| [AudioMixer.razor.css](../../src/StreamStudio.App/Components/Studio/AudioMixer.razor.css) | Scoped styles for AudioMixer.razor. |
| [CameraSettingsFields.razor](../../src/StreamStudio.App/Components/Studio/CameraSettingsFields.razor) | Blazor component or shared Razor directives. The camera settings that Add a source and Source settings show alike: Buffering, "Keep running when hidden" and "Flip upside down", and the advanced colour. Each dialog lays them out its own way, so it says which ones go here. |
| [CameraSettingsFields.razor.css](../../src/StreamStudio.App/Components/Studio/CameraSettingsFields.razor.css) | Scoped styles for CameraSettingsFields.razor. A short list (like Buffering) lines up with the left column of the pair above it. |
| [ChatList.razor](../../src/StreamStudio.App/Components/Studio/ChatList.razor) | Blazor component or shared Razor directives. The chat messages, oldest at the top and newest at the bottom, each with its platform's logo (the platform's name is the logo's label). It follows new messages; when she scrolls up to read, it holds still and offers a button back to the newest ones. Uses IJSRuntime, IChatFeed. |
| [ChatList.razor.css](../../src/StreamStudio.App/Components/Studio/ChatList.razor.css) | Scoped styles for ChatList.razor. |
| [ChatMessageRow.razor](../../src/StreamStudio.App/Components/Studio/ChatMessageRow.razor) | Blazor component or shared Razor directives. One message in the chat list. It's drawn again only when its message or the badge setting changes, so a new message doesn't redraw all the others (the list asks every row each time it's drawn). |
| [ChatMessageRow.razor.css](../../src/StreamStudio.App/Components/Studio/ChatMessageRow.razor.css) | Scoped styles for ChatMessageRow.razor. |
| [ChatPanel.razor](../../src/StreamStudio.App/Components/Studio/ChatPanel.razor) | Blazor component or shared Razor directives. Chat on the Studio page: the chat of every platform Stream Studio reads, in one list, each message with its platform's logo, so she can read it while she's live without leaving the Studio. It's only for her: what viewers see is set on the Chat page. Uses IChatFeed, IChatWindow, IChatWindowOnStream, IStudioService, ISettingsService, NavigationManager, TimeProvider. |
| [ChatPanel.razor.css](../../src/StreamStudio.App/Components/Studio/ChatPanel.razor.css) | Scoped styles for ChatPanel.razor. |
| [DeviceSelect.razor](../../src/StreamStudio.App/Components/Studio/DeviceSelect.razor) | Blazor component or shared Razor directives. A list from OBS (cameras, screens, windows, microphones) with "Look again" for things plugged in or opened later. |
| [DeviceSelect.razor.css](../../src/StreamStudio.App/Components/Studio/DeviceSelect.razor.css) | Scoped styles for DeviceSelect.razor. |
| [EffectsDialog.razor](../../src/StreamStudio.App/Components/Studio/EffectsDialog.razor) | Blazor component or shared Razor directives. Uses IObsStudio, IObsAudio, EngineChanges. |
| [EffectsDialog.razor.css](../../src/StreamStudio.App/Components/Studio/EffectsDialog.razor.css) | Scoped styles for EffectsDialog.razor. |
| [FaceLookEditor.razor](../../src/StreamStudio.App/Components/Studio/FaceLookEditor.razor) | Blazor component or shared Razor directives. The editor for one "Makeup and touch-up" effect. Every control is drawn from FaceLookSchema, so each setting the video engine knows has one here. A change goes to the engine as it's made and the picture on the left shows it. Uses IObsPreview, IFilePickerService, FaceLookEditorModelFactory. |
| [FaceLookEditor.razor.css](../../src/StreamStudio.App/Components/Studio/FaceLookEditor.razor.css) | Scoped styles for FaceLookEditor.razor. Two columns when there's room, so the picture stays in view on the left while she works on the right. Otherwise one. |
| [GenericPropertiesForm.razor](../../src/StreamStudio.App/Components/Studio/GenericPropertiesForm.razor) | Blazor component or shared Razor directives. |
| [GenericPropertiesForm.razor.css](../../src/StreamStudio.App/Components/Studio/GenericPropertiesForm.razor.css) | Scoped styles for GenericPropertiesForm.razor. |
| [HeadphonesPicker.razor](../../src/StreamStudio.App/Components/Studio/HeadphonesPicker.razor) | Blazor component or shared Razor directives. Built-in engine: which headphones "Hear it in my headphones" plays through (OBS's monitoring device). With her own OBS, OBS's Settings pick it. |
| [HeadphonesPicker.razor.css](../../src/StreamStudio.App/Components/Studio/HeadphonesPicker.razor.css) | Scoped styles for HeadphonesPicker.razor. |
| [LevelMeter.razor](../../src/StreamStudio.App/Components/Studio/LevelMeter.razor) | Blazor component or shared Razor directives. A live sound level bar for one source. It redraws only itself (at most about 12 times a second), never the mixer around it. When the source is muted it shows, in grey, the sound it's picking up that viewers don't hear. Uses IObsAudio. |
| [LevelMeter.razor.css](../../src/StreamStudio.App/Components/Studio/LevelMeter.razor.css) | Scoped styles for LevelMeter.razor. Green up to -20 dB, yellow to -9 dB, red above: the same zones as OBS's mixer, on a -60 to 0 dB scale. |
| [LivePicture.razor](../../src/StreamStudio.App/Components/Studio/LivePicture.razor) | Blazor component or shared Razor directives. "What viewers see": OBS's live picture with an honest LIVE badge. When another scene is being edited it says clearly that viewers don't see it yet. ChildContent is drawn on top of the picture (the arrange layer). Uses IObsPreview, IObsStudio, IRelayEngine, IEnginePreview, ISettingsService. |
| [LivePicture.razor.css](../../src/StreamStudio.App/Components/Studio/LivePicture.razor.css) | Scoped styles for LivePicture.razor. |
| [LivePictureCanvas.razor](../../src/StreamStudio.App/Components/Studio/LivePictureCanvas.razor) | Blazor component or shared Razor directives. The built-in engine's own live picture, about 30 a second. The page draws it on this canvas straight from memory the engine shares (wwwroot/js/engine-preview.js), so Blazor never redraws anything per picture. The placeholder underneath shows until the first picture arrives. Uses IEnginePreview, IJSRuntime. |
| [LivePictureCanvas.razor.css](../../src/StreamStudio.App/Components/Studio/LivePictureCanvas.razor.css) | Scoped styles for LivePictureCanvas.razor. |
| [LivePictureImage.razor](../../src/StreamStudio.App/Components/Studio/LivePictureImage.razor) | Blazor component or shared Razor directives. The picture itself, in its own component so a new frame (2 to 5 times a second) only redraws the image, never the editor or buttons drawn on top of it. |
| [LivePictureImage.razor.css](../../src/StreamStudio.App/Components/Studio/LivePictureImage.razor.css) | Scoped styles for LivePictureImage.razor. |
| [MoreSettingsPanel.razor](../../src/StreamStudio.App/Components/Studio/MoreSettingsPanel.razor) | Blazor component or shared Razor directives. Uses IObsStudio, EngineChanges. |
| [MoreSettingsPanel.razor.css](../../src/StreamStudio.App/Components/Studio/MoreSettingsPanel.razor.css) | Scoped styles for MoreSettingsPanel.razor. |
| [NameDialog.razor](../../src/StreamStudio.App/Components/Studio/NameDialog.razor) | Blazor component or shared Razor directives. Asks for a name (a new scene, a copy, a new name). Says straight away when OBS already has that name. |
| [NameDialog.razor.css](../../src/StreamStudio.App/Components/Studio/NameDialog.razor.css) | Scoped styles for NameDialog.razor. |
| [ObsBackgroundCard.razor](../../src/StreamStudio.App/Components/Studio/ObsBackgroundCard.razor) | Blazor component or shared Razor directives. "OBS in the background": whether OBS is open, with Start, Show and Restart buttons. OBS is never forced to close: Restart asks it to close the normal way, and refuses while it streams or records. Uses IObsProcess, ISettingsService, IFilePickerService, IDialogService. |
| [ObsBackgroundCard.razor.css](../../src/StreamStudio.App/Components/Studio/ObsBackgroundCard.razor.css) | Scoped styles for ObsBackgroundCard.razor. |
| [ObsPictureBackdrop.razor](../../src/StreamStudio.App/Components/Studio/ObsPictureBackdrop.razor) | Blazor component or shared Razor directives. The live OBS picture behind an overlay editor or preview, so stickers, goals, timers and text can be placed exactly where they look right on stream. It's a little dimmed so the items being edited stand out (the overlay is part of OBS's picture too). Uses IObsPreview, IObsStudio, IEnginePreview, ISettingsService. |
| [ObsPictureBackdrop.razor.css](../../src/StreamStudio.App/Components/Studio/ObsPictureBackdrop.razor.css) | Scoped styles for ObsPictureBackdrop.razor. |
| [ObsPictureToggle.razor](../../src/StreamStudio.App/Components/Studio/ObsPictureToggle.razor) | Blazor component or shared Razor directives. The on/off switch for the live OBS picture behind the overlay editors. Only shown while OBS is connected. Uses IObsStudio, ISettingsService. |
| [ObsStatusBanner.razor](../../src/StreamStudio.App/Components/Studio/ObsStatusBanner.razor) | Blazor component or shared Razor directives. The friendly box at the top of Studio and Go Live when OBS isn't ready: closed, connecting, missing its password... with the one button that fixes it. Shows nothing once OBS is connected. Uses IObsProcess, IObsController, ISettingsService, IEngineSupervisor, IToolsManager, NavigationManager. |
| [ObsStatusBanner.razor.css](../../src/StreamStudio.App/Components/Studio/ObsStatusBanner.razor.css) | Scoped styles for ObsStatusBanner.razor. |
| [PicturePicker.razor](../../src/StreamStudio.App/Components/Studio/PicturePicker.razor) | Blazor component or shared Razor directives. Pick a picture: one from Stream Studio's media (your stickers) or a file on the PC. Uses IStudioStateProvider, IMediaLibrary, IFilePickerService. |
| [PicturePicker.razor.css](../../src/StreamStudio.App/Components/Studio/PicturePicker.razor.css) | Scoped styles for PicturePicker.razor. |
| [PropertyEdit.cs](../../src/StreamStudio.App/Components/Studio/PropertyEdit.cs) | One change to a setting, reported by PropertyFieldRenderer to the form that owns the values. Declares PropertyEdit. |
| [PropertyFieldRenderer.razor](../../src/StreamStudio.App/Components/Studio/PropertyFieldRenderer.razor) | Blazor component or shared Razor directives. |
| [QualityPanel.razor](../../src/StreamStudio.App/Components/Studio/QualityPanel.razor) | Blazor component or shared Razor directives. Stream quality: what OBS sends, in plain words, and one-click presets (always constant bitrate with a keyframe every 2 seconds). Uses IObsQuality, IObsController, IRelayEngine, IObsProcess, ISettingsService, IDialogService. |
| [QualityPanel.razor.css](../../src/StreamStudio.App/Components/Studio/QualityPanel.razor.css) | Scoped styles for QualityPanel.razor. |
| [QuickMakeupCard.razor](../../src/StreamStudio.App/Components/Studio/QuickMakeupCard.razor) | Blazor component or shared Razor directives. The makeup switch on Go Live and Record: one small row for each camera in the picture right now, so makeup and touch-up can be switched on or off without leaving the page. "Adjust…" opens every setting. Uses IObsStudio. |
| [QuickMakeupCard.razor.css](../../src/StreamStudio.App/Components/Studio/QuickMakeupCard.razor.css) | Scoped styles for QuickMakeupCard.razor. |
| [SceneItems.razor](../../src/StreamStudio.App/Components/Studio/SceneItems.razor) | Blazor component or shared Razor directives. "What's in this scene": everything in the scene being changed, front first. Each row can be shown or hidden and locked; the selected row can be moved, renamed, set up or removed (with Undo). New things are added here. Uses IObsStudio, IObsAudio, IDialogService, EngineChanges, ILayoutHistory. |
| [SceneItems.razor.css](../../src/StreamStudio.App/Components/Studio/SceneItems.razor.css) | Scoped styles for SceneItems.razor. |
| [SceneSwitcher.razor](../../src/StreamStudio.App/Components/Studio/SceneSwitcher.razor) | Blazor component or shared Razor directives. Scene tiles control output; the separate Edit button prepares a scene without changing output. Uses IObsStudio, IObsPreview, IRelayEngine, IDialogService, EngineChanges, ISettingsService, IStudioService, ISceneImportBringOver, NavigationManager. |
| [SceneSwitcher.razor.css](../../src/StreamStudio.App/Components/Studio/SceneSwitcher.razor.css) | Scoped styles for SceneSwitcher.razor. |
| [SourceSettingsDialog.razor](../../src/StreamStudio.App/Components/Studio/SourceSettingsDialog.razor) | Blazor component or shared Razor directives. A source's settings in plain words: which camera, screen, window or microphone, a picture, a video, some text or a web page. Only what was changed is sent to OBS (anything set in OBS itself stays) and it can be undone. Uses IFilePickerService. |
| [SourceSettingsDialog.razor.css](../../src/StreamStudio.App/Components/Studio/SourceSettingsDialog.razor.css) | Scoped styles for SourceSettingsDialog.razor. |
| [StickerTriggerPicker.razor](../../src/StreamStudio.App/Components/Studio/StickerTriggerPicker.razor) | Blazor component or shared Razor directives. Choose which stickers (or sticker group) an event shows, and how long they stay. Used by sounds, alerts, rewards, goals and timers. Uses IStudioService. |
| [StudioDialog.razor](../../src/StreamStudio.App/Components/Studio/StudioDialog.razor) | Blazor component or shared Razor directives. A plain pop-up window for the Studio: a title, a body that scrolls on small screens and buttons that always stay visible. Escape, the × and a click outside close it, except while it's busy. |
| [StudioDialog.razor.css](../../src/StreamStudio.App/Components/Studio/StudioDialog.razor.css) | Scoped styles for StudioDialog.razor. |
| [StudioUi.cs](../../src/StreamStudio.App/Components/Studio/StudioUi.cs) | Small view helpers shared by the Studio components. Declares StudioUi, PicturePick. |
| [TextStyleFields.razor](../../src/StreamStudio.App/Components/Studio/TextStyleFields.razor) | Blazor component or shared Razor directives. How on-screen text looks: the words, font, size, colour and an outline, with a small preview. |
| [TextStyleFields.razor.css](../../src/StreamStudio.App/Components/Studio/TextStyleFields.razor.css) | Scoped styles for TextStyleFields.razor. |
| [TwitchFixCard.razor](../../src/StreamStudio.App/Components/Studio/TwitchFixCard.razor) | Blazor component or shared Razor directives. "Fix the OBS sign-in popup": only shown when OBS's profile still holds an old Twitch sign-in, which makes OBS say "Authentication Failure … error: 400" every time it starts. Uses IDialogService. |
| [TwitchFixCard.razor.css](../../src/StreamStudio.App/Components/Studio/TwitchFixCard.razor.css) | Scoped styles for TwitchFixCard.razor. |
| [WhatsNewNotice.razor](../../src/StreamStudio.App/Components/Studio/WhatsNewNotice.razor) | Blazor component or shared Razor directives. The one-time note after upgrading from 0.1: Studio is new, and OBS now opens in the background. Uses ISettingsService, NavigationManager, IToastService. |
| [WhatsNewNotice.razor.css](../../src/StreamStudio.App/Components/Studio/WhatsNewNotice.razor.css) | Scoped styles for WhatsNewNotice.razor. |

## src/StreamStudio.App/Components/Tools

| File | How to read it |
|---|---|
| [StageEditor.razor](../../src/StreamStudio.App/Components/Tools/StageEditor.razor) | Blazor component or shared Razor directives. Uses ISettingsService, IStudioService, IJSRuntime. |
| [StageEditor.razor.css](../../src/StreamStudio.App/Components/Tools/StageEditor.razor.css) | Scoped styles for StageEditor.razor. |
| [_Imports.razor](../../src/StreamStudio.App/Components/Tools/_Imports.razor) | Blazor component or shared Razor directives. |

## src/StreamStudio.App/Components/Widgets

| File | How to read it |
|---|---|
| [ChipEditor.razor](../../src/StreamStudio.App/Components/Widgets/ChipEditor.razor) | Blazor component or shared Razor directives. |
| [ChipEditor.razor.css](../../src/StreamStudio.App/Components/Widgets/ChipEditor.razor.css) | Scoped styles for ChipEditor.razor. |
| [OverlayHint.razor](../../src/StreamStudio.App/Components/Widgets/OverlayHint.razor) | Blazor component or shared Razor directives. |
| [OverlayHint.razor.css](../../src/StreamStudio.App/Components/Widgets/OverlayHint.razor.css) | Scoped styles for OverlayHint.razor. |
| [PositionButtons.razor](../../src/StreamStudio.App/Components/Widgets/PositionButtons.razor) | Blazor component or shared Razor directives. |
| [PositionButtons.razor.css](../../src/StreamStudio.App/Components/Widgets/PositionButtons.razor.css) | Scoped styles for PositionButtons.razor. |
| [SocialAccountsCard.razor](../../src/StreamStudio.App/Components/Widgets/SocialAccountsCard.razor) | Blazor component or shared Razor directives. The viewer's social media accounts, kept once and picked by any social media bar. They are typed in (a name or an address); Stream Studio never signs in to these sites. Uses IStudioService, ITwitchAccount. |
| [SocialAccountsCard.razor.css](../../src/StreamStudio.App/Components/Widgets/SocialAccountsCard.razor.css) | Scoped styles for SocialAccountsCard.razor. |

## src/StreamStudio.App/Hosting

| File | How to read it |
|---|---|
| [AppHost.cs](../../src/StreamStudio.App/Hosting/AppHost.cs) | One process, one DI container: a slim ASP.NET Core host runs the local overlay server (Kestrel on 127.0.0.1) and the WPF window's BlazorWebView resolves its services from the same provider. Declares AppHost. |
| [KickCallback.cs](../../src/StreamStudio.App/Hosting/KickCallback.cs) | Declares KickCallback. Methods to explore: MapKickCallback. |
| [ShellRegistration.cs](../../src/StreamStudio.App/Hosting/ShellRegistration.cs) | Declares ShellRegistration. Methods to explore: AddStreamStudioShell. |
| [YouTubeCallback.cs](../../src/StreamStudio.App/Hosting/YouTubeCallback.cs) | Declares YouTubeCallback. Methods to explore: MapYouTubeCallback. |

## src/StreamStudio.App/Recording

| File | How to read it |
|---|---|
| [FakeAudioDevices.cs](../../src/StreamStudio.App/Recording/FakeAudioDevices.cs) | Made-up microphones and speakers that play steady tones, for end-to-end tests and screenshots of a test copy of the app. The test copy never opens her real devices; these stand in for them. Declares FakeAudioDevices. |
| [LevelMeter.cs](../../src/StreamStudio.App/Recording/LevelMeter.cs) | How loud a source is right now, as a bar. It is for the eyes only: a screen reader isn't told about it, because a number changing twenty times a second is noise, not help. Declares LevelMeter. |
| [NAudioAudioDevices.cs](../../src/StreamStudio.App/Recording/NAudioAudioDevices.cs) | The microphones and the speakers or headphones Windows has, and listening to them through Windows' audio system (WASAPI, with NAudio). A microphone is listened to as it is. Speakers are listened to by "loopback": it hears what the PC plays to them, without a microphone. Declares NAudioAudioDevices. |
| [RecorderAutomation.cs](../../src/StreamStudio.App/Recording/RecorderAutomation.cs) | Declares RecorderAutomation. Methods to explore: Announce. |
| [RecorderSourceRow.xaml](../../src/StreamStudio.App/Recording/RecorderSourceRow.xaml) | WPF UserControl for RecorderSourceRow; defines native resources or visual structure. |
| [RecorderSourceRow.xaml.cs](../../src/StreamStudio.App/Recording/RecorderSourceRow.xaml.cs) | One thing the recorder can listen to: whether it's on, which device, how loud it is, and what's wrong with it. Declares RecorderSourceRow. |
| [RecorderStyles.xaml](../../src/StreamStudio.App/Recording/RecorderStyles.xaml) | WPF ResourceDictionary for RecorderStyles; defines native resources or visual structure. |
| [RecorderWindow.xaml](../../src/StreamStudio.App/Recording/RecorderWindow.xaml) | WPF Window for RecorderWindow; defines native resources or visual structure. |
| [RecorderWindow.xaml.cs](../../src/StreamStudio.App/Recording/RecorderWindow.xaml.cs) | The window that records a sound (0.13.0). The recorder session does all the work and knows what the window should show; this only draws RecorderSession.View and passes on what she presses. Declares RecorderWindow. |
| [ReelForgeEditor.cs](../../src/StreamStudio.App/Recording/ReelForgeEditor.cs) | Declares IReelForgeEditor, ReelForgeEditor. Methods to explore: OpenAsync, CloseAsync. |
| [ReelForgeSoundboardImport.cs](../../src/StreamStudio.App/Recording/ReelForgeSoundboardImport.cs) | The two local soundboard sources ReelForge knows about: Stream Studio's current board and Soundboard's portable backup. Desktop, web and mobile Soundboard builds all use the same backup format. Declares ReelForgeSoundboardSound, ReelForgeSoundboardBatch, ReelForgeSoundboardProblem, ReelForgeSoundboardImport. |
| [SilentRecordingOutput.cs](../../src/StreamStudio.App/Recording/SilentRecordingOutput.cs) | Plays nothing. A test copy of the app (the one that uses FakeAudioDevices) uses this instead of SoundPlayerOutput, so pressing Play in My recordings there never makes a sound. Declares SilentRecordingOutput. |
| [SoundPlayerOutput.cs](../../src/StreamStudio.App/Recording/SoundPlayerOutput.cs) | Plays a recording from My recordings out loud, the way the recorder window plays back a take: a Windows sound player on a copy of the sound held in memory, so there is no file to tidy up afterwards. Declares SoundPlayerOutput. |
| [SoundboardGroupNameWindow.xaml](../../src/StreamStudio.App/Recording/SoundboardGroupNameWindow.xaml) | WPF Window for SoundboardGroupNameWindow; defines native resources or visual structure. |
| [SoundboardGroupNameWindow.xaml.cs](../../src/StreamStudio.App/Recording/SoundboardGroupNameWindow.xaml.cs) | The small naming dialog used by the sound recorder and the pop-out soundboard. Declares SoundboardGroupNameWindow. |
| [VoiceClips.cs](../../src/StreamStudio.App/Recording/VoiceClips.cs) | Declares VoiceClipStatus, IVoiceClips, VoiceClips. Methods to explore: ExecuteAsync, OnChanged, ListenAsync. |
| [WaveformControl.cs](../../src/StreamStudio.App/Recording/WaveformControl.cs) | The picture of what was recorded: bars mirrored about the middle, with the part she trimmed away dimmed. It draws only what it is given, and only when that changes. Declares WaveformControl. |

## src/StreamStudio.App/Shell

| File | How to read it |
|---|---|
| [AppUpdateContracts.cs](../../src/StreamStudio.App/Shell/AppUpdateContracts.cs) | Declares AppUpdatePhase, AppUpdateState, IAppUpdateService, AppUpdatePackage, IAppUpdateClient. |
| [AppUpdateService.cs](../../src/StreamStudio.App/Shell/AppUpdateService.cs) | Declares AppUpdateService. Methods to explore: CheckNowAsync, CheckAutomaticallyAsync, CheckAsync. |
| [AppUpdateWorker.cs](../../src/StreamStudio.App/Shell/AppUpdateWorker.cs) | Declares AppUpdateWorker. Methods to explore: ExecuteAsync, CheckAutomaticallyWhenNotStreamingAsync, NextCheckInterval. |
| [BlazorPageGuard.cs](../../src/StreamStudio.App/Shell/BlazorPageGuard.cs) | What every window that shows the app's pages (the main window and the Magic Mirror) does to keep a page inside it: the page is sent a sandbox that leaves out new windows, an address leaves only through the link policy, and the control's own new-window handler is taken off. Declares BlazorPageGuard, PageProcessFailedException. |
| [CameraFrameBuffer.cs](../../src/StreamStudio.App/Shell/CameraFrameBuffer.cs) | The memory the engine draws the camera window's picture into (laid out like the main preview's, see PreviewBufferLayout), and the event it sets after each frame. Declares CameraFrameBuffer. |
| [CameraPopOutWindow.cs](../../src/StreamStudio.App/Shell/CameraPopOutWindow.cs) | The camera window: a plain window showing the picture the engine draws into a CameraFrameBuffer, for another app (TikTok LIVE Studio) to capture. It's on its own thread (CameraWindowHost), so a busy main window never makes its picture stutter. Declares CameraPopOutWindow. |
| [CameraWindowHost.cs](../../src/StreamStudio.App/Shell/CameraWindowHost.cs) | Shows and hides the camera window (CameraPopOutWindow) as CameraWindowController asks. The window has a thread of its own, started the first time it opens, so its picture keeps flowing however busy the main window is. Declares CameraWindowHost. |
| [CameraWindowNative.cs](../../src/StreamStudio.App/Shell/CameraWindowNative.cs) | The Windows calls behind the camera window (CameraPopOutWindow): a plain window of its own kind, with the engine's frames drawn straight onto it. Its kind (ClassName) never changes, so an app capturing it finds it again each time it opens; a WPF window's kind is new every time. Declares CameraWindowNative. |
| [ChatWindowNative.cs](../../src/StreamStudio.App/Shell/ChatWindowNative.cs) | The Windows calls behind the windows over a game (the chat window and the pop-out soundboard): they never take the keyboard from the game, they aren't in Alt+Tab or on the taskbar, and while the chat window is locked clicks go through it. Declares ActivationRefusals, ChatWindowNative. |
| [CloseMessageBox.cs](../../src/StreamStudio.App/Shell/CloseMessageBox.cs) | The plain Windows message that asks what the X should do when the window's own question can't. Declares CloseMessageBox. |
| [CrashReportHooks.cs](../../src/StreamStudio.App/Shell/CrashReportHooks.cs) | Where problems nobody caught end up: the window's, the background tasks' and the whole app's unhandled exceptions are logged and written as local problem reports. Also tells the reports what the PC and the settings look like. Declares CrashReportHooks. |
| [HotkeyCoordinator.cs](../../src/StreamStudio.App/Shell/HotkeyCoordinator.cs) | Registers the global shortcuts (Stream Deck "Hotkey" buttons press them too) and does what they say. Scene and source shortcuts only exist while the video engine or OBS is connected, and follow renames. The chat window's shortcut only exists while the window is open. Declares HotkeyCoordinator. |
| [MagicMirrorWindowHost.cs](../../src/StreamStudio.App/Shell/MagicMirrorWindowHost.cs) | Opens and closes the Magic Mirror window. Like ReelForge's editor it is its own window, owned by the main window and opened from the sidebar; unlike it, it shows the app's own makeup pages (MagicMirrorRoot) rather than a separate bundle. Declares MagicMirrorWindowHost, MagicMirrorWindow. |
| [NewsCaptureProtection.cs](../../src/StreamStudio.App/Shell/NewsCaptureProtection.cs) | Declares NewsCaptureProtection. Methods to explore: Acquire, NavigationStarting, SourceChanged. |
| [QuitCoordinator.cs](../../src/StreamStudio.App/Shell/QuitCoordinator.cs) | The work of closing Stream Studio, and of reopening the pop-out windows at the start: each step is best effort, logged, and timed, so one stuck step never holds up the others. App decides when it all happens. Declares QuitCoordinator. |
| [ReconcilingWindowHost.cs](../../src/StreamStudio.App/Shell/ReconcilingWindowHost.cs) | Shows and hides a pop-out window as its controller asks. Calls can come from any thread and return straight away; the window catches up on its own thread, always to the latest call, and calls that come while it's busy are caught up with in one go. Declares IHostedWindow, ReconcilingWindowHost. |
| [ShellContracts.cs](../../src/StreamStudio.App/Shell/ShellContracts.cs) | Declares FilesDroppedEventArgs, IFileDropService, IFilePickerService, IClipboardService, IShellService, IShellNavigationRegistry, IMainWindowController, FileDropService. Methods to explore: Raise. |
| [SingleInstanceSignals.cs](../../src/StreamStudio.App/Shell/SingleInstanceSignals.cs) | How copies of Stream Studio (for the same data folder) talk to each other: a new copy asks the open one to show its window and hears back when it did, sees when it's closing, and the installer asks it to quit. Declares SingleInstanceSignals, SingleInstanceHandoff. |
| [StartupRunKeyService.cs](../../src/StreamStudio.App/Shell/StartupRunKeyService.cs) | Declares StartupRunKeyService. Methods to explore: RemoveForUninstall, StartAsync, StopAsync. |
| [TrayIconService.cs](../../src/StreamStudio.App/Shell/TrayIconService.cs) | Declares TrayIconService. Methods to explore: StartAsync, StopAsync, ShowBalloon. |
| [UpdateRestartCommit.cs](../../src/StreamStudio.App/Shell/UpdateRestartCommit.cs) | Declares UpdateRestartApproval, UpdateRestartCommit, UpdateObsStreamCheck, UpdateObsStreamGuard. Methods to explore: Approve, Includes, TryScheduleAsync. |
| [User32.cs](../../src/StreamStudio.App/Shell/User32.cs) | The Windows calls Stream Studio's own windows share: where a window and the mouse are, moving and sizing a window without activating it, the screens and their scaling, and leaving a window out of screen captures. Nothing here touches any other program. Declares ScreenInfo, CaptureExclusion, User32. |
| [VelopackUpdateClient.cs](../../src/StreamStudio.App/Shell/VelopackUpdateClient.cs) | Declares VelopackUpdateClient. Methods to explore: CheckForUpdatesAsync, DownloadUpdatesAsync, ScheduleUpdateAndRestart. |
| [WebViewNewWindowTakeover.cs](../../src/StreamStudio.App/Shell/WebViewNewWindowTakeover.cs) | BlazorWebView subscribes its own handler to the browser's new-window event, and that handler hands whatever address is asked for to Windows without asking the link policy. Declares WebViewNewWindowTakeover. |
| [WebViewPreviewBridge.cs](../../src/StreamStudio.App/Shell/WebViewPreviewBridge.cs) | Creates the memory the built-in engine draws its live picture into, as a WebView2 shared buffer, so the page can draw it on a canvas without copies through .NET, the network or images. Declares WebViewPreviewBridge. |
| [WindowStallLog.cs](../../src/StreamStudio.App/Shell/WindowStallLog.cs) | Writes to the log when the window stops answering for five seconds or more (when Windows would call it "Not responding") and when it answers again, so a freeze can be matched with what Stream Studio was doing at the time. Declares WindowStallLog. |
| [WpfAppVisibility.cs](../../src/StreamStudio.App/Shell/WpfAppVisibility.cs) | Whether anyone can see Stream Studio's window. The live OBS picture, scene thumbnails and level meters stop asking OBS for anything while the window is minimized or hidden in the tray, so they never cost the stream anything. Declares WpfAppVisibility. |
| [WpfChatWindowHost.cs](../../src/StreamStudio.App/Shell/WpfChatWindowHost.cs) | Shows and hides the chat window over a game (GameChatWindow) as ChatWindowController asks, on the UI thread. Each time it opens, it gets its own view of the shared chat feed, which only listens: the controller holds the lease. Declares WpfChatWindowHost. |
| [WpfHotkeyService.cs](../../src/StreamStudio.App/Shell/WpfHotkeyService.cs) | Declares WpfHotkeyService. Methods to explore: InitializeAsync, SetBindingsAsync, Check. |
| [WpfRecorderWindowHost.cs](../../src/StreamStudio.App/Shell/WpfRecorderWindowHost.cs) | Shows the recorder window (RecorderWindow) for SoundRecorder. The recorder calls from any thread; the window is only ever touched on the UI thread. Declares WpfRecorderWindowHost. |
| [WpfShellServices.cs](../../src/StreamStudio.App/Shell/WpfShellServices.cs) | Declares WpfFilePickerService, WpfClipboardService, ShellService. Methods to explore: PickFilesAsync, PickSaveFileAsync, NormalizeFilter. |
| [WpfSoundboardWindowHost.cs](../../src/StreamStudio.App/Shell/WpfSoundboardWindowHost.cs) | Shows and hides the pop-out soundboard (GameSoundboardWindow) as SoundboardWindowController asks, on the UI thread. Each time it opens, it gets its own SoundboardWindowModel, which stops listening when it closes. Declares WpfSoundboardWindowHost. |

## src/StreamStudio.App/Shell/Windows

| File | How to read it |
|---|---|
| [GameChatWindow.xaml](../../src/StreamStudio.App/Shell/Windows/GameChatWindow.xaml) | WPF local for GameChatWindow; defines native resources or visual structure. |
| [GameChatWindow.xaml.cs](../../src/StreamStudio.App/Shell/Windows/GameChatWindow.xaml.cs) | The chat window she puts over her game (an OverlayGameWindow): combined chat as plain words on a see-through background, always on top. Locked, clicks and the mouse wheel go straight through it. Declares GameChatWindow. |
| [GameSoundboardWindow.xaml](../../src/StreamStudio.App/Shell/Windows/GameSoundboardWindow.xaml) | WPF local for GameSoundboardWindow; defines native resources or visual structure. |
| [GameSoundboardWindow.xaml.cs](../../src/StreamStudio.App/Shell/Windows/GameSoundboardWindow.xaml.cs) | The pop-out soundboard (0.10.0): her sound buttons in a small window on top of her game, out of its way like every OverlayGameWindow. A click plays the sound the same way the Soundboard page does. Declares GameSoundboardWindow. |
| [OverlayGameWindow.Drag.cs](../../src/StreamStudio.App/Shell/Windows/OverlayGameWindow.Drag.cs) | Where a window over a game goes: it sits where she left it, fully on one screen, and she moves and resizes it by hand. It never becomes the active window, so Windows' own dragging can't be used (it would take the keyboard from the game): the mouse is followed here instead. Declares ResizeEdges, OverlayGameWindow. |
| [OverlayGameWindow.cs](../../src/StreamStudio.App/Shell/Windows/OverlayGameWindow.cs) | A borderless window on top of her game: the chat window and the pop-out soundboard. Declares OverlayGameWindow. |

## src/StreamStudio.App/wwwroot/css

| File | How to read it |
|---|---|
| [app.css](../../src/StreamStudio.App/wwwroot/css/app.css) | Shared styles loaded by the desktop HTML host, alongside scoped component styles. |

## src/StreamStudio.App/wwwroot

| File | How to read it |
|---|---|
| [index.html](../../src/StreamStudio.App/wwwroot/index.html) | HTML host page for the desktop Blazor UI. |

## src/StreamStudio.App/wwwroot/js

| File | How to read it |
|---|---|
| [chat-panel.js](../../src/StreamStudio.App/wwwroot/js/chat-panel.js) | The chat list follows new messages while she's at the newest one. When she scrolls up to read, it stays where she is, and the panel offers a button back to the newest messages. Nothing here is read aloud as messages arrive. |
| [engine-preview.js](../../src/StreamStudio.App/wwwroot/js/engine-preview.js) | Draws the built-in video engine's live picture on canvases, straight from the memory the engine writes it into (a WebView2 shared buffer the window hands over). |
| [error-bridge.js](../../src/StreamStudio.App/wwwroot/js/error-bridge.js) | Tells the app about script problems in its own page, so they land in the log on this PC (never anywhere else). The app keeps the kind, the file's name, the position and a short message; it caps how many it writes. |
| [item-shortcuts.js](../../src/StreamStudio.App/wwwroot/js/item-shortcuts.js) | Keyboard shortcuts for one list item (a card or a row): F2 renames, Ctrl+D duplicates, Delete deletes, Alt+Up and Alt+Down move it. They act only on the item that has focus, and never while she is typing in a field. |
| [new-window-guard.js](../../src/StreamStudio.App/wwwroot/js/new-window-guard.js) | Turns the page's own new-window requests (a link that asks for a new window, and window.open) into a visit to the address in this window, where the app checks it against the link policy. |
| [obs-arrange.js](../../src/StreamStudio.App/wwwroot/js/obs-arrange.js) | Moving, resizing and cropping things on the live picture, in canvas pixels. The layer covers the picture exactly, so canvas = layer size / scale. Boxes are upright rectangles turned around their centre (ObsLayoutMath.ObsBox). |
| [popover-menu.js](../../src/StreamStudio.App/wwwroot/js/popover-menu.js) | A small menu in the browser's top layer (popover="auto"). It opens at a point or under a button, keeps itself inside the window, moves focus with the arrow keys and gives focus back to where it was when it closes. |
| [shallot-prompter.js](../../src/StreamStudio.App/wwwroot/js/shallot-prompter.js) | Start with: attach; play; pause. |
| [shell.js](../../src/StreamStudio.App/wwwroot/js/shell.js) | Connects browser events such as file drops to the native WebView host. |
| [sound-tag-filter.js](../../src/StreamStudio.App/wwwroot/js/sound-tag-filter.js) | Start with: sync; detach; placeMenu. |
| [soundboard-drag.js](../../src/StreamStudio.App/wwwroot/js/soundboard-drag.js) | Pointer-driven Soundboard dragging: lifts a visual copy, follows the pointer across the app, and settles or returns it. |
| [stage-editor.js](../../src/StreamStudio.App/wwwroot/js/stage-editor.js) | Start with: attach; detach; setItems. |
| [sticker-maker.js](../../src/StreamStudio.App/wwwroot/js/sticker-maker.js) | The sticker and emote maker: crop a picture, optionally clear its background and shape it, then export PNGs. One editor per page. Everything stays on this PC; pictures never leave the app. |
| [ui.js](../../src/StreamStudio.App/wwwroot/js/ui.js) | Small UI helpers loaded as an ES module by Blazor components. |
