# src/StreamStudio.Core

[All projects](README.md) · [Reading guide](../repository-guide.md)

## src/StreamStudio.Core/Alerts

| File | How to read it |
|---|---|
| [AlertCatalog.cs](../../src/StreamStudio.Core/Alerts/AlertCatalog.cs) | Declares TwitchScopes, AlertKindInfo, AlertCatalog. Methods to explore: Join, Words, Of. |
| [AlertModels.cs](../../src/StreamStudio.Core/Alerts/AlertModels.cs) | Something that happened on her channel, as Twitch said it. Names and messages come from strangers: they're cleaned by AlertText.Clean before they're shown, and never logged. Declares AlertEvent, AlertShow, AlertText. |
| [AlertQueue.cs](../../src/StreamStudio.Core/Alerts/AlertQueue.cs) | Declares AlertAddResult, AlertHistoryItem, AlertQueueStatus, IAlertQueue, AlertQueue. Methods to explore: Add, Test, AddSoundReward. |
| [AlertsRegistration.cs](../../src/StreamStudio.Core/Alerts/AlertsRegistration.cs) | Declares AlertsRegistration, AlertsHostedService, SoundRewardLifecycle. Methods to explore: AddStreamStudioAlerts, StartAsync, StopAsync. |

## src/StreamStudio.Core/Audio

| File | How to read it |
|---|---|
| [AudioResampler.cs](../../src/StreamStudio.Core/Audio/AudioResampler.cs) | Turns stereo sound at any rate into stereo at 48,000 a second as it comes in, in pieces of any size. Declares AudioResampler. |
| [WavFile.cs](../../src/StreamStudio.Core/Audio/WavFile.cs) | Writes a recording as a WAV file: 48,000 a second, stereo, 16 bits. Every player reads it, and so does the media library, which takes sounds by what's inside them. Declares WavFile. |
| [Waveform.cs](../../src/StreamStudio.Core/Audio/Waveform.cs) | The picture of a recording that she trims by: how loud it is, from start to end. Declares Waveform. |

## src/StreamStudio.Core/Branding

| File | How to read it |
|---|---|
| [BrandForgeKit.cs](../../src/StreamStudio.Core/Branding/BrandForgeKit.cs) | Declares BrandForgeKit, BrandForgeKitProblem, BrandForgeThemeColors, BrandForgeTypography, BrandForgeSpacing, BrandForgeRadius, BrandForgeShadow, BrandForgeKitValues, BrandForgeThemeColorOverrides. Methods to explore: TryRead, Normalize, IsValid. |

## src/StreamStudio.Core/Camera

| File | How to read it |
|---|---|
| [CameraWindow.cs](../../src/StreamStudio.Core/Camera/CameraWindow.cs) | The camera window: her camera, or everything viewers see, in a window of its own that another app (TikTok LIVE Studio) can capture. Only one app can use a camera at a time, so Stream Studio keeps the camera and the other app shows the window instead. Declares ICameraWindow, ICameraWindowHost, CameraWindowChoice, CameraWindowController. |

## src/StreamStudio.Core/Chat

| File | How to read it |
|---|---|
| [ChatFeed.cs](../../src/StreamStudio.Core/Chat/ChatFeed.cs) | The merged chat feed. Each IChatSource is connected only while something shows chat: a Watch lease (the chat panel, the Chat page), the on-stream chat box, or for ChatFeedOptions.Linger after the last lease closes, so a quick collapse and expand doesn't reconnect. Declares ChatFeedOptions, ChatFeed, ChatHostedService. |
| [ChatModels.cs](../../src/StreamStudio.Core/Chat/ChatModels.cs) | Where a chat message comes from. The values are here so a platform can be added later as one more IChatSource, without changing the chat panel or the overlay. Declares ChatPlatform, ChatConnectionState, ChatFragment, ChatMessage, ChatDeletion. |
| [ChatPlatforms.cs](../../src/StreamStudio.Core/Chat/ChatPlatforms.cs) | Declares StreamPicture, ChatPlatformInfo, ChatPlatforms, ChatOnStream. Methods to explore: Get, FromDestination, Shows. |
| [ChatRegistration.cs](../../src/StreamStudio.Core/Chat/ChatRegistration.cs) | Declares ChatRegistration. Methods to explore: AddStreamStudioChat. |
| [ChatShortcutWatch.cs](../../src/StreamStudio.Core/Chat/ChatShortcutWatch.cs) | Decides when to tell her that the chat window's shortcut isn't working (another app has its keys, say): once each time the window opens, since its shortcut is only registered while it's open, and again if other keys she picks don't work either. Safe to use from any thread. Declares ChatShortcutWatch. |
| [ChatWindow.cs](../../src/StreamStudio.Core/Chat/ChatWindow.cs) | The chat window she can put over a game (0.9.0): combined chat in a small window that stays on top. It pops out unlocked, so she can put it where she wants. Locked, clicks and the mouse wheel go straight through it to the game. Unlocked, she can move, resize and scroll it. Declares IChatWindow, ChatWindowState, IChatWindowHost, ChatWindowScreen, ChatWindowController. |
| [ChatWindowOnStream.cs](../../src/StreamStudio.Core/Chat/ChatWindowOnStream.cs) | Looks at the scenes whenever the chat window opens, moves to another screen or closes, and whenever the scenes change. Only the engine Stream Studio is connected to is looked at. Declares IChatWindowOnStream, ChatWindowOnStream. |
| [EmoteImages.cs](../../src/StreamStudio.Core/Chat/EmoteImages.cs) | Emote pictures for the chat window, fetched only from EmoteImagePolicy's host and kept in memory. Each picture must be small and arrive in time, or the emote's text shows instead; only the most recently shown are kept. Declares EmoteImagePolicy, EmoteImages. |
| [IChatFeed.cs](../../src/StreamStudio.Core/Chat/IChatFeed.cs) | All the chat Stream Studio reads, merged into one read-only feed with the platform on every message. The chat panel, the Chat page and the overlay all use this one feed, so each platform has one connection. Declares ChatSourceStatus, IChatFeed, IChatSource. |
| [SceneChatReport.cs](../../src/StreamStudio.Core/Chat/SceneChatReport.cs) | What the video engine found about chat in her scenes, for the notes before she goes live. Declares ChatBoxInScene, SceneChatReport, ITikTokChatGuard. |

## src/StreamStudio.Core/CloudLibrary

| File | How to read it |
|---|---|
| [AzureBlockTransport.cs](../../src/StreamStudio.Core/CloudLibrary/AzureBlockTransport.cs) | Sends blocks to Azure storage with the signed address. Each block carries its own MD5, which storage checks on arrival, so a damaged block is refused instead of stored. Declares AzureBlockTransport. |
| [CloudAccountStore.cs](../../src/StreamStudio.Core/CloudLibrary/CloudAccountStore.cs) | Declares CloudAccount, ICloudAccountStore, CloudAccountStore, CloudLibraryLinks. Methods to explore: Problem, AddressProblem, AddressOnly. |
| [CloudDownloader.cs](../../src/StreamStudio.Core/CloudLibrary/CloudDownloader.cs) | Fetches one library file into a folder the caller chose, checks it is exactly what was stored, and hands back its path. The caller then imports it through the normal checks (for example IMediaLibrary.ImportAsync ); a downloaded file is never used straight from here. Declares CloudDownloader. |
| [CloudFileConverter.cs](../../src/StreamStudio.Core/CloudLibrary/CloudFileConverter.cs) | Declares CloudConversion, ICloudFileConverter, CloudConversions, CloudFileConverter. Methods to explore: For, MimeAfter, IsAnimatedWebp. |
| [CloudLibraryClient.cs](../../src/StreamStudio.Core/CloudLibrary/CloudLibraryClient.cs) | Talks to the cloud library service. Only HTTPS, never follows a redirect (so the sign-in token can't be sent anywhere else), and checks that every signed address points at Azure storage before it is used. Declares CloudLibraryClient, CloudGrantUrl. |
| [CloudLibraryConnectionLookup.cs](../../src/StreamStudio.Core/CloudLibrary/CloudLibraryConnectionLookup.cs) | Fills in a library's sign-in details from its address alone, by asking the library itself. Sends no sign-in, follows no redirect, and reads only a small answer. Declares CloudLibraryConnectionLookup. |
| [CloudLibraryPorts.cs](../../src/StreamStudio.Core/CloudLibrary/CloudLibraryPorts.cs) | A refusal or failure from the cloud library, in plain words. It never carries a token or a signed address. Declares CloudLibraryException, ICloudTokenProvider, ICloudLibraryLister, ICloudSignIn, ICloudLibrarySync, ICloudLibraryApi, ICloudSettingsLibrary, IBlockTransport. |
| [CloudLibraryRegistration.cs](../../src/StreamStudio.Core/CloudLibrary/CloudLibraryRegistration.cs) | Declares CloudLibraryRegistration. Methods to explore: AddStreamStudioCloudLibrary. |
| [CloudSyncJournal.cs](../../src/StreamStudio.Core/CloudLibrary/CloudSyncJournal.cs) | Remembers what has been sent, so a send can carry on after a restart and nothing is sent twice. It only ever describes files; nothing here changes or removes a local file. Declares CloudSyncState, CloudSyncEntry, CloudSyncFile, CloudSyncJournal. |
| [CloudSyncService.cs](../../src/StreamStudio.Core/CloudLibrary/CloudSyncService.cs) | Sends the creator's own files to the library, and brings library files back. Declares CloudSyncStatus, CloudSendScope, CloudSyncService. |
| [CloudUploadEligibility.cs](../../src/StreamStudio.Core/CloudLibrary/CloudUploadEligibility.cs) | Decides whether a local file may go to the library. It goes by what the bytes are, never by the name, and only a finished recording or clip from the recordings folders is accepted as video. Declares CloudUploadCandidate, CloudUploadEligibility. |
| [CloudUploader.cs](../../src/StreamStudio.Core/CloudLibrary/CloudUploader.cs) | Sends one local file to the library. The local file is never changed or removed, and nothing here blocks recording or exporting: a failed upload just leaves the file where it was. Declares CloudUploader. |
| [ConfiguredCloudLibraryApi.cs](../../src/StreamStudio.Core/CloudLibrary/ConfiguredCloudLibraryApi.cs) | The library calls, aimed at whichever library is set up right now. Until one is, every call says so in plain words. Declares ConfiguredCloudLibraryApi. |
| [MsalCloudSignIn.cs](../../src/StreamStudio.Core/CloudLibrary/MsalCloudSignIn.cs) | Microsoft sign-in for the library, in the person's own browser. The MSAL token cache stays in secrets.dat, encrypted for the current Windows account, so silent renewal can continue after Stream Studio restarts. Tokens never go to the editor. Declares MsalCloudSignIn. |
| [MsalCloudTokenCache.cs](../../src/StreamStudio.Core/CloudLibrary/MsalCloudTokenCache.cs) | Declares MsalCloudTokenCache. Methods to explore: Attach, Read, Write. |

## src/StreamStudio.Core/Common

| File | How to read it |
|---|---|
| [BackoffSchedule.cs](../../src/StreamStudio.Core/Common/BackoffSchedule.cs) | How long to wait before trying again after failures in a row: after the first failure the first step, after the second the second step, and so on; after that the last step repeats. Declares BackoffSchedule. |
| [FileHash.cs](../../src/StreamStudio.Core/Common/FileHash.cs) | SHA-256 fingerprints of files, written as lowercase hex. Declares FileHash. |
| [INotifyChanged.cs](../../src/StreamStudio.Core/Common/INotifyChanged.cs) | Something that says when it has changed, so pages and presenters can listen to every service and page model the same way: subscribe to Changed, then read what they show again. Declares INotifyChanged. |
| [IoRetry.cs](../../src/StreamStudio.Core/Common/IoRetry.cs) | Trying a file operation again for a moment while something else holds the file: an antivirus scan, OneDrive, or another app saving it. Each caller says how many tries, how long to pause between them and which failures are worth another try. Declares IoRetry. |
| [ObservableState.cs](../../src/StreamStudio.Core/Common/ObservableState.cs) | A value that is replaced whole and says when it was. Declares ObservableState. |
| [SafeEvents.cs](../../src/StreamStudio.Core/Common/SafeEvents.cs) | Raising an event so a listener that throws can't break the code that raised it: the exception goes to a "listener failed" callback (usually a line in the log) instead. Raise stops at a listener that throws, as a plain call would; RaiseEach still calls the listeners after it. Declares SafeEvents. |
| [SafeFile.cs](../../src/StreamStudio.Core/Common/SafeFile.cs) | Deleting a file or folder that may be in use. One that's still open somewhere, or can't be reached, stays where it is to be removed another time, instead of stopping the work; anything else wrong reaches the caller. Declares SafeFile. |
| [ServiceForwarding.cs](../../src/StreamStudio.Core/Common/ServiceForwarding.cs) | Registering one singleton under more names. The implementation is registered on its own ( AddSingleton&lt;T&gt;() ) and each name forwards to it, so they all get the same object. Declares ServiceForwarding. |
| [UniqueNames.cs](../../src/StreamStudio.Core/Common/UniqueNames.cs) | Names that don't clash with ones already taken: the name itself when it's free, otherwise the name numbered from 2 ("Camera 2", "Camera 3" and so on) until one is. Each caller says what counts as taken, so it chooses whether case matters. Declares UniqueNames. |

## src/StreamStudio.Core/Engine

| File | How to read it |
|---|---|
| [EngineFrameFeed.cs](../../src/StreamStudio.Core/Engine/EngineFrameFeed.cs) | The memory the camera window reads its picture from, and the event the engine sets after each frame. Declares FrameFeedBufferInfo, FrameFeedChoice, FrameFeedStatus, IEngineFrameFeed, EngineFrameFeedService. |
| [EngineHeadphones.cs](../../src/StreamStudio.Core/Engine/EngineHeadphones.cs) | Declares HeadphonesChoice, HeadphonesChangedEventArgs, IEngineHeadphones, EngineHeadphones. Methods to explore: GetAsync, SetAsync, Parse. |
| [EngineHostFiles.cs](../../src/StreamStudio.Core/Engine/EngineHostFiles.cs) | StreamStudio.Engine.exe ships in the app's engine\\ folder, but libobs finds its plugins and data relative to the program that loads it, so the engine runs from the OBS runtime's bin\\64bit folder. Declares EngineLaunchTarget, IEngineHostFiles, EngineHostFiles. |
| [EnginePreview.cs](../../src/StreamStudio.Core/Engine/EnginePreview.cs) | The shared memory the page reads the engine's picture from (the window creates it as a WebView2 shared buffer). Declares PreviewBufferInfo, EnginePreviewMessages, EnginePicture, IEnginePreview, EnginePreviewService. |
| [EngineProcess.cs](../../src/StreamStudio.Core/Engine/EngineProcess.cs) | How to start the engine host: the exe (inside the OBS runtime's bin\\64bit), its folder and arguments. Declares EngineLaunch, IEngineProcessLauncher, IEngineProcess, Win32EngineProcessLauncher, ErrorLines, Win32EngineProcess. |
| [EngineRegistration.cs](../../src/StreamStudio.Core/Engine/EngineRegistration.cs) | Declares EngineRegistration. Methods to explore: AddStreamStudioEngine. |
| [EngineStoppedException.cs](../../src/StreamStudio.Core/Engine/EngineStoppedException.cs) | The video engine ended without being asked to. Only used to put it in a problem report. Declares EngineStoppedException. |
| [EngineSupervisor.cs](../../src/StreamStudio.Core/Engine/EngineSupervisor.cs) | Declares EngineSupervisorOptions, EngineSupervisor. Methods to explore: StartAsync, StopAsync, GetConnectionAsync. |
| [EngineVerticalPicture.cs](../../src/StreamStudio.Core/Engine/EngineVerticalPicture.cs) | Asks the built-in engine to start or stop TikTok's own picture, for the relay. Declares EngineVerticalPicture. |
| [IEngineSupervisor.cs](../../src/StreamStudio.Core/Engine/IEngineSupervisor.cs) | Runs Stream Studio's built-in video engine (StreamStudio.Engine.exe, which drives OBS's libobs) as an invisible helper process, the way a browser app runs Chromium: it starts it when the built-in engine is chosen and installed, connects to it over a private pipe, restarts it... Declares BuiltInEngineState, BuiltInEngineStatus, EngineNoticeLevel, EngineNotice, EngineUnavailableException, IEngineSupervisor, EngineConnection, EngineModuleInfo, EngineUnsupportedItem, EngineGameCaptureInfo, EngineStartInfo. |
| [TikTokChatGuard.cs](../../src/StreamStudio.Core/Engine/TikTokChatGuard.cs) | Keeps Twitch chat off TikTok's own picture with the built-in engine. It tells the engine where Stream Studio's chat box is on the overlay page (unless she chose to show it on TikTok too), so TikTok's picture leaves that part out. Declares TikTokChatGuard. |
| [TikTokLayoutService.cs](../../src/StreamStudio.Core/Engine/TikTokLayoutService.cs) | Reads and changes TikTok's own picture in the built-in engine, and has the live picture show it while she arranges it. Every change to it goes through here, so the picture she sees keeps up without asking the engine again. Declares TikTokLayoutService. |

## src/StreamStudio.Core/Engine/Import

| File | How to read it |
|---|---|
| [EngineSettingsFile.cs](../../src/StreamStudio.Core/Engine/Import/EngineSettingsFile.cs) | Writes the picture and quality into the built-in engine's settings file (engine\\engine-settings.json), in the format the engine reads, keeping everything else in it (headphones, Studio Mode). Only used while the engine is stopped. Declares EngineSettingsFile. |
| [IObsImport.cs](../../src/StreamStudio.Core/Engine/Import/IObsImport.cs) | Copies the scenes and quality from the owner's OBS into Stream Studio's built-in engine. Her OBS files are only ever read, never changed. Declares ObsImportNoteKind, ObsImportNote, ObsImportAvailability, ObsImportReport, ObsImportProgress, IObsImport, ObsImportException. |
| [ImportableFilters.cs](../../src/StreamStudio.Core/Engine/Import/ImportableFilters.cs) | Filters provided by the OBS plugins the built-in engine loads (obs-filters, OBS 32.2.2). Declares ImportableFilters. |
| [ObsImportLocator.cs](../../src/StreamStudio.Core/Engine/Import/ObsImportLocator.cs) | Finds and reads her OBS scenes. Every file is opened for reading only, sharing it with OBS, so OBS can keep running and nothing of hers ever changes. Declares ObsImportFiles, ObsImportCollectionInfo, ObsImportLocator. |
| [ObsImportMapper.cs](../../src/StreamStudio.Core/Engine/Import/ObsImportMapper.cs) | Turns her OBS scene collection and profile into the engine's scenes and settings, and says in plain words what changed or didn't come across. Pure: it reads nothing but what it's given (and whether files exist). Declares ObsImportDeviceKind, ObsImportDevice, ObsImportVideo, ObsImportQuality, ObsImportInput, ObsImportPlan, ObsImportMapper. |
| [ObsImportService.cs](../../src/StreamStudio.Core/Engine/Import/ObsImportService.cs) | Copies her OBS scenes into the built-in engine: reads them (read-only), maps them, downloads the engine if needed, writes them while the engine is stopped, switches to the built-in engine and starts it. If the engine can't open them, everything is put back the way it was. Declares ObsImportOptions, ObsImportService. |

## src/StreamStudio.Core/Engine/Import/Reimport

| File | How to read it |
|---|---|
| [SceneImportBringOverService.cs](../../src/StreamStudio.Core/Engine/Import/Reimport/SceneImportBringOverService.cs) | Declares SceneImportBringOverService. Methods to explore: ListObsCollectionsAsync, ListStreamlabsCollections, PreviewObsAsync. |
| [SceneImportComparer.Apply.cs](../../src/StreamStudio.Core/Engine/Import/Reimport/SceneImportComparer.Apply.cs) | Declares SceneImportComparer, ImportLedger, OriginLedger, ImportLedgerItem. Methods to explore: ApplyChoices, KeepBothOnSources, UseTheirSources. |
| [SceneImportComparer.Index.cs](../../src/StreamStudio.Core/Engine/Import/Reimport/SceneImportComparer.Index.cs) | Declares SceneImportComparer. Methods to explore: Entry, Prepare, SeparateClashingNames. |
| [SceneImportComparer.Reading.cs](../../src/StreamStudio.Core/Engine/Import/Reimport/SceneImportComparer.Reading.cs) | Declares SceneImportComparer. Methods to explore: Hash, ProjectSource, ProjectContainer. |
| [SceneImportComparer.TikTok.cs](../../src/StreamStudio.Core/Engine/Import/Reimport/SceneImportComparer.TikTok.cs) | Declares SceneImportComparer. Methods to explore: ItemKey, TikTokHash, TikTokChange. |
| [SceneImportComparer.cs](../../src/StreamStudio.Core/Engine/Import/Reimport/SceneImportComparer.cs) | Finds what really changed between Stream Studio's scenes and the scenes in OBS or Streamlabs, and applies her choices. Declares SceneImportCompareInput, SceneImportComparer. |
| [SceneImportContracts.cs](../../src/StreamStudio.Core/Engine/Import/Reimport/SceneImportContracts.cs) | Declares SceneImportOriginKind, SceneImportOrigin, SceneImportCollectionOption, SceneImportChangeKind, SceneImportChoiceKind, SceneImportChoice, SceneImportChange, SceneImportPlan, SceneImportApplyRequest, SceneImportResult, SceneImportUndoState, ISceneImportBringOver. |

## src/StreamStudio.Core/Engine/Import/Streamlabs

| File | How to read it |
|---|---|
| [StreamlabsContracts.cs](../../src/StreamStudio.Core/Engine/Import/Streamlabs/StreamlabsContracts.cs) | One of her Streamlabs Desktop scene collections. Declares StreamlabsCollectionInfo, StreamlabsConversion, IStreamlabsScenes. |
| [StreamlabsScenes.cs](../../src/StreamStudio.Core/Engine/Import/Streamlabs/StreamlabsScenes.cs) | Declares StreamlabsScenesOptions, StreamlabsScenes. Methods to explore: ListCollections, DefaultCollection, Convert. |

## src/StreamStudio.Core/FaceLooks

| File | How to read it |
|---|---|
| [FaceLookFiles.cs](../../src/StreamStudio.Core/FaceLooks/FaceLookFiles.cs) | A look in a file, to share with a friend or to open in ReelForge. It is the same JSON ReelForge reads and writes. Declares FaceLookFiles. |
| [FaceLookFilter.cs](../../src/StreamStudio.Core/FaceLooks/FaceLookFilter.cs) | The makeup and touch-up video filter as the app talks to it. Its settings are the look and two tracking settings. The filter only exists in Stream Studio's own video engine. Declares FaceLookFilter. |
| [FaceLookLibrary.cs](../../src/StreamStudio.Core/FaceLooks/FaceLookLibrary.cs) | Declares IFaceLookLibrary, FaceLookLibrary. Methods to explore: Save, Add, Normalize. |
| [QuickMakeup.cs](../../src/StreamStudio.Core/FaceLooks/QuickMakeup.cs) | The makeup switch on Go Live and Record: which cameras viewers can see right now, and switching a camera's makeup on or off without opening the editor. Switching it off never deletes it, so the look and its settings are still there next time. Declares QuickMakeupState, QuickMakeup. |
| [SavedFaceLook.cs](../../src/StreamStudio.Core/FaceLooks/SavedFaceLook.cs) | One of "My looks": a makeup and touch-up look saved by name, to be put on any camera. Declares FaceLookLibraryState, SavedFaceLook, RawJsonTextConverter. |

## src/StreamStudio.Core/History

| File | How to read it |
|---|---|
| [ChangeFeedback.cs](../../src/StreamStudio.Core/History/ChangeFeedback.cs) | Owns the change bar's message for every history entry and runs the header Undo and Redo buttons and Ctrl+Z / Ctrl+Y, so a failure always ends up in the same plain place with a Try again. Declares ChangeNotice, ChangeFeedback. |
| [ClipChanges.cs](../../src/StreamStudio.Core/History/ClipChanges.cs) | Deleting a saved stream clip as one undoable change. The clip moves into a trash folder next to it, so undo gets the very same file back. It is deleted for good only once no undo or redo entry needs it. Declares ClipChanges. |
| [EngineChanges.Edits.cs](../../src/StreamStudio.Core/History/EngineChanges.Edits.cs) | Declares EngineChanges. Methods to explore: ChangeInputSettingsAsync, WithoutPrivateLink, ChangeFormSettingsAsync. |
| [EngineChanges.Sources.cs](../../src/StreamStudio.Core/History/EngineChanges.Sources.cs) | Declares EngineChanges. Methods to explore: SetItemEnabledAsync, SetItemLockedAsync, RemoveItemAsync. |
| [EngineChanges.cs](../../src/StreamStudio.Core/History/EngineChanges.cs) | Changes to scenes, items and sources in the video engine, each recorded as one entry with a real undo and a real redo. Declares EngineChanges. |
| [EngineEditEntry.cs](../../src/StreamStudio.Core/History/EngineEditEntry.cs) | One edit of something in the video engine (a source's settings, an effect, a volume). Edits with the same HistoryEntry.MergeKey made close together become one entry: it keeps the first undo and takes the newest redo. Declares EngineEditEntry. |
| [EngineMap.cs](../../src/StreamStudio.Core/History/EngineMap.cs) | Who is who in the video engine since this session began. Changes hold on to SceneRef, SourceRef and ItemRef objects (made when the thing is made, or first seen), so a rename follows through, and a new thing that happens to reuse an old name is never mistaken for the old one. Declares SceneRef, SourceRef, ItemRef, EngineMap. |
| [EngineSessionWatcher.cs](../../src/StreamStudio.Core/History/EngineSessionWatcher.cs) | Lets the history say so at once when the engine reconnects or switches, so older engine changes grey out in the header. Declares EngineSessionWatcher. |
| [FaceLookLibraryChanges.cs](../../src/StreamStudio.Core/History/FaceLookLibraryChanges.cs) | Saving, renaming, deleting and opening saved looks ("My looks"), each as one undoable change. Deleting keeps the look's data for undo. Declares FaceLookLibraryChanges. |
| [HistoryAreas.cs](../../src/StreamStudio.Core/History/HistoryAreas.cs) | Every place a change can be recorded from. Each one needs a plain name in HistoryWords.AreaName (a test checks), so the Recent changes list can say where a change was made. Declares HistoryAreas. |
| [HistoryEntry.cs](../../src/StreamStudio.Core/History/HistoryEntry.cs) | One thing she did that can be undone and redone. The history owns the order, merging and the limit; an entry only knows how to put its own change back and make it again. Declares HistoryOutcome, HistoryStep, EntryMerge, HistoryEntry, HistoryCannotApplyException, HistoryBlockedException, DelegateEntry, GroupEntry. |
| [HistoryFileJanitor.cs](../../src/StreamStudio.Core/History/HistoryFileJanitor.cs) | Deletes media files once nothing needs them: the saved studio no longer refers to them AND no undo entry could bring them back. It runs as part of the one-at-a-time queue, and only after the state that dropped them has been saved. Declares HistoryFileJanitor. |
| [IUndoHistory.cs](../../src/StreamStudio.Core/History/IUndoHistory.cs) | The one history of everything she does: the only owner of order, merging (changes with the same key within 1.5 seconds become one entry), the limit of 100 entries and clearing Redo. Actions, Undo, Redo and file clean-up run one at a time. Declares HistoryItem, HistoryResult, FilesReleasedEventArgs, IActionGroup, IUndoHistory, NoHold. |
| [LayoutLibraryChanges.cs](../../src/StreamStudio.Core/History/LayoutLibraryChanges.cs) | Saving, renaming and deleting saved layouts ("My layouts"), each as one undoable change. Deleting keeps the layout's data for undo. Declares LayoutLibraryChanges. |
| [LookReplayedEventArgs.cs](../../src/StreamStudio.Core/History/LookReplayedEventArgs.cs) | A makeup look that Undo or Redo just set back on a camera. Declares LookReplayedEventArgs. |
| [PropertyChanges.cs](../../src/StreamStudio.Core/History/PropertyChanges.cs) | Finds what changed between two copies of a saved model, and puts those changes back or makes them again. Declares PropertyChangeKind, PropertyChange, PropertyChanges. |
| [PropertyEntry.cs](../../src/StreamStudio.Core/History/PropertyEntry.cs) | What changed in one store by one action, property by property. Undo only sets a property back when it still holds the value this change gave it, so progress that kept arriving since (Twitch goal totals, timer ticks) is never overwritten. Declares IPropertyStore, PropertyEntry. |
| [RecordingLibraryChanges.cs](../../src/StreamStudio.Core/History/RecordingLibraryChanges.cs) | Renaming, deleting and bringing in sounds in My recordings, each as one undoable change. A deleted sound goes to a trash folder inside My recordings, so undo gets the very same file back. Declares RecordingLibraryChanges. |
| [RewardChanges.cs](../../src/StreamStudio.Core/History/RewardChanges.cs) | Undo for deleting a sound reward: makes it again on Twitch with its old values (Twitch gives it a new id), and Redo deletes whichever one it made. Declares RewardChanges. |
| [SavedLibraryChanges.cs](../../src/StreamStudio.Core/History/SavedLibraryChanges.cs) | Saving, renaming and deleting in "My layouts" or "My looks", each as one undoable change. Deleting keeps the item's data for undo. gone is what undo says when the item isn't there any more. Declares SavedLibraryChanges. |
| [ShallotChanges.cs](../../src/StreamStudio.Core/History/ShallotChanges.cs) | What News records for undo. Edits are found by comparing the private newsroom state before and after. History words hold only story, script and edition names plus plain field names: script bodies and take paths stay in memory and shallot.json. Declares ShallotChanges. |
| [StreamKeyChange.cs](../../src/StreamStudio.Core/History/StreamKeyChange.cs) | Undo for saving a destination's stream key. The keys live only in these closures, in memory: they never reach a log, a report or the list's words. Declares StreamKeyChange. |
| [UndoFailures.cs](../../src/StreamStudio.Core/History/UndoFailures.cs) | Tells a lasting failure (what a change touched is gone) from a passing one (a timeout, a dropped connection, a busy engine). Declares UndoFailures. |
| [UndoHistory.cs](../../src/StreamStudio.Core/History/UndoHistory.cs) | Declares UndoHistory. Methods to explore: WouldRecord, Record, SuppressGroup. |
| [UndoRegistration.cs](../../src/StreamStudio.Core/History/UndoRegistration.cs) | Declares UndoRegistration. Methods to explore: AddStreamStudioUndo. |

## src/StreamStudio.Core/Hotkeys

| File | How to read it |
|---|---|
| [HotkeyGesture.cs](../../src/StreamStudio.Core/Hotkeys/HotkeyGesture.cs) | Declares HotkeyGesture, HotkeyCodes, HotkeyValidator. Methods to explore: ToCanonicalString, ToFriendlyString, ToString. |
| [HotkeyRegistrationPlan.cs](../../src/StreamStudio.Core/Hotkeys/HotkeyRegistrationPlan.cs) | Which global shortcuts to let go of and which to ask Windows for when the set of shortcuts changes. Declares HotkeyPlanAction, HotkeyPlanItem, HotkeyRegistrationPlan. |
| [HotkeyRenames.cs](../../src/StreamStudio.Core/Hotkeys/HotkeyRenames.cs) | Keeps scene and source shortcuts working when a scene or source is renamed, in Stream Studio or in OBS while Stream Studio is connected. They're saved by name, so they move to the new name when OBS (or the video engine) says so. Declares HotkeyRenameKind, HotkeyRename, HotkeyRenames. |
| [HotkeyServiceContracts.cs](../../src/StreamStudio.Core/Hotkeys/HotkeyServiceContracts.cs) | How a shortcut is doing. Standby (0.10.0) is a sound's key while she isn't live or testing her keys: it's set and has no clash, but isn't registered, so her game and other apps get those keys. It isn't a problem. Declares HotkeyStatusKind, HotkeyCheckResult, HotkeyIntentKind, HotkeyIntent, HotkeyBinding, HotkeyBindingStatus, IHotkeyService, HotkeyBindingMapper. |
| [SoundKeys.cs](../../src/StreamStudio.Core/Hotkeys/SoundKeys.cs) | Watches whether she's live, and keeps her test going for its time. Live uses the same test as the go-live shortcut: the stream is going out, or the relay is live. Nothing here is saved, so a test is always off when Stream Studio starts. Declares SoundKeysState, ISoundKeys, SoundKeys. |
| [SoundKeysWatch.cs](../../src/StreamStudio.Core/Hotkeys/SoundKeysWatch.cs) | Decides when to tell her that some of her sounds' keys didn't work (another app has those keys, say): once each time her sound keys switch on (she went live, or started a test), since she'll be in her game where nothing else would tell her. Declares SoundKeysWatch. |

## src/StreamStudio.Core/Layouts

| File | How to read it |
|---|---|
| [LayoutHistory.cs](../../src/StreamStudio.Core/Layouts/LayoutHistory.cs) | Declares LayoutPicture, LayoutTarget, LayoutItemState, LayoutStep, LayoutChange, LayoutStepInfo, ILayoutHistory, LayoutHistory. Methods to explore: Moved, PeekUndo, PeekRedo. |
| [LayoutLibrary.cs](../../src/StreamStudio.Core/Layouts/LayoutLibrary.cs) | Declares ILayoutLibrary, LayoutLibrary. Methods to explore: Save, CleanName, Shorten. |
| [LayoutSelection.cs](../../src/StreamStudio.Core/Layouts/LayoutSelection.cs) | The items picked in the scene being arranged, in the order they were picked. The last one is the main one: the properties panel shows it and single-item actions use it. Immutable, so components can compare old and new values. Declares LayoutSelection. |
| [SavedLayout.cs](../../src/StreamStudio.Core/Layouts/SavedLayout.cs) | One of "My layouts": where a set of things sat in a scene, saved by name so it can be put back in any scene. Sizes are in the canvas pixels of CanvasWidth x CanvasHeight and scale with the canvas. Declares LayoutLibraryState, SavedLayout, SavedLayoutItem. |
| [SavedLayoutMath.cs](../../src/StreamStudio.Core/Layouts/SavedLayoutMath.cs) | Saving and putting back "My layouts". Pure maths: no OBS, no files. Declares SavedLayoutChanges, SavedLayoutMath. |
| [TikTokLayout.cs](../../src/StreamStudio.Core/Layouts/TikTokLayout.cs) | TikTok's own tall picture (built-in engine only): where each item goes in it, and whether it shows there. An item with no place of its own follows the normal picture, so TikTok shows the middle of it. Declares ITikTokLayout, TikTokItemChange, TikTokLayoutView. |

## src/StreamStudio.Core/Logging

| File | How to read it |
|---|---|
| [AppEvents.cs](../../src/StreamStudio.Core/Logging/AppEvents.cs) | The app's structured events. Each has a fixed number, so a line in the log can be found and counted: 1000s starting and stopping, 6000s the changes she made, undid and redid, 9000s crashes and page script problems. Declares AppEvents. |
| [CrashReportWriter.cs](../../src/StreamStudio.Core/Logging/CrashReportWriter.cs) | Writes logs\\crashes\\crash-yyyyMMdd-HHmmss.txt : the masked exception, the last log lines and a few facts about the app. It only uses plain files, so it also works while the app is starting or going down. Declares CrashReportInfo, CrashReportOptions, ICrashReportWriter, CrashReportWriter. |
| [GraphicsCards.cs](../../src/StreamStudio.Core/Logging/GraphicsCards.cs) | The names of the PC's graphics cards, for the context of a problem report (never anything about what's on screen). Declares GraphicsCards. |
| [ILogHistory.cs](../../src/StreamStudio.Core/Logging/ILogHistory.cs) | Recent masked log lines kept in memory, for "Copy diagnostics" and the log viewer. Declares ILogHistory. |
| [LogHistory.cs](../../src/StreamStudio.Core/Logging/LogHistory.cs) | Declares LogHistory. Methods to explore: Add, Recent. |
| [LoggingRegistration.cs](../../src/StreamStudio.Core/Logging/LoggingRegistration.cs) | Declares LoggingRegistration. Methods to explore: AddStreamStudioLogging. |
| [MaskedFileLoggerProvider.cs](../../src/StreamStudio.Core/Logging/MaskedFileLoggerProvider.cs) | Declares ILogFlushService, ILogRetention, MaskedFileLoggerProvider. Methods to explore: Apply, CreateLogger, SetScopeProvider. |
| [PreviousRunNotice.cs](../../src/StreamStudio.Core/Logging/PreviousRunNotice.cs) | Whether the page should say that Stream Studio closed unexpectedly last time. It stays until she dismisses it, and is not shown again once she has. Declares PreviousRunNotice. |
| [ProblemReportBuilder.cs](../../src/StreamStudio.Core/Logging/ProblemReportBuilder.cs) | Builds a local archive containing only masked diagnostic text. Declares ProblemReportResult, ProblemReportBuilder. |
| [ScriptProblemLog.cs](../../src/StreamStudio.Core/Logging/ScriptProblemLog.cs) | Writes the script problems a page reports (the app's own page or the overlay in a browser) to the log. Declares ScriptProblemLog. |
| [SessionMarker.cs](../../src/StreamStudio.Core/Logging/SessionMarker.cs) | A small file that exists only while Stream Studio is running. If it is still there at the next start, the last run did not end cleanly (a crash, Task Manager, a power cut). Declares SessionMarker. |
| [UserActions.cs](../../src/StreamStudio.Core/Logging/UserActions.cs) | Declares TaskLogging. Methods to explore: FireAndLog, ObserveAsync. |

## src/StreamStudio.Core/Obs

| File | How to read it |
|---|---|
| [CaptureDevices.cs](../../src/StreamStudio.Core/Obs/CaptureDevices.cs) | Guesses about a video device from its name. Windows doesn't say whether a DirectShow device is an HDMI capture card or a webcam, so this goes by the names the common brands use. Declares CaptureDevices. |
| [DeviceIdentity.cs](../../src/StreamStudio.Core/Obs/DeviceIdentity.cs) | Which physical device a source opens. Two sources on one camera, capture card or audio device fight over it, so everything that needs to tell them apart (adding a source, importing scenes, sharing duplicates) asks here. Declares DeviceIdentity. |
| [EngineObsTransport.cs](../../src/StreamStudio.Core/Obs/EngineObsTransport.cs) | Talks to Stream Studio's built-in engine over its private pipe. The engine answers obs-websocket's requests and raises its events, so everything built on IObsConnection works the same as with the owner's own OBS. The supervisor owns the pipe: disposing this only stops listening. Declares EngineObsTransport. |
| [EngineWording.cs](../../src/StreamStudio.Core/Obs/EngineWording.cs) | Many messages talk about OBS, because with "My own OBS" it does the video work. With the built-in engine she never sees OBS, so ForEngine rewrites them in plain words about Stream Studio and its video engine. Declares EngineWording. |
| [ILiveSceneInfo.cs](../../src/StreamStudio.Core/Obs/ILiveSceneInfo.cs) | Which scene viewers are looking at right now, so the overlay can show a text in some scenes and not others. Declares ILiveSceneInfo. |
| [IObsConnection.cs](../../src/StreamStudio.Core/Obs/IObsConnection.cs) | The live OBS connection for Studio features (scenes, sources, audio, preview). Implemented by the OBS controller, so there is only ever one WebSocket to OBS. Declares ObsEventSubscriptions, ObsCapabilities, IObsConnection. |
| [IObsController.cs](../../src/StreamStudio.Core/Obs/IObsController.cs) | Talks to OBS Studio through obs-websocket v5 (built into OBS 28+). Declares ObsConnectionState, ObsStatus, ObsSetupOptions, ObsSetupStepState, ObsSetupStep, ObsSetupResult, IObsController. |
| [IObsStudio.cs](../../src/StreamStudio.Core/Obs/IObsStudio.cs) | Scenes, sources and layout in OBS, kept in sync with OBS (including changes made in OBS itself). Declares ObsSourceDraft, ObsOverlayAddResult, ObsGameFallback, ObsGameFallbackPlace, IObsStudio. |
| [IObsTransport.cs](../../src/StreamStudio.Core/Obs/IObsTransport.cs) | What ObsController talks through: obs-websocket to the owner's own OBS, or the private pipe to Stream Studio's built-in engine (which answers the same requests and raises the same events). Declares IObsTransport, ObsBatch. |
| [IniDocument.cs](../../src/StreamStudio.Core/Obs/IniDocument.cs) | An OBS-style .ini file (libobs config): \[Section\] headers and key=value lines, case-sensitive. Edits keep everything else exactly as it was: comments, unknown lines, order, the UTF-8 BOM and the line endings. Declares IniChange, IniDocument. |
| [LatestValueSender.cs](../../src/StreamStudio.Core/Obs/LatestValueSender.cs) | Sends only the newest value: at most one send is in flight, and values posted meanwhile replace each other so only the latest is sent next. Sliders and dragging use it so OBS never gets a flood of requests. Declares LatestValueSender. |
| [LiveSceneTracker.cs](../../src/StreamStudio.Core/Obs/LiveSceneTracker.cs) | Follows IObsStudio for the live scene. It reaches the Studio service late, in StartAsync, because the Studio service needs the overlay and the overlay needs this: asking for it in the constructor would be a loop. Declares LiveSceneTracker. |
| [ObsArrange.cs](../../src/StreamStudio.Core/Obs/ObsArrange.cs) | Arranging several items at once: lining up, spreading out evenly, centring and the front-to-back order. Works on each item's upright outline (ObsLayoutMath.AxisAlignedBounds), so turned items line up by what shows. Items without a size are left alone. Declares ObsItemTransform, ObsAlignEdge, ObsStackMove, ObsArrange. |
| [ObsAudio.cs](../../src/StreamStudio.Core/Obs/ObsAudio.cs) | One audio source in the mixer. Declares ObsAudioChannel, ObsAudioState, ObsAudioLevel, IObsAudio, ObsAudioMath. |
| [ObsAudioService.cs](../../src/StreamStudio.Core/Obs/ObsAudioService.cs) | The mixer. Which sources are listed comes from the Studio snapshot (no extra polling); each source's volume, mute and headphones setting is read once per connection and then kept up to date from OBS's events. Live levels are only requested while a mixer is on screen. Declares ObsAudioService. |
| [ObsController.cs](../../src/StreamStudio.Core/Obs/ObsController.cs) | Declares ObsController, ObsAutoConnectService. Methods to explore: RequestAsync, RequestBatchAsync, RequestBatchInOneFrameAsync. |
| [ObsDeviceSharing.cs](../../src/StreamStudio.Core/Obs/ObsDeviceSharing.cs) | One camera or capture card added as several sources. Each copy opens the device, so only one can show it. KeepName is the suggested one to keep; the DuplicateNames get folded into it. Declares ObsDuplicateDevice, ObsDeviceShare, ObsSharingWords. |
| [ObsErrors.cs](../../src/StreamStudio.Core/Obs/ObsErrors.cs) | Turns OBS failures into short, plain sentences for the Studio page. Declares ObsErrors, IAppVisibility, AlwaysVisible. |
| [ObsException.cs](../../src/StreamStudio.Core/Obs/ObsException.cs) | Plain-language OBS control failure. Declares ObsException. |
| [ObsFilterCommands.cs](../../src/StreamStudio.Core/Obs/ObsFilterCommands.cs) | A source's filters, listed, made, switched, moved and removed the same way for the mixer's mic helpers and the effects. Declares ObsFilterCommands. |
| [ObsGoneException.cs](../../src/StreamStudio.Core/Obs/ObsGoneException.cs) | What a change refers to (a scene, source or item) isn't there any more, so the change can never apply. Declares ObsGoneException. |
| [ObsLaunchOnStartService.cs](../../src/StreamStudio.Core/Obs/ObsLaunchOnStartService.cs) | Opens OBS in the background (minimized to the tray) when Stream Studio starts, if the setting is on and the welcome steps are done. Does nothing when OBS is already open, isn't installed, is on another computer, or Stream Studio uses its built-in video engine. Declares ObsLaunchOnStartService. |
| [ObsLayoutMath.Edits.cs](../../src/StreamStudio.Core/Obs/ObsLayoutMath.Edits.cs) | Single-item edits for the arrange editor: flip, turn, fit/fill/stretch and reset. Declares ObsFitMode, ObsCropRoom, ObsLayoutMath. |
| [ObsLayoutMath.cs](../../src/StreamStudio.Core/Obs/ObsLayoutMath.cs) | Pure maths for moving, resizing, cropping and one-click layouts of OBS scene items, in canvas pixels (the "base" size from GetVideoSettings). Declares ObsBox, ObsLayoutMath. |
| [ObsOwnership.cs](../../src/StreamStudio.Core/Obs/ObsOwnership.cs) | Which OBS Stream Studio opened itself: its process id, the moment it started and its program. Quitting closes that OBS and never one she opened herself (or Streamlabs' copy of OBS, which is a different program). Declares IObsOwnership, InMemoryObsOwnership, FileObsOwnership. |
| [ObsPictureFiles.cs](../../src/StreamStudio.Core/Obs/ObsPictureFiles.cs) | Pictures picked from the media library get their own copy for OBS (in obs-pictures ), so deleting a sticker never leaves a scene with a missing picture. Declares ObsPictureFiles. |
| [ObsPreviewService.cs](../../src/StreamStudio.Core/Obs/ObsPreviewService.cs) | One loop makes every picture, one at a time, so OBS never gets more than one screenshot request at once. Pictures stop when nothing is on screen, when the window is minimized, and when OBS isn't connected. Declares ObsPreviewOptions, IObsPreviewFeed, IObsPreview, ObsPreviewSchedule, ObsPreviewService. |
| [ObsProcess.cs](../../src/StreamStudio.Core/Obs/ObsProcess.cs) | An OBS install on this PC. Declares ObsInstall, ObsProcessState, ObsProcessStatus, ObsActionResult, ObsQuitOutcome, ObsQuitResult, IObsProcess, NoWatch, ObsWindow, IObsProcessHost, ObsProcessManager. |
| [ObsProfileFiles.cs](../../src/StreamStudio.Core/Obs/ObsProfileFiles.cs) | Reading and changing OBS's profile files. Only ever write while OBS is closed: OBS saves basic.ini from memory when it exits. Declares ObsProfileLocation, ObsProfileInfo, IObsProfile, ObsProfileFiles, ObsProfileService. |
| [ObsPropertiesAndEffects.cs](../../src/StreamStudio.Core/Obs/ObsPropertiesAndEffects.cs) | Declares ObsPropertyForm, ObsPropertyField, ObsPropertyListItem, ObsSourceFilterInfo, ObsEffectChannel, ObsEffectCatalogItem, ObsEffects. Methods to explore: FromJson, Available, FriendlyName. |
| [ObsQuality.cs](../../src/StreamStudio.Core/Obs/ObsQuality.cs) | Stream quality maths and OBS settings mapping. No I/O. Declares ObsQualityPreset, ObsPresetFit, ObsEncoderFamily, ObsQualityInfo, ObsQualityPlan, ObsEncoderWrite, ObsQuality. |
| [ObsQualityService.cs](../../src/StreamStudio.Core/Obs/ObsQualityService.cs) | Declares ObsQualityState, IObsQuality, ObsQualityRestorePoint, ObsQualityService. Methods to explore: Record, Watch, RefreshAsync. |
| [ObsRegistration.cs](../../src/StreamStudio.Core/Obs/ObsRegistration.cs) | Declares ObsRegistration. Methods to explore: AddStreamStudioObs. |
| [ObsSourceForms.cs](../../src/StreamStudio.Core/Obs/ObsSourceForms.cs) | What a source's friendly Settings form shows, read from OBS's settings. Only the fields for Kind are used. Declares ObsSourceForm, ObsDShowSettings, ObsSources. |
| [ObsSources.cs](../../src/StreamStudio.Core/Obs/ObsSources.cs) | Maps OBS input kinds to friendly kinds, and friendly forms to OBS input settings. Declares ObsSources. |
| [ObsStudioExtensions.cs](../../src/StreamStudio.Core/Obs/ObsStudioExtensions.cs) | Questions about OBS's sources that need a few requests to answer. Declares ObsStudioExtensions. |
| [ObsStudioModels.cs](../../src/StreamStudio.Core/Obs/ObsStudioModels.cs) | What a source is, in plain words. Decides the icon, the friendly name and which settings form to show. Declares ObsSourceKind, ObsTransform, ObsAlignment, ObsSceneItem, ObsScene, ObsInputInfo, ObsVideoSettings, ObsSceneTransition, ObsSceneTransitionState, ObsListItem, ObsSourceIssue, ObsStudioState, ObsNewSourceType, ObsLayoutPreset, ObsTextStyle, ObsNewSource, ObsItemRecipe, ObsInputRecipe, ObsFilterRecipe, ObsSceneRestore, ObsItemRestore, ObsSceneRecipe. |
| [ObsStudioService.Effects.cs](../../src/StreamStudio.Core/Obs/ObsStudioService.Effects.cs) | Declares ObsStudioService. Methods to explore: GetSourcePropertiesFormAsync, PressSourcePropertiesButtonAsync, GetSourceFilterKindsAsync. |
| [ObsStudioService.Games.cs](../../src/StreamStudio.Core/Obs/ObsStudioService.Games.cs) | Declares ObsStudioService. Methods to explore: ShowGameAnotherWayAsync, AnnounceStandIns, PutGameBackAsync. |
| [ObsStudioService.Items.cs](../../src/StreamStudio.Core/Obs/ObsStudioService.Items.cs) | Declares ObsStudioService. Methods to explore: SetItemEnabledAsync, SetItemLockedAsync, MoveItemAsync. |
| [ObsStudioService.Scenes.cs](../../src/StreamStudio.Core/Obs/ObsStudioService.Scenes.cs) | Declares ObsStudioService. Methods to explore: IsManagedBlankName, HasNoFilters, SwitchToSceneAsync. |
| [ObsStudioService.Sharing.cs](../../src/StreamStudio.Core/Obs/ObsStudioService.Sharing.cs) | Declares ObsStudioService. Methods to explore: FindDuplicateDevicesAsync, ShareDeviceAsync, UnshareDeviceAsync. |
| [ObsStudioService.cs](../../src/StreamStudio.Core/Obs/ObsStudioService.cs) | Keeps an up-to-date picture of OBS's scenes and sources, and makes changes to them. Declares ObsStudioService. |
| [ObsVerticalLayout.cs](../../src/StreamStudio.Core/Obs/ObsVerticalLayout.cs) | Maths for the TikTok (vertical) picture the built-in engine draws next to the normal one. Its canvas is always 1080x1920 (the Light quality just sends it smaller), so an arrangement never changes with the quality setting. Declares ObsVerticalLayout. |
| [ObsWebSocketClient.cs](../../src/StreamStudio.Core/Obs/ObsWebSocketClient.cs) | Declares ObsWebSocketOptions, ObsConnectFailureKind, ObsConnectException, ObsWebSocketClient, ObsEvent, ObsRequestException, ObsBatchRequest, ObsBatchResult. Methods to explore: StaysOnThatComputer, ComputeAuthentication, ConnectAsync. |
| [SceneRenameFollower.cs](../../src/StreamStudio.Core/Obs/SceneRenameFollower.cs) | Keeps texts and banners that belong to a scene attached to it when the scene is renamed, in Stream Studio or in OBS while Stream Studio is connected. They're saved by scene name, so they move to the new name when OBS (or the video engine) says so. Declares SceneRenameFollower. |
| [StreamingAppDetector.cs](../../src/StreamStudio.Core/Obs/StreamingAppDetector.cs) | Whether OBS Studio or Streamlabs is open. Go Live and Studio ask while they draw (Go Live about once a second), so a look at the running programs counts for Fresh before the next one is taken. Declares StreamingAppKind, StreamingAppStatus, IStreamingAppDetector, IProcessSnapshotProvider, ProcessSnapshot, StreamingAppDetector, Win32ProcessSnapshotProvider. |
| [Win32ObsProcessHost.cs](../../src/StreamStudio.Core/Obs/Win32ObsProcessHost.cs) | Windows implementation of IObsProcessHost: processes by full path, OBS's windows and its tray icon. Declares Win32ObsProcessHost. |

## src/StreamStudio.Core/Obs/Requests

| File | How to read it |
|---|---|
| [FilterRequests.cs](../../src/StreamStudio.Core/Obs/Requests/FilterRequests.cs) | Declares GetSourceFilterKindList, GetSourceFilterDefaultSettings, RemoveSourceFilter, SetSourceFilterEnabled, SetSourceFilterIndex, SetSourceFilterSettings, PressSourceFilterPropertiesButton, CreateSourceFilter, GetSourceFilterList. Methods to explore: ReadResponse, Read. |
| [InputRequests.cs](../../src/StreamStudio.Core/Obs/Requests/InputRequests.cs) | Declares GetInputList, GetInputKindList, GetSpecialInputs, CreateInput, RemoveInput, SetInputName, GetInputSettings, SetInputSettings, GetInputDefaultSettings, GetInputPropertiesListPropertyItems, OpenInputPropertiesDialog, GetSourceScreenshot, GetInputVolume, GetInputMute, SetInputMute, ToggleInputMute, GetInputAudioMonitorType, SetInputAudioMonitorType, GetInputAudioSyncOffset, SetInputVolume, GetSourcePropertiesForm, PressInputPropertiesButton. |
| [ObsRequest.cs](../../src/StreamStudio.Core/Obs/Requests/ObsRequest.cs) | A request whose type is the record's name and whose fields are its properties, in obs-websocket's camelCase. A property that is null isn't sent. Declares IObsRequest, ObsRequest, ObsSceneItemRequest, ObsRequestExtensions. |
| [OutputRequests.cs](../../src/StreamStudio.Core/Obs/Requests/OutputRequests.cs) | Declares GetVersion, StartStream, StopStream, GetRecordStatus, GetReplayBufferStatus, GetVirtualCamStatus, GetStreamServiceSettings, GetVideoSettings, GetProfileList, SetProfileParameter, EngineStartRecording, EnginePauseRecording, EngineStopRecording, SetStreamServiceSettings, SetVideoSettings, GetStreamStatus, GetProfileParameter. Methods to explore: ReadResponse, Read. |
| [SceneRequests.cs](../../src/StreamStudio.Core/Obs/Requests/SceneRequests.cs) | Declares GetSceneList, GetStudioModeEnabled, SetStudioModeEnabled, SetCurrentProgramScene, CreateScene, RemoveScene, SetSceneName, GetSceneTransitionList, GetCurrentSceneTransition, SetCurrentSceneTransition, SetCurrentSceneTransitionDuration, GetSceneItemList, GetGroupSceneItemList, GetSceneItemId, CreateSceneItem, DuplicateSceneItem, RemoveSceneItem, SetSceneItemEnabled, SetSceneItemLocked, SetSceneItemIndex, GetSceneItemTransform, SetSceneItemTransform, GetSceneItemBlendMode, SetSceneItemBlendMode, GetSceneItemExtras, SetSceneItemExtras. |

## src/StreamStudio.Core/Platforms

| File | How to read it |
|---|---|
| [ChannelPlatform.cs](../../src/StreamStudio.Core/Platforms/ChannelPlatform.cs) | Whether Stream Studio can read and change her channel on a platform (0.11.0). Declares ChannelConnection, ViewerCountKind, ViewerCount, ChannelStatus, TitleProblem, TitleResult, IChannelPlatform, TitleText. |
| [PlatformRegistration.cs](../../src/StreamStudio.Core/Platforms/PlatformRegistration.cs) | Declares PlatformRegistration, PlatformsHostedService. Methods to explore: AddStreamStudioPlatforms, StartAsync, StopAsync. |

## src/StreamStudio.Core/Platforms/Kick

| File | How to read it |
|---|---|
| [KickAccount.cs](../../src/StreamStudio.Core/Platforms/Kick/KickAccount.cs) | Declares KickAccountStatus, KickOperationProblem, KickOperationException, IKickAccount, KickSession, KickAccount. Methods to explore: ToString, Pending, BeginConnect. |
| [KickApi.cs](../../src/StreamStudio.Core/Platforms/Kick/KickApi.cs) | Declares KickTokens, KickCategory, KickChannelInfo, KickApiException, KickApi. Methods to explore: ToString, ExchangeAsync, RefreshAsync. |
| [KickAuthorization.cs](../../src/StreamStudio.Core/Platforms/Kick/KickAuthorization.cs) | One short-lived authorization request, including its private PKCE verifier. Declares KickAuthorization. |
| [KickChannel.cs](../../src/StreamStudio.Core/Platforms/Kick/KickChannel.cs) | Declares KickChannel. Methods to explore: Start, OnChanged, Reconcile. |
| [KickChatParser.cs](../../src/StreamStudio.Core/Platforms/Kick/KickChatParser.cs) | Declares KickChatParser. Methods to explore: Parse, Text. |
| [KickChatSettings.cs](../../src/StreamStudio.Core/Platforms/Kick/KickChatSettings.cs) | Declares IKickChatSettings, KickChatCredentials, KickChatSettings. Methods to explore: ToString, Save, Clear. |
| [KickChatSource.cs](../../src/StreamStudio.Core/Platforms/Kick/KickChatSource.cs) | Declares KickChatSource. Methods to explore: SetWanted, OnSettingsChanged, Reconcile. |
| [KickChatTransport.cs](../../src/StreamStudio.Core/Platforms/Kick/KickChatTransport.cs) | Declares IKickChatTransport, KickChatRejectedException, KickChatTransport. Methods to explore: RunAsync. |

## src/StreamStudio.Core/Platforms/Twitch/Chat

| File | How to read it |
|---|---|
| [TwitchChatParser.cs](../../src/StreamStudio.Core/Platforms/Twitch/Chat/TwitchChatParser.cs) | Declares TwitchChatParser, IrcMessage. Methods to explore: ParseChannel, ParseLine, ReadTags. |
| [TwitchChatSource.cs](../../src/StreamStudio.Core/Platforms/Twitch/Chat/TwitchChatSource.cs) | Twitch chat, read-only: an anonymous connection (no sign-in, nothing is ever sent to chat) that joins the channel in the chat settings while the chat feed wants it. It raises every message and removal as it arrives; the feed filters them and keeps the history. Declares TwitchChatOptions, TwitchChatSource. |

## src/StreamStudio.Core/Platforms/Twitch

| File | How to read it |
|---|---|
| [ITwitchAccount.cs](../../src/StreamStudio.Core/Platforms/Twitch/ITwitchAccount.cs) | Her Twitch sign-in for the viewer count and stream title (0.11.0), and alerts (0.12.0), with Stream Studio's own Client ID (or the Client ID of an app she registered herself) and Twitch's Device Code Grant Flow: no client secret, no web server, no port. Declares ITwitchScopeNeeds, ITwitchAccount. |
| [TwitchAccount.Connect.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchAccount.Connect.cs) | Declares TwitchAccount. Methods to explore: ConnectAsync, StartProblem, ForClient. |
| [TwitchAccount.Session.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchAccount.Session.cs) | Declares TwitchAccount. Methods to explore: KeepAsync, CheckAsync, RenewAsync. |
| [TwitchAccount.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchAccount.cs) | Keeps her Twitch sign-in: connects with the device code flow, checks it with Twitch when Stream Studio starts and every hour (Twitch requires that), renews it when Twitch says it has run out, and deletes it when she disconnects. Declares TwitchAccount. |
| [TwitchAccountStatus.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchAccountStatus.cs) | Her Twitch connection, for the Connect Twitch page. Never holds a token or the device code. Declares TwitchConnectProblem, TwitchAccountStatus. |
| [TwitchAlerts.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchAlerts.cs) | Listens to Twitch (EventSub) while alerts are on, Twitch is connected, she has approved what they need, and she's live on Twitch (the same live test as the viewer count), or whenever Stream Studio is open if she chose that. Declares AlertsListening, AlertsStatus, ITwitchAlerts, AlertScopeNeeds, TwitchAlerts. |
| [TwitchApi.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchApi.cs) | Twitch's official API, exactly as its docs describe it: the sign-in server (id.twitch.tv/oauth2) and Helix (api.twitch.tv/helix). Nothing else: no redirects are followed, every request has a time limit, and answers are capped. Never logs tokens, the device code or the Client ID. Declares TwitchReplyKind, TwitchReplyKindExtensions, TwitchRateLimit, TwitchReply, TwitchDeviceCode, TwitchTokens, TwitchTokenInfo, TwitchStream, TwitchChannelInfo, TwitchEventSubscription, TwitchReward, TwitchRewards, TwitchPendingRedemptions, TwitchRewardDetails, TwitchDone, TwitchWaits, TwitchSession, TwitchApi. |
| [TwitchApiOptions.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchApiOptions.cs) | Where Twitch's API is, and the limits on talking to it. Declares TwitchApiOptions. |
| [TwitchChannel.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchChannel.cs) | Her Twitch channel for the pages (0.11.0): her viewer count while she's live, and her stream title. "Live" is the sound keys' test (ISoundKeys): the stream is going out or the relay is live, plus the minute after a stop in case it's reconnecting. Declares TwitchChannel. |
| [TwitchEventSub.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchEventSub.cs) | Twitch's EventSub over a WebSocket (0.12.0), as Twitch's docs describe it: connect, wait for the welcome, let the listener subscribe within 10 seconds, treat a quiet connection (no keepalive in time) as lost, follow Twitch's reconnect message (keeping the old connection until... Declares TwitchEventSubOptions, EventSubConnection, IEventSubListener, TwitchEventSub. |
| [TwitchEventSubParser.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchEventSubParser.cs) | Reads Twitch's EventSub messages, exactly as Twitch's docs describe them. Never logs what's in them. Declares EventSubFrameKind, EventSubFrame, TwitchEventSubParser. |
| [TwitchIds.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchIds.cs) | The Client ID of an app on Twitch's developer site: Stream Studio's own, or one she registered herself. It's public, not a password. Declares TwitchClientId, TwitchLinks, TwitchNames, TwitchSecretNames. |
| [TwitchRetry.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchRetry.cs) | Asks Twitch again and again until an answer settles it, waiting between tries as each one says. Declares TwitchTry, TwitchRetry. |
| [TwitchSoundRewards.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchSoundRewards.cs) | Declares SoundRewardView, SoundRewardResult, ITwitchSoundRewards, ITwitchSoundRewardLifecycle, TwitchSoundRewards. Methods to explore: Failed, MadeButFailed, Fingerprint. |
| [TwitchStreamRecordingTitle.cs](../../src/StreamStudio.Core/Platforms/Twitch/TwitchStreamRecordingTitle.cs) | Declares TwitchStreamRecordingTitle. Methods to explore: ReadAsync. |

## src/StreamStudio.Core/Platforms/YouTube

| File | How to read it |
|---|---|
| [YouTubeAccount.cs](../../src/StreamStudio.Core/Platforms/YouTube/YouTubeAccount.cs) | Declares YouTubeAccountStatus, YouTubeAppCredentials, IYouTubeAccount, YouTubeSession, YouTubeAccount. Methods to explore: ToString, Pending, BeginConnect. |
| [YouTubeApi.cs](../../src/StreamStudio.Core/Platforms/YouTube/YouTubeApi.cs) | Declares YouTubeTokens, YouTubeApiException, YouTubeApi. Methods to explore: ToString, ExchangeAsync, RefreshAsync. |
| [YouTubeAuthorization.cs](../../src/StreamStudio.Core/Platforms/YouTube/YouTubeAuthorization.cs) | Declares YouTubeAuthorization. Methods to explore: Create, TryConsume, ToString. |
| [YouTubeBroadcast.cs](../../src/StreamStudio.Core/Platforms/YouTube/YouTubeBroadcast.cs) | Declares YouTubeBroadcast, YouTubeVideo, YouTubeChatPage. |
| [YouTubeChannel.cs](../../src/StreamStudio.Core/Platforms/YouTube/YouTubeChannel.cs) | Declares YouTubeChannel. Methods to explore: Start, OnChanged, Reconcile. |
| [YouTubeChatSource.cs](../../src/StreamStudio.Core/Platforms/YouTube/YouTubeChatSource.cs) | Declares YouTubeChatSource. Methods to explore: SetWanted, OnAccountChanged, Reconcile. |

## src/StreamStudio.Core/Presentation/Alerts

| File | How to read it |
|---|---|
| [AlertsWords.cs](../../src/StreamStudio.Core/Presentation/Alerts/AlertsWords.cs) | The Alerts page's words (0.12.0): plain, short, and never jargon. Declares AlertsChip, AlertsWords. |

## src/StreamStudio.Core/Presentation/Camera

| File | How to read it |
|---|---|
| [CameraWindowPresenter.cs](../../src/StreamStudio.Core/Presentation/Camera/CameraWindowPresenter.cs) | The words of the camera window and its page. Declares CameraWindowStatusView, CameraWindowChoiceView, CameraWindowSizeView, CameraWindowPresenter. |

## src/StreamStudio.Core/Presentation/Changes

| File | How to read it |
|---|---|
| [HistoryWords.cs](../../src/StreamStudio.Core/Presentation/Changes/HistoryWords.cs) | The words for the header Undo and Redo buttons and the change bar: plain, short, and never jargon. Declares HistoryWords. |
| [ItemMenuWords.cs](../../src/StreamStudio.Core/Presentation/Changes/ItemMenuWords.cs) | The words and shortcuts for the menu every list item shares. Declares ItemMenuWords. |

## src/StreamStudio.Core/Presentation/Chat

| File | How to read it |
|---|---|
| [ChatListView.cs](../../src/StreamStudio.Core/Presentation/Chat/ChatListView.cs) | What the chat list in the app shows. It follows new messages while she's at the newest one. Declares ChatListView. |
| [ChatOnStreamPresenter.cs](../../src/StreamStudio.Core/Presentation/Chat/ChatOnStreamPresenter.cs) | The words about chat on stream. Each picture shows only its own platform's chat, so Twitch chat stays off TikTok's picture. Where Stream Studio can't keep it off, these say so plainly before she goes live. Declares TikTokPictureKind, ChatOnStreamPresenter. |
| [ChatPanelPresenter.cs](../../src/StreamStudio.Core/Presentation/Chat/ChatPanelPresenter.cs) | The words and choices of the chat panel on the Studio page, and the Chat page's connection chip. Declares ChatNote, ChatSourceView, ChatPanelEmpty, ChatBadgeView, ChatPanelPresenter. |
| [ChatRedraw.cs](../../src/StreamStudio.Core/Presentation/Chat/ChatRedraw.cs) | Turns a burst of chat (a raid, a hype train) into at most one redraw per Interval, so a busy chat stays light on the PC. The first request after a quiet moment waits one interval too, so a burst is drawn once. Declares ChatRedraw. |
| [ChatWindowFeed.cs](../../src/StreamStudio.Core/Presentation/Chat/ChatWindowFeed.cs) | What the chat window over a game shows, kept up to date from the shared chat feed: messages from every platform and the connection line. A burst of chat is drawn once (ChatRedraw), so the window stays light while she plays. Declares ChatWindowFeed. |
| [ChatWindowMessages.cs](../../src/StreamStudio.Core/Presentation/Chat/ChatWindowMessages.cs) | The messages in the chat window over a game, from every connected platform, newest at the bottom. They stay on screen until newer ones push them out (the feed keeps the newest 100); nothing fades. Declares ChatWindowMessages. |
| [ChatWindowPresenter.cs](../../src/StreamStudio.Core/Presentation/Chat/ChatWindowPresenter.cs) | The words and choices of the chat window over a game, and of the buttons that open it. Declares ChatWindowLine, ChatWindowPart, ChatWindowPresenter. |

## src/StreamStudio.Core/Presentation/CloudLibrary

| File | How to read it |
|---|---|
| [CloudFilesModel.cs](../../src/StreamStudio.Core/Presentation/CloudLibrary/CloudFilesModel.cs) | What the Cloud files page shows and does. While the page is open the model looks at the library by itself, and always quietly: it never opens a sign-in. Declares CloudFilesPhase, CloudFilesState, CloudFilesModel. |
| [CloudFilesPresenter.cs](../../src/StreamStudio.Core/Presentation/CloudLibrary/CloudFilesPresenter.cs) | Turns what the library holds into what the Cloud files page draws: rows, folders, search and sort, and the clean-up plan. Declares CloudFolder, CloudSort, CloudFileRow, CloudClearPlan, CloudFilesPresenter. |
| [CloudFilesWords.cs](../../src/StreamStudio.Core/Presentation/CloudLibrary/CloudFilesWords.cs) | Every line the Cloud files page says, in plain words. Nothing here names a protocol, a sign-in detail or an address. Declares CloudFilesWords. |
| [SettingsTransferWords.cs](../../src/StreamStudio.Core/Presentation/CloudLibrary/SettingsTransferWords.cs) | Every line the "Your settings on another PC" card says, in plain words. Declares SettingsTransferWords. |

## src/StreamStudio.Core/Presentation

| File | How to read it |
|---|---|
| [DurationText.cs](../../src/StreamStudio.Core/Presentation/DurationText.cs) | A length of time as a clock: "0:07", "12:04" or "1:02:03". Declares DurationText. |
| [FormValues.cs](../../src/StreamStudio.Core/Presentation/FormValues.cs) | Reads what a form field sends when it changes: its text, whether a tick box is ticked, a number or one of a list's choices. Numbers are read the way the page sends them, with a "." before the decimals whatever the PC's language (number and range fields always send them so). Declares FormValues. |
| [InOrderProgress.cs](../../src/StreamStudio.Core/Presentation/InOrderProgress.cs) | Applies each report on the calling thread at once, so reports reach a model in the order they were made. Declares InOrderProgress. |
| [MenuChoice.cs](../../src/StreamStudio.Core/Presentation/MenuChoice.cs) | A line in a pop-up menu. Checked is null for plain actions. Declares MenuChoice. |
| [PageModel.cs](../../src/StreamStudio.Core/Presentation/PageModel.cs) | The base of a page model: the state a page draws (State), changed whole under the model's one lock (Gate), and Changed, raised when the page should draw again. A page copies State once at the start of each render and draws that copy. Declares PageModel. |
| [PresentationRegistration.cs](../../src/StreamStudio.Core/Presentation/PresentationRegistration.cs) | Registers the page models. A model is transient, one per component, and is disposed with it (a component that derives from OwningComponentBase&lt;TModel&gt; owns it); what must outlive a component lives in a singleton. Declares PresentationRegistration. |

## src/StreamStudio.Core/Presentation/Engine

| File | How to read it |
|---|---|
| [VideoEnginePresenter.cs](../../src/StreamStudio.Core/Presentation/Engine/VideoEnginePresenter.cs) | Words and choices for setting up and switching the video engine: the offer on Go Live, the setup page, the "what was copied" report, Settings → Video engine and the notices banner. No I/O. Declares EngineOfferView, EngineSetupAction, EngineSetupButton, EngineSetupIntroView, EngineReportGroupView, EngineReportView, VideoEngineCardView, EngineNoticeView, EngineBannerView, EngineWelcomeNoteView, VideoEnginePresenter. |
| [WelcomeImportDetector.cs](../../src/StreamStudio.Core/Presentation/Engine/WelcomeImportDetector.cs) | Declares WelcomeImportSources, WelcomeImportDetector. Methods to explore: Detect, HasObsScenes, HasStreamlabsScenes. |

## src/StreamStudio.Core/Presentation/FaceLooks

| File | How to read it |
|---|---|
| [FaceLookWords.cs](../../src/StreamStudio.Core/Presentation/FaceLooks/FaceLookWords.cs) | Plain words for makeup and touch-up: what it does, what each setting means and what happened to a saved look. Declares FaceLookWords. |
| [MagicMirrorWords.cs](../../src/StreamStudio.Core/Presentation/FaceLooks/MagicMirrorWords.cs) | Plain words for the Magic Mirror window, where makeup is tried on and adjusted. Declares MagicMirrorWords. |

## src/StreamStudio.Core/Presentation/GoLive

| File | How to read it |
|---|---|
| [GoLiveModel.cs](../../src/StreamStudio.Core/Presentation/GoLive/GoLiveModel.cs) | The Go Live page's logic: what each platform shows, the checklist, going live and stopping, and the stream keys. The page only draws it and asks for confirmations. Every change to its own state redraws the page. Declares GoLiveState, GoLiveModel. |
| [GoLivePresenter.cs](../../src/StreamStudio.Core/Presentation/GoLive/GoLivePresenter.cs) | Declares PreflightState, PreflightItem, DestinationPasteResult, VerticalEncoderNote, GoLivePresenter. Methods to explore: ConfirmGoLive, ConfirmStop, ConfirmNewKey. |
| [GoLiveWords.cs](../../src/StreamStudio.Core/Presentation/GoLive/GoLiveWords.cs) | The sentences the Go Live page builds in code (the ones that depend on what's happening). Declares GoLiveWords. |

## src/StreamStudio.Core/Presentation/Logging

| File | How to read it |
|---|---|
| [ProblemsWords.cs](../../src/StreamStudio.Core/Presentation/Logging/ProblemsWords.cs) | Plain words for "Problems and logs" in Settings and for the notice after Stream Studio closed unexpectedly. Declares ProblemsWords. |

## src/StreamStudio.Core/Presentation/News

| File | How to read it |
|---|---|
| [NewsWords.cs](../../src/StreamStudio.Core/Presentation/News/NewsWords.cs) | The News page's words (ShallotStudio in code). The help is plain. The Glomerulus lines are her show's own parody branding, and stay about kidneys, filtering and a very insistent TRUTH. Declares NewsWords. |

## src/StreamStudio.Core/Presentation/Obs

| File | How to read it |
|---|---|
| [ObsPagePresenter.cs](../../src/StreamStudio.Core/Presentation/Obs/ObsPagePresenter.cs) | Declares ObsPageChipKind, ObsStatusLine, ObsChecklistRow, ObsStepView, ObsConnectionCardState, ObsSetupActionState, ObsServerField, ObsPagePresenter. Methods to explore: StatusLine, ChecklistRows, SetupSteps. |
| [TwitchFixModel.cs](../../src/StreamStudio.Core/Presentation/Obs/TwitchFixModel.cs) | What the "old Twitch sign-in" card shows and does. Its picture is worked out again whenever OBS's files, OBS or the relay change; the state changes under one lock because those changes and the running fix arrive on different threads. Declares ITwitchFixOffer, TwitchFixOffer, TwitchFixState, TwitchFixModel. |
| [TwitchFixWords.cs](../../src/StreamStudio.Core/Presentation/Obs/TwitchFixWords.cs) | What the "old Twitch sign-in" card says while it works. Declares TwitchFixWords. |

## src/StreamStudio.Core/Presentation/Platforms

| File | How to read it |
|---|---|
| [ChannelWords.cs](../../src/StreamStudio.Core/Presentation/Platforms/ChannelWords.cs) | The words for her channel on each platform (0.11.0): her viewer count in the app and over her game, connecting Twitch, and changing her stream title. Plain and short, like the rest of the app. Declares ChannelWords. |

## src/StreamStudio.Core/Presentation/Recording

| File | How to read it |
|---|---|
| [RecordWords.cs](../../src/StreamStudio.Core/Presentation/Recording/RecordWords.cs) | Words and times for recording videos and preparing them for editing. Declares RecordWords. |
| [RecorderPresenter.cs](../../src/StreamStudio.Core/Presentation/Recording/RecorderPresenter.cs) | The words and buttons of the sound recorder (0.13.0). Declares DeviceChoice, RecorderNotice, RecorderConfirm, RecorderSourceState, RecorderState, RecorderSourceView, RecorderView, RecorderPresenter. |
| [RecordingsPickerPresenter.cs](../../src/StreamStudio.Core/Presentation/Recording/RecordingsPickerPresenter.cs) | The words and numbers of My recordings (0.14.0): the button next to Record, and the list that opens from it. It decides what is said and how a size, a length and a date read, and nothing else, so it can be checked without a window. Declares RecordingsPickerPresenter. |

## src/StreamStudio.Core/Presentation/Settings

| File | How to read it |
|---|---|
| [AppVersionText.cs](../../src/StreamStudio.Core/Presentation/Settings/AppVersionText.cs) | Declares AppVersionText. Methods to explore: Short. |
| [DiagnosticsBuilder.cs](../../src/StreamStudio.Core/Presentation/Settings/DiagnosticsBuilder.cs) | Declares DiagnosticsSnapshot, DiagnosticsBuilder. Methods to explore: Build. |
| [SettingsPageModel.cs](../../src/StreamStudio.Core/Presentation/Settings/SettingsPageModel.cs) | The Settings page's logic: the video engine card, streaming tools, streaming and app options, and the problem reports. The page only draws it and handles files, confirmations and navigation. Once the page has gone, changes to its own state are dropped. Declares SettingsPageState, ProblemsNote, EngineChoiceOutcome, SettingsPageModel. |
| [SettingsPageWords.cs](../../src/StreamStudio.Core/Presentation/Settings/SettingsPageWords.cs) | Words the Settings page builds in code, kept in one place. Declares SettingsPageWords. |

## src/StreamStudio.Core/Presentation/Shortcuts

| File | How to read it |
|---|---|
| [ShortcutsPresenter.cs](../../src/StreamStudio.Core/Presentation/Shortcuts/ShortcutsPresenter.cs) | The Shortcuts &amp; Stream Deck page, and what the go live and stop shortcuts check before they act. Declares ShortcutRowView, ShortcutSourceGroupView, ShortcutScenesView, OtherShortcutView, ShortcutsPresenter. |

## src/StreamStudio.Core/Presentation/Sounds

| File | How to read it |
|---|---|
| [SoundKeysPresenter.cs](../../src/StreamStudio.Core/Presentation/Sounds/SoundKeysPresenter.cs) | The words for her sounds' keys (0.10.0): when they work, her test, the warning for keys her game would lose, and the tray balloon when some can't be used. Shown on the Soundboard page, in the sound editor, on the Shortcuts page and in the pop-out soundboard. Declares SoundKeysPresenter. |
| [SoundProblemWords.cs](../../src/StreamStudio.Core/Presentation/Sounds/SoundProblemWords.cs) | Plain words for a sound that can't play. Declares SoundProblemWords. |
| [SoundboardWindowPresenter.cs](../../src/StreamStudio.Core/Presentation/Sounds/SoundboardWindowPresenter.cs) | The words and buttons of the pop-out soundboard (0.10.0). Declares SoundButtonView, SoundGroupView, SoundTagGroupView, SoundTagView, SoundboardTabView, SoundboardRecordingView, SoundboardWindowView, SoundboardWindowPresenter. |

## src/StreamStudio.Core/Presentation/Studio

| File | How to read it |
|---|---|
| [AddSourceModel.cs](../../src/StreamStudio.Core/Presentation/Studio/AddSourceModel.cs) | The "Add a source" window's logic: the two steps, the device lists (with the hidden helper source they need), the camera's extra choices and adding. The window only draws it, and draws again after every change that makes a new state. Declares AddSourceCamera, AddSourceState, AddSourceModel. |
| [AddSourceWords.cs](../../src/StreamStudio.Core/Presentation/Studio/AddSourceWords.cs) | What the "Add a source" window says that isn't drawn in its markup (titles, why Add it is waiting, what went wrong). Declares AddSourceWords. |
| [ArrangePresenter.cs](../../src/StreamStudio.Core/Presentation/Studio/ArrangePresenter.cs) | Turns the editor's commands into layout changes for ILayoutHistory.ChangeAsync, so every one of them can be undone, and builds its right-click menu. Locked things are never moved (but can still change places front to back). Declares ArrangeCommand, ArrangeContext, TikTokToggle, ArrangeMenuItem, FitModeChoice, ArrangePresenter. |
| [ArrangeToolsModel.cs](../../src/StreamStudio.Core/Presentation/Studio/ArrangeToolsModel.cs) | The arrange panel's logic: every change goes through the layout history one at a time, crop sliders, My layouts and the naming dialog. The panel only draws it, and draws again only when what it shows really changed. Declares ArrangeParameters, ArrangeExactField, ArrangeToolsState, ArrangeToolsModel. |
| [ArrangeToolsWords.cs](../../src/StreamStudio.Core/Presentation/Studio/ArrangeToolsWords.cs) | What the arrange panel says when it tells her what happened (the labels and hints stay in the panel). Declares ArrangeToolsWords. |
| [CameraField.cs](../../src/StreamStudio.Core/Presentation/Studio/CameraField.cs) | One of a camera's own settings as Add a source and Source settings show it: what a change to its field does to the settings. A value the field can't have changes nothing. Declares CameraField. |
| [FaceLookEditorModel.cs](../../src/StreamStudio.Core/Presentation/Studio/FaceLookEditorModel.cs) | The logic of the "Makeup and touch-up" editor: the look being edited, ready-made and saved looks, naming, sending every change to the video engine (the newest wins) and recording it in the history. The editor draws PageModel{TState}.State. Declares FaceLookFocus, FaceLookNameMode, FaceLookSavedEntry, FaceLookEditorState, FaceLookEditorModelFactory, FaceLookEditorModel. |
| [HeadphonesPickerModel.cs](../../src/StreamStudio.Core/Presentation/Studio/HeadphonesPickerModel.cs) | The headphones picker's logic: list, pick, and follow the engine when the headphones change some other way (undo or redo). The picker only draws it. Every step redraws, and once the picker has gone its changes are dropped. Declares HeadphonesPickerState, HeadphonesPickerModel. |
| [HeadphonesWords.cs](../../src/StreamStudio.Core/Presentation/Studio/HeadphonesWords.cs) | The sentences the headphones picker shows. Declares HeadphonesWords. |
| [SavedLibraryModel.cs](../../src/StreamStudio.Core/Presentation/Studio/SavedLibraryModel.cs) | The names in "My layouts" and "My looks": what's wrong with the one she typed, which saved one it would replace, and a free one to suggest. Names are kept the way cleanName writes them, unique ignoring case. Declares SavedPick, SavedMenu, SavedNameWords, SavedLibraryModel. |
| [SourceSettingsModel.cs](../../src/StreamStudio.Core/Presentation/Studio/SourceSettingsModel.cs) | A source's settings window's logic: loading the form from the engine, the device lists, the edits and saving them as one undoable change. The window only draws it, and draws again after every change that makes a new state. Declares SourceSettingsState, SourceSettingsModel. |
| [SourceSettingsWords.cs](../../src/StreamStudio.Core/Presentation/Studio/SourceSettingsWords.cs) | What a source's settings window says that isn't drawn in its markup (what went wrong, why Save is waiting, notes). Declares SourceSettingsWords. |
| [StudioPresenter.cs](../../src/StreamStudio.Core/Presentation/Studio/StudioPresenter.cs) | Declares StudioTone, NavPillView, LiveBadgeView, ConfirmView, ItemBadge, ObsBannerAction, ObsBannerView, EnginePillView, SourceTypeChoice, LayoutChoice, QualityPlanView, TwitchFixView, ObsBackgroundView, OverlayOfferView, WhatsNewView, StudioPresenter. Methods to explore: NavPill, LiveBadge, SceneTileStatus. |

## src/StreamStudio.Core/Presentation/Tools

| File | How to read it |
|---|---|
| [StageEditorMath.cs](../../src/StreamStudio.Core/Presentation/Tools/StageEditorMath.cs) | Pure geometry and small editing helpers used by the stage editor and tools pages. Declares StageEditorMath, SnapGuide, SnapResult, StageLabelPlacement. |
| [StageItems.cs](../../src/StreamStudio.Core/Presentation/Tools/StageItems.cs) | Reads and changes the positions of stickers, goals, timers, texts and the chat box in a StudioState. Stickers, goals, timers and texts share the overlay's item layer and are ordered by LayoutBox.Z; the chat box is drawn on its own layer above them. Declares StageItemKind, StageItemRef, StageItem, StageItems, SafeZone. |
| [StagePlacement.cs](../../src/StreamStudio.Core/Presentation/Tools/StagePlacement.cs) | Declares StagePosition, StagePlacement. Methods to explore: Place, CurrentPosition, Clamp. |
| [StudioItemKinds.cs](../../src/StreamStudio.Core/Presentation/Tools/StudioItemKinds.cs) | The kinds of things the studio pages list, and how each one differs from the rest. Declares StudioItemKinds. |
| [StudioItemList.cs](../../src/StreamStudio.Core/Presentation/Tools/StudioItemList.cs) | One list of things on a studio page (goals, timers, texts, stickers, screens, sounds): adding, picking, changing, copying, moving and deleting them, each one change she can undo. Declares StudioItemKind, StudioItemList, StageItemList. |

## src/StreamStudio.Core/Presentation/Widgets

| File | How to read it |
|---|---|
| [WidgetStyle.cs](../../src/StreamStudio.Core/Presentation/Widgets/WidgetStyle.cs) | Declares WidgetStyle. Methods to explore: ColorFromCss, OpacityFromCss, Background. |
| [WidgetsPresentation.cs](../../src/StreamStudio.Core/Presentation/Widgets/WidgetsPresentation.cs) | Declares GoalTemplate, GoalPresentation, TextTemplate, TextWidgetTemplates, TimerPresentation, TwitchChannelNames. Methods to explore: Create, Percent, ProgressText. |

## src/StreamStudio.Core/Processes

| File | How to read it |
|---|---|
| [HelperProcesses.cs](../../src/StreamStudio.Core/Processes/HelperProcesses.cs) | Every helper program Stream Studio starts (the video engine and the browser helpers it starts, MediaMTX, FFmpeg and the quick tool checks) joins one Windows job that ends them all the moment Stream Studio ends, however it ends. Declares HelperProcesses. |
| [HelperSweep.cs](../../src/StreamStudio.Core/Processes/HelperSweep.cs) | Ends helper programs an earlier Stream Studio left running (for example after it was ended in Task Manager). Declares MarkedProcess, HelperMarker, HelperSweepOutcome, HelperSweepResult, HelperSweep. |
| [ProcessIdentity.cs](../../src/StreamStudio.Core/Processes/ProcessIdentity.cs) | Exactly which process something is: Windows reuses process ids, so a process is only "the same one" when its id, the moment it started and the program it runs all match. Declares ProcessIdentity, IProcessInspector. |
| [ProcessKill.cs](../../src/StreamStudio.Core/Processes/ProcessKill.cs) | Ending a program and every program it started, when it may already have gone. Declares ProcessKill. |
| [ToolRunner.cs](../../src/StreamStudio.Core/Processes/ToolRunner.cs) | Declares ToolCancel, ToolRun, ToolRunResult, IToolRunner, ToolRunner. Methods to explore: RunAsync, EndAsync. |
| [Win32ProcessInspector.cs](../../src/StreamStudio.Core/Processes/Win32ProcessInspector.cs) | Declares Win32ProcessInspector. Methods to explore: Identify, TryEnd, Read. |

## src/StreamStudio.Core/Recording

| File | How to read it |
|---|---|
| [ClipPhrase.cs](../../src/StreamStudio.Core/Recording/ClipPhrase.cs) | Declares ClipPhrase. Methods to explore: Matches. |
| [CommentaryEdit.cs](../../src/StreamStudio.Core/Recording/CommentaryEdit.cs) | How to prepare a commentary video for editing. Declares CommentaryEditOptions, EditSegment, CommentaryEditPlan, ICommentaryEditPlanner, CommentaryCuts, CommentaryEditPlanner. |
| [FragmentIndex.cs](../../src/StreamStudio.Core/Recording/FragmentIndex.cs) | What earlier clips learned about one recording that's still being written, so the next clip only reads the boxes added since. Fragments older than any later clip can start at are dropped, so it only holds the last few minutes. Declares FragmentIndex. |
| [FragmentedMp4.cs](../../src/StreamStudio.Core/Recording/FragmentedMp4.cs) | Freezes only complete movie fragments near the end, without copying an hours-long recording. Declares FragmentedMp4. |
| [IRecordingLibrary.cs](../../src/StreamStudio.Core/Recording/IRecordingLibrary.cs) | My recordings: every sound she records and keeps, in one place that every page's Record button can use (0.14.0). There is one of these for the whole app. Declares RecordingProblem, RecordingSource, SavedRecording, RecordingResult, RecordingUse, RecordingAudio, ImportCandidate, ImportOutcome, IRecordingLibrary. |
| [IRecordingPlayer.cs](../../src/StreamStudio.Core/Recording/IRecordingPlayer.cs) | The Play and Stop buttons in My recordings. One recording plays at a time, for the whole app: starting another ends the first. Nothing here throws: a recording that can't be played comes back as a problem to show in plain words. Declares IRecordingOutput, IRecordingPlayer. |
| [IStreamRecording.cs](../../src/StreamStudio.Core/Recording/IStreamRecording.cs) | Declares StreamRecordingPhase, StreamRecordingStatus, StreamClipResult, StreamRecordingFile, IStreamRecordingTitle, IStreamRecording. |
| [LibraryEntry.cs](../../src/StreamStudio.Core/Recording/LibraryEntry.cs) | One sound in the list. Declares LibraryEntry. |
| [OfflineRecording.cs](../../src/StreamStudio.Core/Recording/OfflineRecording.cs) | Declares OfflineRecordingStatus, IOfflineRecording, OfflineRecordingVoices, OfflineRecording. Methods to explore: Names, StartAsync, StopAsync. |
| [RecordedSound.cs](../../src/StreamStudio.Core/Recording/RecordedSound.cs) | A sound she recorded and saved: a WAV file in a temporary folder, waiting to be imported (which copies it into her library). Call Discard once it has been imported, or if it isn't going to be. Declares RecordedSound. |
| [RecordingDetails.cs](../../src/StreamStudio.Core/Recording/RecordingDetails.cs) | What Stream Studio knows about a video it recorded, kept beside it as "&lt;video&gt;.mp4.streamstudio.json": whether the file has a voice-only second sound track, and the moments she marked (seconds into the video). Declares RecordingDetails. |
| [RecordingImporter.cs](../../src/StreamStudio.Core/Recording/RecordingImporter.cs) | Brings sound files from the soundboard into My recordings. Declares RecordingImporter. |
| [RecordingIndex.cs](../../src/StreamStudio.Core/Recording/RecordingIndex.cs) | What My recordings writes to its list on the drive. Nothing in it is trusted when it is read back: every id, name, date and number is checked before it is used. Declares RecordingIndexFile, RecordingIndexEntry, RecordingFiles. |
| [RecordingIndexStore.cs](../../src/StreamStudio.Core/Recording/RecordingIndexStore.cs) | Keeps My recordings' list: what is in memory, what is saved beside the sounds, and what is found again when the list is damaged. All of it is guarded by Gate. Declares RecordingIndexStore. |
| [RecordingLibrary.cs](../../src/StreamStudio.Core/Recording/RecordingLibrary.cs) | My recordings (0.14.0): every sound she records and keeps, in one folder (%APPDATA%\\StreamStudio\\recordings) with a small list beside them. One of these serves the whole app, so a sound recorded on one page can be used on any other. Declares RecordingLibrary. |
| [RecordingNames.cs](../../src/StreamStudio.Core/Recording/RecordingNames.cs) | Safe names for recorded sounds, streams and clips. Declares RecordingNames. |
| [RecordingPlayer.cs](../../src/StreamStudio.Core/Recording/RecordingPlayer.cs) | Plays recordings for the picker (0.14.0): one at a time, ending the first when another starts. Declares RecordingPlayer. |
| [RecordingReview.cs](../../src/StreamStudio.Core/Recording/RecordingReview.cs) | Where a recording starts and stops being worth keeping: the quiet before and after it is cut off. Declares TrimSuggestion. |
| [RecordingStorage.cs](../../src/StreamStudio.Core/Recording/RecordingStorage.cs) | Declares RecordingStorage, RecordingCleanupResult. Methods to explore: MarkCompleted, Cleanup, CheckFreeSpace. |
| [RecordingTimeline.cs](../../src/StreamStudio.Core/Recording/RecordingTimeline.cs) | The recording itself: everything the recorder heard, at 48,000 a second in stereo, with each source added in at the moment it was heard. Declares RecordingTimeline. |
| [StreamRecording.cs](../../src/StreamStudio.Core/Recording/StreamRecording.cs) | Declares StreamRecording. Methods to explore: StartAsync, StopAsync, StopCoreAsync. |

## src/StreamStudio.Core/Relay

| File | How to read it |
|---|---|
| [DestinationUrl.cs](../../src/StreamStudio.Core/Relay/DestinationUrl.cs) | Declares DestinationUrlResult, PastedDestinationParts, ServerSecurity, DestinationUrl. Methods to explore: Ok, Fail, Clean. |
| [FfmpegArgs.cs](../../src/StreamStudio.Core/Relay/FfmpegArgs.cs) | Declares FfmpegDestinationPlan, FfmpegArgs. Methods to explore: Build, BuildVerticalCopy, IsSecureTarget. |
| [IRelayEngine.cs](../../src/StreamStudio.Core/Relay/IRelayEngine.cs) | The built-in relay: MediaMTX ingest on 127.0.0.1 (OBS publishes once) and one FFmpeg per enabled destination. Destinations start automatically when OBS starts publishing, using a snapshot of the settings and keys taken at that moment, and stop when OBS stops. Declares RelayPhase, DestinationPhase, DestinationStatus, IngestInfo, RelayStatus, BandwidthEstimate, EncoderInfo, IRelayEngine. |
| [LanIngest.cs](../../src/StreamStudio.Core/Relay/LanIngest.cs) | "Allow OBS on another PC": which computers may send her picture to Stream Studio. Only this PC and her other PC are let in (the PC Stream Studio controls OBS on, and the one she names in Settings), and nobody can push off a picture that's already arriving. Declares LanLookup, LanIngestStatus, LanIngest. |
| [MediaMtxApi.cs](../../src/StreamStudio.Core/Relay/MediaMtxApi.cs) | Declares IMediaMtxApi, MediaMtxApiExtensions, MediaMtxApi. Methods to explore: GetLiveAsync, GetPathAsync, SetUsersAsync. |
| [MediaMtxConfig.cs](../../src/StreamStudio.Core/Relay/MediaMtxConfig.cs) | Declares MediaMtxRuntimeSecrets, MediaMtxConfigDocument, MediaMtxIngestOptions, MediaMtxConfig. Methods to explore: From, Create, UsersJson. |
| [ProcessAbstractions.cs](../../src/StreamStudio.Core/Relay/ProcessAbstractions.cs) | Declares IProcessLauncher, IChildProcess, ProcessLauncher. Methods to explore: Start, StartInPlace, ProcessChild. |
| [RelayEngine.Supervisor.cs](../../src/StreamStudio.Core/Relay/RelayEngine.Supervisor.cs) | Declares RelayEngine. |
| [RelayEngine.VerticalPicture.cs](../../src/StreamStudio.Core/Relay/RelayEngine.VerticalPicture.cs) | TikTok's own picture. With the built-in engine, the engine makes the vertical picture from her TikTok layout and sends it to the relay next to the normal one, and TikTok gets it as it is. It takes the encoder the relay's re-encode used before, so it adds none. Declares RelayEngine. |
| [RelayEngine.cs](../../src/StreamStudio.Core/Relay/RelayEngine.cs) | Declares RelayEngine. Methods to explore: StartAsync, StopAsync, StartMediaMtxCoreAsync. |
| [RelayParsing.cs](../../src/StreamStudio.Core/Relay/RelayParsing.cs) | Declares FfmpegProgress, FfmpegProgressParser, RelayErrorMapper, DestinationSettingsSnapshot. Methods to explore: AddLine, ParseTime, ParseSpeed. |
| [RelayRegistration.cs](../../src/StreamStudio.Core/Relay/RelayRegistration.cs) | Declares RelayRegistration. Methods to explore: AddStreamStudioRelay. |
| [SecureConnectionCheck.cs](../../src/StreamStudio.Core/Relay/SecureConnectionCheck.cs) | Declares SecureConnectionOutcome, SecureConnectionResult, ISecureConnectionCheck, WindowsSecureConnectionCheck. Methods to explore: CheckAsync. |
| [TrustedRootsFile.cs](../../src/StreamStudio.Core/Relay/TrustedRootsFile.cs) | The certificate authorities the relay's FFmpeg trusts for secure connections to the platforms. Declares ITrustedRootsFile, WindowsTrustedRootsFile. |
| [VerticalPicture.cs](../../src/StreamStudio.Core/Relay/VerticalPicture.cs) | TikTok's own picture, which the built-in engine makes from her TikTok layout and sends to the local relay next to the normal one. The relay forwards it as it is, instead of re-encoding the middle of the normal picture. Declares VerticalPicturePlan, IVerticalPictureEngine, VerticalPictureLink. |

## src/StreamStudio.Core/Relay/Native

| File | How to read it |
|---|---|
| [JobObject.cs](../../src/StreamStudio.Core/Relay/Native/JobObject.cs) | Declares JobObject. Methods to explore: Assign, TryAssign, TryGetAccounting. |
| [KeepAwakeRequest.cs](../../src/StreamStudio.Core/Relay/Native/KeepAwakeRequest.cs) | Declares KeepAwakeRequest. Methods to explore: SetActive, Dispose, PowerCreateRequest. |

## src/StreamStudio.Core/Security

| File | How to read it |
|---|---|
| [ISecretRegistry.cs](../../src/StreamStudio.Core/Security/ISecretRegistry.cs) | Collects every secret value (stream keys, publish key, generated passwords, OBS password) so that log output, error messages and diagnostics can be masked. Implemented by the secret masker. Declares ISecretRegistry. |
| [ISecretStore.cs](../../src/StreamStudio.Core/Security/ISecretStore.cs) | secrets.dat: named secret values (sign-in token caches, stream keys, publish key, OBS password, overlay token, OBS backup), encrypted at rest with DPAPI (CurrentUser). Every value is registered with ISecretRegistry on load and on set, so it is masked everywhere. Thread-safe. Declares ISecretStore, ISecretMasker. |
| [MaskingRegistration.cs](../../src/StreamStudio.Core/Security/MaskingRegistration.cs) | Declares MaskingRegistration. Methods to explore: AddStreamStudioMasking. |
| [SecretMasker.cs](../../src/StreamStudio.Core/Security/SecretMasker.cs) | Declares SecretMasker. Methods to explore: Register, Mask, MaskProfile. |
| [SecretStore.cs](../../src/StreamStudio.Core/Security/SecretStore.cs) | Declares SecretStore. Methods to explore: Get, Has, Snapshot. |

## src/StreamStudio.Core/Settings

| File | How to read it |
|---|---|
| [AppSettings.cs](../../src/StreamStudio.Core/Settings/AppSettings.cs) | Everything in settings.json. Stream keys and passwords are NOT stored here (see SecretNames). Declares ThemePreference, CloseWindowAction, DestinationKind, DestinationMode, VerticalPreset, EncoderPreference, VideoEngineKind, VideoEngineSettings, AppSettings, ProblemReportSettings, SceneGroup, EditorSettings, ChatPanelSettings, IPopOutWindowSettings, ChatWindowSettings, SoundboardWindowSettings, CameraWindowSettings, RecorderSettings, HotkeySettings, WindowPlacement, RelaySettings, DestinationSettings, OverlaySettings, ObsSettings, BuiltInEngineSettings, ToolsSettings, SecretNames. |
| [ISettingsService.cs](../../src/StreamStudio.Core/Settings/ISettingsService.cs) | Owns settings.json. IStateSource{TState}.Current is an immutable snapshot (never modify it); every update clones, applies the change, saves atomically and then raises Common.INotifyChanged.Changed. Declares ISettingsService. |
| [SettingsService.cs](../../src/StreamStudio.Core/Settings/SettingsService.cs) | settings.json: each change is written straight away, before listeners hear about it. Declares SettingsService. |
| [StreamRecordingSettings.cs](../../src/StreamStudio.Core/Settings/StreamRecordingSettings.cs) | Declares StreamRecordingSettings. Methods to explore: IsValidClipWindow, TryNormalizeVoiceClipPhrase, VoiceClipPhraseOrDefault. |
| [TwitchAccountSettings.cs](../../src/StreamStudio.Core/Settings/TwitchAccountSettings.cs) | Her Twitch connection for the viewer count, stream title and alerts (0.11.0): the Client ID she connects with (Stream Studio's own Twitch app, or the app she registered herself), and who she connected as. A Client ID isn't a password. Declares TwitchAccountSettings. |

## src/StreamStudio.Core/SettingsTransfer

| File | How to read it |
|---|---|
| [PendingSettingsRestore.cs](../../src/StreamStudio.Core/SettingsTransfer/PendingSettingsRestore.cs) | Swaps settings brought from another PC in for this PC's, when Stream Studio opens and before anything reads them. This PC's files are moved to a dated folder in settings-backups first, so nothing is lost; if any step fails, everything is put back as it was. Declares SettingsRestoreResult, PendingSettingsRestore. |
| [SettingsCipher.cs](../../src/StreamStudio.Core/SettingsTransfer/SettingsCipher.cs) | Locks a settings copy with a password, so the cloud library only ever holds bytes nobody can read without it. The key comes from the password with PBKDF2-SHA256 and a random salt. Declares SettingsPasswordException, SettingsCipher. |
| [SettingsPackage.cs](../../src/StreamStudio.Core/SettingsTransfer/SettingsPackage.cs) | What a settings copy holds and how it's made portable. The copy is a zip with the manifest, the secrets (stream keys and sign-ins, in plain text because the whole zip is locked with the password) and the files below, all relative to the roaming folder. Declares SettingsManifest, SettingsPackage, SettingsPathRoots. |
| [SettingsTransferService.cs](../../src/StreamStudio.Core/SettingsTransfer/SettingsTransferService.cs) | Puts a password-locked copy of this PC's settings in the cloud library, and brings a copy from another PC here. Declares SettingsTransferStatus, SettingsTransferService. |

## src/StreamStudio.Core/Shallot

| File | How to read it |
|---|---|
| [IShallotService.cs](../../src/StreamStudio.Core/Shallot/IShallotService.cs) | Declares IShallotService, ShallotTakeSavedEventArgs. |
| [ShallotBroadcast.cs](../../src/StreamStudio.Core/Shallot/ShallotBroadcast.cs) | Copies only public graphics fields, and the theme's look, into the normal overlay model. Teleprompter scripts never enter this path. Declares ShallotBroadcast. |
| [ShallotLibraryEdits.cs](../../src/StreamStudio.Core/Shallot/ShallotLibraryEdits.cs) | Declares ShallotEditionEdits, ShallotScriptEdits. Methods to explore: Add, Activate, SynchronizeActiveView. |
| [ShallotModels.cs](../../src/StreamStudio.Core/Shallot/ShallotModels.cs) | The editorial job of one item in a news rundown. Declares ShallotSegmentKind, ShallotMode, ShallotRundownType, ShallotRundownTypes, ShallotScriptSection, ShallotScript, ShallotEdition, ShallotRundownItem, ShallotGraphics, ShallotPrompter, ShallotState, ShallotRecordingAssociation. |
| [ShallotRundownEdits.cs](../../src/StreamStudio.Core/Shallot/ShallotRundownEdits.cs) | Declares ShallotRundownEdits. Methods to explore: RemoveFrom. |
| [ShallotService.cs](../../src/StreamStudio.Core/Shallot/ShallotService.cs) | shallot.json: a burst of changes is written once, half a second after the last one. Declares ShallotService. |
| [ShallotThemes.cs](../../src/StreamStudio.Core/Shallot/ShallotThemes.cs) | Declares ShallotGraphicLook, ShallotTheme, ShallotThemes. Methods to explore: NewStyle, ApplyTo, Find. |

## src/StreamStudio.Core/SharedLibrary

| File | How to read it |
|---|---|
| [CreatorLibraryContract.cs](../../src/StreamStudio.Core/SharedLibrary/CreatorLibraryContract.cs) | An editor-owned project document plus the immutable library versions on which it depends. Declares CreatorLibraryProjectRevision, CreatorLibraryEditor, CreatorLibraryAssetReference, CreatorLibraryAsset, CreatorLibraryMedia, CreatorLibraryAssetKind, CreatorLibraryAssetRole, CreatorLibraryProblem, CreatorLibraryValidationProblem, CreatorLibraryJson. |

## src/StreamStudio.Core/Shell

| File | How to read it |
|---|---|
| [BlazorWebViewInternals.cs](../../src/StreamStudio.Core/Shell/BlazorWebViewInternals.cs) | The names of the private parts of the BlazorWebView package that the app reaches into, to take the control's own new-window handler off the browser. Declares BlazorWebViewInternals. |
| [ChatWindowDrag.cs](../../src/StreamStudio.Core/Shell/ChatWindowDrag.cs) | Where the chat window goes while she drags it, in screen pixels. Declares ChatWindowDrag. |
| [CloseQuestions.cs](../../src/StreamStudio.Core/Shell/CloseQuestions.cs) | Asks what the window's X should do: once after the update (quit or keep running in the tray), and every time while live. The question shows inside the window. Declares CloseQuestion, CloseQuestionResult, CloseQuestions. |
| [ExitWatchdog.cs](../../src/StreamStudio.Core/Shell/ExitWatchdog.cs) | Makes sure Stream Studio really ends once it's done. Once armed, it waits on a thread of its own (not the window's, and not the shared thread pool, either of which may be what's stuck) and, if it isn't disarmed in time, calls its expired action, which ends the process. Declares ExitWatchdog. |
| [ExternalUrlPolicy.cs](../../src/StreamStudio.Core/Shell/ExternalUrlPolicy.cs) | Declares ExternalUrlPolicy. Methods to explore: ParseAllowed. |
| [IMagicMirrorWindow.cs](../../src/StreamStudio.Core/Shell/IMagicMirrorWindow.cs) | The Magic Mirror: its own window, where makeup is tried on a camera and adjusted. Declares IMagicMirrorWindow. |
| [PageSandbox.cs](../../src/StreamStudio.Core/Shell/PageSandbox.cs) | The sandbox the app's page is served with. Nothing on the page ever opens a window of its own: an address only leaves the window through the link policy (ExternalUrlPolicy), so the sandbox leaves out allow-popups and the browser itself refuses every request for a new window,... Declares PageSandbox. |
| [PopOutWindowController.cs](../../src/StreamStudio.Core/Shell/PopOutWindowController.cs) | What a pop-out window does, apart from drawing it: it opens and closes, remembers for next time whether it was open, opens again at start when it was, and closes with Stream Studio. Declares IPopOutWindow, IPopOutWindowHost, IRestorableWindow, PopOutWindowController. |
| [QuitDecisions.cs](../../src/StreamStudio.Core/Shell/QuitDecisions.cs) | What clicking the window's X (or Alt+F4, or "Close window" on the taskbar) does next. Declares CloseButtonStep, CloseButtonAnswer, CloseButtonPolicy, QuitReason, QuitPlan, SingleInstanceSignal, RelaunchOutcome, RelaunchWait. |
| [RestorableWindowRegistration.cs](../../src/StreamStudio.Core/Shell/RestorableWindowRegistration.cs) | Declares RestorableWindowRegistration. Methods to explore: AddRestorableWindow, Listed. |
| [RunKeyCommand.cs](../../src/StreamStudio.Core/Shell/RunKeyCommand.cs) | Declares RunKeyCommand. Methods to explore: Format, ResolveLaunchExe, InstallRootFor. |
| [SingleInstanceNames.cs](../../src/StreamStudio.Core/Shell/SingleInstanceNames.cs) | Declares SingleInstanceNames. Methods to explore: ForRoamingRoot, ShowEventForMutex, ShownEventForMutex. |
| [StallWatch.cs](../../src/StreamStudio.Core/Shell/StallWatch.cs) | Notices when the window stops answering (Windows calls it "Not responding" after five seconds) and when it answers again, so the log can say when a freeze happened and how long it lasted. Declares StallCheck, StallWatch. |
| [StudioActivity.cs](../../src/StreamStudio.Core/Shell/StudioActivity.cs) | Busy while the stream is live, her own OBS is streaming, or a recording is being made (here, or on the Record page). Declares StudioBusy, IStudioActivity, IStudioActivityGate, IStudioStartBlock, StudioActivity, PendingStart. |
| [WebViewBrowserArguments.cs](../../src/StreamStudio.Core/Shell/WebViewBrowserArguments.cs) | Declares WebViewBrowserArguments. Methods to explore: Build. |
| [WebViewRuntimeAvailability.cs](../../src/StreamStudio.Core/Shell/WebViewRuntimeAvailability.cs) | Declares WebViewRuntimeAvailability. Methods to explore: IsAvailable. |
| [WindowPlacementMath.cs](../../src/StreamStudio.Core/Shell/WindowPlacementMath.cs) | Declares ScreenBounds, PixelRect, WindowPlacementMath. Methods to explore: Clamp, ChatWindow, SoundboardWindow. |

## src/StreamStudio.Core/Sounds/Recorder

| File | How to read it |
|---|---|
| [AudioFormat.cs](../../src/StreamStudio.Core/Sounds/Recorder/AudioFormat.cs) | How a device hands over its sound: how often, how many channels, and what each sample looks like. Declares CaptureFormat, AudioConverter. |
| [AudioInput.cs](../../src/StreamStudio.Core/Sounds/Recorder/AudioInput.cs) | What the recorder listens to. Declares RecorderSource, AudioInputProblem, AudioInputException, AudioDeviceInfo, IAudioDeviceCatalog, IAudioInput, IAudioInputFactory. |
| [RecorderSession.cs](../../src/StreamStudio.Core/Sounds/Recorder/RecorderSession.cs) | One go at recording a sound (0.13.0): listen to a microphone, the speakers or both, record up to a minute of what's heard, trim it, and save it as a WAV file. Declares RecorderPhase, RecorderSession. |
| [SoundRecorder.cs](../../src/StreamStudio.Core/Sounds/Recorder/SoundRecorder.cs) | The recorder: one window at a time, listening to the devices she chose last time. What she records is kept in a temporary folder until the page has added it to her library, and a copy is kept in My recordings for good (0.14.0). Declares ISoundRecorder, IRecorderWindowHost, SoundRecorder. |
| [SoundTrimRenderer.cs](../../src/StreamStudio.Core/Sounds/Recorder/SoundTrimRenderer.cs) | Renders a file consumer's selection without modifying the original sound. Declares SoundTrimRenderer. |
| [SoundboardImporter.cs](../../src/StreamStudio.Core/Sounds/Recorder/SoundboardImporter.cs) | Finds the sound files on her soundboards. It only ever reads: the studio settings are not written to (there is no way to from here), and nothing in the media folder is changed, moved or deleted. Declares ISoundboardImporter, SoundboardImporter. |
| [SoundboardSoundFiles.cs](../../src/StreamStudio.Core/Sounds/Recorder/SoundboardSoundFiles.cs) | Resolves soundboard media ids without ever changing the soundboards or following a path supplied by saved state. Declares SoundboardSoundFile, SoundboardSoundSnapshot, SoundboardSoundFiles. |

## src/StreamStudio.Core/Sounds

| File | How to read it |
|---|---|
| [SoundboardGroupPicker.cs](../../src/StreamStudio.Core/Sounds/SoundboardGroupPicker.cs) | A recording's optional destination on one soundboard. A new group can be made without leaving the recorder. Declares SoundboardGroupPicker. |
| [SoundboardSounds.cs](../../src/StreamStudio.Core/Sounds/SoundboardSounds.cs) | Defaults shared by the soundboard page and pop-out when a sound is added. Declares SoundboardSounds. |
| [SoundboardWindow.cs](../../src/StreamStudio.Core/Sounds/SoundboardWindow.cs) | The pop-out soundboard (0.10.0): her sound buttons in a small window that stays on top of a game. Clicking a sound plays it the same way the Soundboard page does, without taking the keyboard from the game. INotifyChanged.Changed is raised on any thread when it opens or closes. Declares ISoundboardWindow, ISoundboardWindowHost, SoundboardWindowController. |
| [SoundboardWindowModel.cs](../../src/StreamStudio.Core/Sounds/SoundboardWindowModel.cs) | What the open pop-out soundboard shows and does. It works out what to show again only when something it shows changed (her sounds, sound keys, sound recorder or local video recording), and says so only when the result is different, so the window only redraws then. Declares SoundboardWindowModel. |

## src/StreamStudio.Core/Storage

| File | How to read it |
|---|---|
| [AppPaths.cs](../../src/StreamStudio.Core/Storage/AppPaths.cs) | Where Stream Studio keeps its files. Roaming (%APPDATA%\\StreamStudio): settings.json, studio.json, shallot.json, layouts.json, face-looks.json, secrets.dat, media\\, recordings\\, obs-backups\\, obs-pictures\\, engine\\, settings-backups\\, settings-restore\\ (kept on uninstall). Declares AppPaths. |
| [AtomicFile.cs](../../src/StreamStudio.Core/Storage/AtomicFile.cs) | Writes a file in one step: the new content goes to a temporary file beside it, then replaces the old one, so a crash or a reader never sees half a file. Declares AtomicFile. |
| [EmoteExporter.cs](../../src/StreamStudio.Core/Storage/EmoteExporter.cs) | Declares IEmoteExporter, EmoteExportResult, EmoteRules, EmoteExporter. Methods to explore: Fail, IsGif, IsPng. |
| [IMediaLibrary.cs](../../src/StreamStudio.Core/Storage/IMediaLibrary.cs) | The media library (%APPDATA%\\StreamStudio\\media). Imports are validated by content (magic bytes), size-limited and stored under a new random id (see MediaIds); original file names are never used as paths. Declares IMediaLibrary, MediaImportResult, MediaUrls. |
| [IStateStore.cs](../../src/StreamStudio.Core/Storage/IStateStore.cs) | One saved state, kept whole (settings, the studio, ShallotStudio). Update applies a change to a copy of IStateSource{TState}.Current, saves it, publishes the copy as the new snapshot and then raises INotifyChanged.Changed. Thread-safe. Declares IStateSource, IStateStore. |
| [JsonFile.cs](../../src/StreamStudio.Core/Storage/JsonFile.cs) | Declares JsonLoadResult, JsonFile. Methods to explore: Load, Save, TryRead. |
| [JsonStateStore.cs](../../src/StreamStudio.Core/Storage/JsonStateStore.cs) | One state kept whole in a JSON file (settings.json, studio.json, shallot.json). It is loaded once, with JsonFile's backup and damaged-file recovery. Declares StateFile, StoreRecording, JsonStateStore. |
| [MediaIds.cs](../../src/StreamStudio.Core/Storage/MediaIds.cs) | Media library naming. Every imported file is stored in AppPaths.MediaDir as "&lt;32 lowercase hex&gt;.&lt;ext&gt;"; that file name is the media id used by the studio model and the overlay's /media/&lt;id&gt; endpoint. Anything that doesn't match IsValid must be rejected. Declares MediaIds. |
| [MediaLibrary.cs](../../src/StreamStudio.Core/Storage/MediaLibrary.cs) | Declares MediaLibrary, MediaCleanupHostedService, MediaSniff, MediaSniffer, MediaReferences. Methods to explore: ImportFileAsync, ImportAsync, GetPath. |
| [NamedItemLibrary.cs](../../src/StreamStudio.Core/Storage/NamedItemLibrary.cs) | A list of things kept by name in one JSON file that stays on uninstall ("My layouts", "My looks"). Names are unique, ignoring case; a removed item can be put back where it was; at most a set number of names can be saved. Declares INamedItem, INamedItemLibrary, NamedItemLibrary. |
| [PathGuard.cs](../../src/StreamStudio.Core/Storage/PathGuard.cs) | Checks that a path stays inside the folder it should, so a name can't climb out of it with .. . Declares PathGuard. |
| [SavePolicy.cs](../../src/StreamStudio.Core/Storage/SavePolicy.cs) | When a JsonStateStore{TState} writes its file. Immediate writes each change before listeners hear about it (settings). Debounced writes a burst of changes once, half a second after the last one and one write at a time, and flushing writes them at once (the studio, ShallotStudio). Declares SavePolicy. |
| [StorageRegistration.cs](../../src/StreamStudio.Core/Storage/StorageRegistration.cs) | Declares StorageRegistration. Methods to explore: AddStreamStudioStorage, AddSettings, AddStudioAndLayouts. |
| [StoreFlushService.cs](../../src/StreamStudio.Core/Storage/StoreFlushService.cs) | Writes a store's waiting changes when the app stops, so quitting can't lose them. Declares IFlushableStore, StoreFlushService. |

## src/StreamStudio.Core

| File | How to read it |
|---|---|
| [StreamStudio.Core.csproj](../../src/StreamStudio.Core/StreamStudio.Core.csproj) | Build definition for StreamStudio.Core. References: StreamStudio.CloudLibrary.Contracts.csproj, StreamStudio.Engine.Contracts.csproj. |
| [StudioJson.cs](../../src/StreamStudio.Core/StudioJson.cs) | Shared JSON settings: camelCase names and enums as camelCase strings, for files and the overlay wire format alike. Declares StudioJson. |

## src/StreamStudio.Core/Studio

| File | How to read it |
|---|---|
| [IStudioService.cs](../../src/StreamStudio.Core/Studio/IStudioService.cs) | Write side of the studio model (studio.json). Update(string, Action{StudioState}) clones IStateSource{TState}.Current, applies the change to the clone, saves it (debounced, atomic), publishes the clone as the new snapshot and raises Changed. Thread-safe. Declares IStudioService, StudioAreas, IStudioEvents, IConfirmedSoundPlayback, IOverlayInfo. |
| [IStudioStateProvider.cs](../../src/StreamStudio.Core/Studio/IStudioStateProvider.cs) | Read side of the studio model. Its IStateSource{TState}.Current snapshot is never changed in place. INotifyChanged.Changed is raised with it, for listeners that don't need to know the area. Declares IStudioStateProvider, StudioChangedEventArgs, IStreamRuntimeInfo. |
| [ListMoves.cs](../../src/StreamStudio.Core/Studio/ListMoves.cs) | Moves one item up or down in a saved list. The list's order is recorded by the history as one change. Declares ListMoves. |
| [ListSelection.cs](../../src/StreamStudio.Core/Studio/ListSelection.cs) | A list where null means "everything", such as the scenes or the social media accounts a text is shown for. Declares ListSelection. |
| [SceneVisibility.cs](../../src/StreamStudio.Core/Studio/SceneVisibility.cs) | Which scenes a text or banner belongs to. TextItem.Scenes is null for "every scene", so an item made for one scene still shows in scenes created later only if it was never narrowed down. Declares TextOnStream, SceneVisibility. |
| [SocialNetworks.cs](../../src/StreamStudio.Core/Studio/SocialNetworks.cs) | Declares SocialNetwork, SocialNetworks, SocialAccountView, RemovedSocialAccount, SocialLinks. Methods to explore: Find, Get, Display. |
| [SoundTags.cs](../../src/StreamStudio.Core/Studio/SoundTags.cs) | Tag groups are global studio data; the tags themselves live on individual sounds. Declares SoundTagChoice, SoundTagGroupChoice, SoundTags. |
| [SoundboardGroups.cs](../../src/StreamStudio.Core/Studio/SoundboardGroups.cs) | The flat group list is the saved order; a parent id gives it a folder hierarchy. Declares SoundboardGroupChoice, SoundboardGroups. |
| [StickerTriggerReferences.cs](../../src/StreamStudio.Core/Studio/StickerTriggerReferences.cs) | Remembers which sound, alert, reward, goal and timer triggers pointed at a sticker or group before it was deleted (normalizing drops them), so Undo can put them back without touching anything edited since. Declares StickerTriggerReferences. |
| [StickerTriggerSummary.cs](../../src/StreamStudio.Core/Studio/StickerTriggerSummary.cs) | Plain-words list of everything that shows a sticker on its own, for the Stickers page. Declares StickerTriggerSummary. |
| [StudioActions.cs](../../src/StreamStudio.Core/Studio/StudioActions.cs) | State changes shared by the UI, global hotkeys and the tray menu. Call them on the clone inside IStudioService.Update. Unknown ids are ignored (no-op). Declares StudioActions, TimerMath. |
| [StudioModels.cs](../../src/StreamStudio.Core/Studio/StudioModels.cs) | Declares MediaKind, ShowAnimation, Stage, StudioIds, IStudioItem, IStageItem, LayoutBox, TextStyle, StudioState, Soundboard, SoundGroup, SoundTagGroup, SoundTag, SoundItem, SoundTrim, Sticker, StickerGroup, StickerTrigger, GoalKind, GoalStyle, GoalSource, Goal, TimerKind, TimerRunState, StreamTimer, TextKind, SocialLayout, SocialLink, TextItem, ScreenKind, BackgroundKind, ScreenBackground, Screen, ChatOverlaySettings, AlertKind, AlertSettings, SoundReward, AlertRule. Methods to explore: New, Clone, CenteredInSafeZone. |
| [StudioService.cs](../../src/StreamStudio.Core/Studio/StudioService.cs) | studio.json: a burst of changes is written once, half a second after the last one. Declares StudioService. |

## src/StreamStudio.Core/Tools

| File | How to read it |
|---|---|
| [Authenticode.cs](../../src/StreamStudio.Core/Tools/Authenticode.cs) | Checks a file's Windows code signature (WinVerifyTrust), offline: no revocation check and no downloads. Used to note in the log that game capture's files carry the OBS Project's signature; their pinned fingerprints are what decide whether they're used. Declares Authenticode. |
| [GameCaptureFiles.cs](../../src/StreamStudio.Core/Tools/GameCaptureFiles.cs) | Game capture's hook files (see GameCaptureFilePins) in the built-in engine's runtime folder. They're kept out of the engine's installed.json, so engines installed before game capture existed stay valid, and are checked against their own pins instead. Declares GameCaptureFilesState, GameCaptureFiles. |
| [HttpRangeStream.cs](../../src/StreamStudio.Core/Tools/HttpRangeStream.cs) | A read-only, seekable view of a file on a web server that downloads only the parts that are read, using HTTP Range requests. Declares RangeNotSupportedException, HttpRangeStream. |
| [IToolsManager.cs](../../src/StreamStudio.Core/Tools/IToolsManager.cs) | Downloads (pinned version + SHA-256), verifies, installs and reports the streaming tools. INotifyChanged.Changed is raised when anything in Status or the tool paths changes. Declares IToolLocator, ToolsState, IEngineRuntimeLocator, ToolsStatus, ToolInstallProgress, CustomFfmpegCheck, ToolLicense, IToolsManager. |
| [ToolDataMigration.cs](../../src/StreamStudio.Core/Tools/ToolDataMigration.cs) | Keeps the downloaded tools, the video engine and their working files in AppPaths.LocalRoot, outside the folder Velopack replaces, and checks them when Stream Studio opens. Declares ToolDataMigration, ToolDataMigrationResult. |
| [ToolDownloader.cs](../../src/StreamStudio.Core/Tools/ToolDownloader.cs) | Fetches the tools from their download links. Declares ToolDownloader. |
| [ToolInstaller.cs](../../src/StreamStudio.Core/Tools/ToolInstaller.cs) | Unpacks a downloaded or imported zip, tests it and puts it in place. Declares ToolInstaller. |
| [ToolManifest.cs](../../src/StreamStudio.Core/Tools/ToolManifest.cs) | Declares ToolManifest. Methods to explore: CreateDefault, CreateEnginePackage, KeepEngineDataFile. |
| [ToolRecords.cs](../../src/StreamStudio.Core/Tools/ToolRecords.cs) | Declares ToolSnapshot, ToolFriendlyException, ToolEntry, ToolPackage, InstalledTool. |
| [ToolStatusTracker.cs](../../src/StreamStudio.Core/Tools/ToolStatusTracker.cs) | Holds what the tools look like right now and says when that changes. Every change makes a new snapshot, and each one raises Changed, even when it looks the same as the last. Declares ToolStatusTracker. |
| [ToolVerifier.cs](../../src/StreamStudio.Core/Tools/ToolVerifier.cs) | Looks at what is on disk: where each tool lives, whether it is whole, whether it starts, and whether a custom FFmpeg can be used. Declares ToolVerifier. |
| [ToolsManager.cs](../../src/StreamStudio.Core/Tools/ToolsManager.cs) | Declares ToolsManager. Methods to explore: InstallAsync, InstallEngineAsync, InstallEngineCoreAsync. |
| [ToolsRegistration.cs](../../src/StreamStudio.Core/Tools/ToolsRegistration.cs) | Declares ToolsRegistration. Methods to explore: AddStreamStudioTools. |
| [ToolsStartupHostedService.cs](../../src/StreamStudio.Core/Tools/ToolsStartupHostedService.cs) | Declares ToolsStartupHostedService. Methods to explore: ExecuteAsync. |
