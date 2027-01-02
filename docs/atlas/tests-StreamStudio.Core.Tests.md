# tests/StreamStudio.Core.Tests

[All projects](README.md) · [Reading guide](../repository-guide.md)

## tests/StreamStudio.Core.Tests/Alerts

| File | How to read it |
|---|---|
| [AlertBasicsTests.cs](../../tests/StreamStudio.Core.Tests/Alerts/AlertBasicsTests.cs) | The words on an alert's popup (0.12.0): her words, filled in once, with strangers' names kept harmless. Declares AlertTextTests, AlertSettingsTests. |
| [AlertQueueTests.cs](../../tests/StreamStudio.Core.Tests/Alerts/AlertQueueTests.cs) | The alert queue (0.12.0): one alert at a time, in order, with a quiet gap; tests and replays going ahead of the alerts waiting; a sound stopped when its alert's time is up; her minimums and switches; pause, skip and clear; a cap so a flood of follows can't take over the... Declares AlertQueueTests, AlertStudio, RecordingEvents. |
| [SoundRewardLifecycleTests.cs](../../tests/StreamStudio.Core.Tests/Alerts/SoundRewardLifecycleTests.cs) | Declares SoundRewardLifecycleTests. Methods to explore: It\_restores\_on\_each\_listening\_run\_and\_cancels\_rewards\_when\_live\_streaming\_stops, Shutdown\_cancels\_and\_awaits\_restore\_before\_pausing\_rewards, Real\_host\_stops\_services\_in\_reverse\_registration\_order. |
| [SoundRewardQueueTests.cs](../../tests/StreamStudio.Core.Tests/Alerts/SoundRewardQueueTests.cs) | Declares SoundRewardQueueTests. Methods to explore: Reward\_waits\_for\_confirmed\_complete\_playback\_without\_using\_the\_generic\_rule, Reward\_sends\_the\_saved\_trim\_and\_a\_linked\_sound\_uses\_its\_current\_trim, Skipping\_a\_reward\_leaves\_it\_unfulfilled. |

## tests/StreamStudio.Core.Tests/Audio

| File | How to read it |
|---|---|
| [AudioResamplerTests.cs](../../tests/StreamStudio.Core.Tests/Audio/AudioResamplerTests.cs) | Sound from any device comes out at 48,000 a second without being bent: the same loudness, at the same moments, with whatever the new rate can't hold taken out (not turned into a whistle), and the same however it is cut into pieces. Declares AudioResamplerTests. |
| [WavFileTests.cs](../../tests/StreamStudio.Core.Tests/Audio/WavFileTests.cs) | The file that gets saved: a plain 48,000 stereo 16-bit WAV, trimmed, faded at the ends and never distorted. Declares WavFileTests. |
| [WaveformTests.cs](../../tests/StreamStudio.Core.Tests/Audio/WaveformTests.cs) | The picture she trims by: how loud each part of a recording is. Declares WaveformTests. |

## tests/StreamStudio.Core.Tests/Branding

| File | How to read it |
|---|---|
| [BrandForgeKitTests.cs](../../tests/StreamStudio.Core.Tests/Branding/BrandForgeKitTests.cs) | Declares BrandForgeKitTests. Methods to explore: ReadsBrandForgeV1AndResolvesTheSameLightAndDarkRoles, KeepsExplicitRoleOverridesAndUppercasesThem, RejectsMalformedOrUnsupportedKitFiles. |

## tests/StreamStudio.Core.Tests/Camera

| File | How to read it |
|---|---|
| [CameraWindowControllerTests.cs](../../tests/StreamStudio.Core.Tests/Camera/CameraWindowControllerTests.cs) | The camera window, apart from drawing it: it opens only when she pops it out, closes, opens again next time when it was open as Stream Studio quit, and tells the engine which camera to draw, or the whole picture. The window, the engine and her sources are fakes. Declares CameraWindowControllerTests. |

## tests/StreamStudio.Core.Tests/Chat

| File | How to read it |
|---|---|
| [ChatFeedTests.cs](../../tests/StreamStudio.Core.Tests/Chat/ChatFeedTests.cs) | Declares ChatFeedTests. Methods to explore: Filters\_apply\_and\_each\_platform\_keeps\_its\_own\_capped\_history, YouTube\_chatters\_are\_filtered\_by\_their\_name\_since\_their\_login\_is\_a\_channel\_id, Messages\_from\_every\_platform\_are\_merged\_in\_the\_order\_they\_arrive. |
| [ChatPlatformsTests.cs](../../tests/StreamStudio.Core.Tests/Chat/ChatPlatformsTests.cs) | Declares ChatPlatformsTests. Methods to explore: EveryPlatformHasANameASlugAndADestination, TheOverlayServesOnlyTheLogosAndPictureServersItNeeds, EachPictureShowsOnlyItsOwnPlatformsChat. |
| [ChatShortcutWatchTests.cs](../../tests/StreamStudio.Core.Tests/Chat/ChatShortcutWatchTests.cs) | When she's told that the chat window's shortcut isn't working: once each time the window opens. Declares ChatShortcutWatchTests. |
| [ChatWindowControllerTests.cs](../../tests/StreamStudio.Core.Tests/Chat/ChatWindowControllerTests.cs) | The chat window over a game, apart from drawing it: opening (only when she pops it out), locking and unlocking (Ctrl+Alt+C), remembering it for next time, and holding one lease on the shared chat feed while it's open. Declares ChatWindowControllerTests. |
| [ChatWindowOnStreamTests.cs](../../tests/StreamStudio.Core.Tests/Chat/ChatWindowOnStreamTests.cs) | Declares ChatWindowOnStreamTests. Methods to explore: Dispose, A\_display\_capture\_shows\_the\_screen\_it\_was\_set\_to, When\_windows\_cant\_name\_the\_screen\_any\_display\_capture\_with\_a\_screen\_might\_show\_it. |
| [EmoteImagesTests.cs](../../tests/StreamStudio.Core.Tests/Chat/EmoteImagesTests.cs) | Emote pictures for the chat window: fetched from Twitch's emote server only, small, in time, kept in memory with a limit, and the emote's words whenever a picture can't show. Every answer comes from a fake handler: no network. Declares EmoteImagesTests. |

## tests/StreamStudio.Core.Tests/CloudLibrary

| File | How to read it |
|---|---|
| [BlobLibraryCatalogTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/BlobLibraryCatalogTests.cs) | Declares BlobLibraryCatalogTests. Methods to explore: Blob, Every\_page\_and\_nested\_folder\_is\_listed\_even\_without\_a\_StreamStudio\_catalog, Names\_can\_repeat\_but\_ids\_are\_distinct\_stable\_and\_new\_files\_appear\_on\_refresh. |
| [BlobObjectStoreTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/BlobObjectStoreTests.cs) | Declares BlobObjectStoreTests. Methods to explore: The\_upload\_address\_can\_list\_the\_blocks\_already\_sent, KeyService. |
| [CloudAccountTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudAccountTests.cs) | Declares CloudAccountTests. Methods to explore: Good, A\_complete\_account\_has\_no\_problem, An\_unsafe\_address\_is\_refused. |
| [CloudFileConverterTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudFileConverterTests.cs) | Declares CloudFileConverterTests. Methods to explore: Dispose, WriteSource, ConvertAsync. |
| [CloudFileFormatsTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudFileFormatsTests.cs) | Declares CloudFileFormatsTests. Methods to explore: Each\_kind\_keeps\_only\_its\_own\_formats, An\_extension\_stands\_for\_the\_format\_it\_names, A\_format\_is\_stored\_under\_its\_own\_extension. |
| [CloudLibraryClientTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudLibraryClientTests.cs) | Declares CloudLibraryClientTests. Methods to explore: A\_rejected\_token\_is\_refreshed\_and\_the\_request\_is\_retried\_once, A\_token\_is\_refreshed\_only\_once\_after\_repeated\_rejections, Settings\_copies\_are\_asked\_for\_by\_name\_and\_an\_old\_library\_is\_told\_apart. |
| [CloudLibraryConnectionLookupTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudLibraryConnectionLookupTests.cs) | Declares CloudLibraryConnectionLookupTests. Methods to explore: An\_address\_is\_filled\_in\_from\_the\_library\_without\_sending\_a\_sign\_in, A\_library\_that\_cannot\_answer\_is\_explained\_in\_plain\_words, An\_oversized\_answer\_is\_not\_read. |
| [CloudSampleFiles.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudSampleFiles.cs) | The first bytes of each kind of file the cloud library meets, which is all the library's checks read. The salt makes two samples of one kind differ, so the library's "already stored" check doesn't merge them. Declares CloudSampleFiles. |
| [CloudSyncClearResyncTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudSyncClearResyncTests.cs) | Clearing the library's videos and sending them again never deletes anything on this PC, and the notes this PC keeps always match what the library really holds afterwards. Declares CloudSyncClearResyncTests. |
| [CloudSyncConversionTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudSyncConversionTests.cs) | Sending a file that isn't in a format the library keeps: it is converted on this PC first and the converted copy is what is sent. The original is never changed, and the copy never outlives the send. Declares CloudSyncConversionTests. |
| [CloudSyncJournalTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudSyncJournalTests.cs) | Declares CloudSyncJournalTests. Methods to explore: Dispose, Open, Write. |
| [CloudSyncLiveGuardTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudSyncLiveGuardTests.cs) | Sending and bringing back never start while a stream or a recording is running, and stop when one starts, so a live broadcast never competes with the library for the disk or the connection. Declares CloudSyncLiveGuardTests. |
| [CloudSyncRig.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudSyncRig.cs) | The cloud sync wired to stand-ins for everything outside this PC: an in-memory library, its storage, the file converter and the stream. This PC's files are real, in a folder that is removed afterwards. Declares CloudSyncRig, FakeLibraryApi, StoredFile, FakeBlockTransport, FakeConverter, FakeActivity, NoMediaLibrary. |
| [CloudSyncServiceTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudSyncServiceTests.cs) | Declares CloudSyncServiceTests. Methods to explore: Dispose, Bringing\_files\_back\_does\_not\_attempt\_to\_download\_ReelForge\_uploads, Folder. |
| [CloudUploadEligibilityTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/CloudUploadEligibilityTests.cs) | Declares CloudUploadEligibilityTests. Methods to explore: Dispose, InMedia, A\_format\_the\_library\_keeps\_is\_accepted\_as\_it\_is. |
| [LibraryServiceTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/LibraryServiceTests.cs) | Declares LibraryServiceTests. Methods to explore: Service, Request, Start\_reserves\_space\_and\_grants\_a\_write\_address\_for\_one\_blob. |
| [MsalCloudTokenCacheTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/MsalCloudTokenCacheTests.cs) | Declares MsalCloudTokenCacheTests. Methods to explore: A\_saved\_cache\_round\_trips\_for\_the\_same\_cloud\_app, A\_cache\_for\_different\_cloud\_details\_is\_removed, A\_damaged\_cache\_is\_removed\_instead\_of\_being\_used. |
| [OwnerAuthenticatorTests.cs](../../tests/StreamStudio.Core.Tests/CloudLibrary/OwnerAuthenticatorTests.cs) | Declares OwnerAuthenticatorTests. Methods to explore: Dispose, Authenticator, Token. |

## tests/StreamStudio.Core.Tests/Common

| File | How to read it |
|---|---|
| [BackoffScheduleTests.cs](../../tests/StreamStudio.Core.Tests/Common/BackoffScheduleTests.cs) | Declares BackoffScheduleTests. Methods to explore: Each\_failure\_in\_a\_row\_waits\_the\_next\_step\_and\_the\_last\_step\_repeats, No\_failures\_yet\_waits\_the\_first\_step, A\_schedule\_needs\_a\_step. |
| [IoRetryTests.cs](../../tests/StreamStudio.Core.Tests/Common/IoRetryTests.cs) | Declares IoRetryTests. Methods to explore: A\_failure\_worth\_retrying\_is\_tried\_again\_after\_a\_pause\_and\_the\_last\_one\_comes\_through, A\_failure\_not\_worth\_retrying\_comes\_through\_straight\_away, An\_action\_that\_works\_on\_a\_later\_try\_finishes\_after\_pausing\_without\_blocking. |
| [JsonFieldReadingTests.cs](../../tests/StreamStudio.Core.Tests/Common/JsonFieldReadingTests.cs) | How the app reads one field of an answer or a file when it's missing, null, of another type, blank or a fraction. The readers differ on purpose, so each is checked through the code that relies on it. Declares JsonFieldReadingTests. |
| [ObservableStateTests.cs](../../tests/StreamStudio.Core.Tests/Common/ObservableStateTests.cs) | Declares ObservableStateTests. Methods to explore: Status, A\_change\_is\_in\_place\_before\_listeners\_hear\_of\_it\_and\_they\_see\_who\_changed, A\_value\_equal\_to\_the\_current\_one\_changes\_nothing\_unless\_the\_comparer\_says\_otherwise. |
| [SafeEventsTests.cs](../../tests/StreamStudio.Core.Tests/Common/SafeEventsTests.cs) | Declares SafeEventsTests. Methods to explore: Raise\_writes\_a\_listener\_that\_throws\_to\_the\_log\_and\_skips\_the\_ones\_after\_it, Raise\_passes\_the\_event\_data\_and\_gives\_a\_failure\_to\_the\_callback, RaiseEach\_calls\_every\_listener\_and\_reports\_each\_one\_that\_throws. |
| [SafeFileTests.cs](../../tests/StreamStudio.Core.Tests/Common/SafeFileTests.cs) | Declares SafeFileTests. Methods to explore: Dispose, Clearing\_away\_a\_file\_never\_throws, A\_file\_in\_use\_stays\_and\_says\_why. |
| [ServiceForwardingTests.cs](../../tests/StreamStudio.Core.Tests/Common/ServiceForwardingTests.cs) | Declares ServiceForwardingTests. Methods to explore: Every\_forwarded\_service\_is\_the\_one\_registered\_object, A\_service\_registered\_first\_is\_left\_alone\_by\_a\_try, The\_registered\_object\_runs\_as\_a\_hosted\_service\_once. |
| [UniqueNamesTests.cs](../../tests/StreamStudio.Core.Tests/Common/UniqueNamesTests.cs) | Declares UniqueNamesTests. Methods to explore: A\_free\_name\_is\_kept\_as\_it\_is, A\_taken\_name\_gets\_the\_first\_free\_number\_from\_two, Numbers\_can\_run\_out\_only\_when\_the\_caller\_says\_where\_they\_stop. |

## tests/StreamStudio.Core.Tests/Engine

| File | How to read it |
|---|---|
| [BuiltInQualityTests.cs](../../tests/StreamStudio.Core.Tests/Engine/BuiltInQualityTests.cs) | Quality presets and OBS's profile on the built-in engine: the engine's own settings change, and nothing of her OBS is read, changed, closed or restarted. Declares BuiltInQualityTests. |
| [EngineFrameFeedServiceTests.cs](../../tests/StreamStudio.Core.Tests/Engine/EngineFrameFeedServiceTests.cs) | The camera window's picture: its memory and event handed to each engine once, the engine told what to draw when that changes, and told to stop when the window closes. Declares EngineFrameFeedServiceTests. |
| [EngineHeadphonesTests.cs](../../tests/StreamStudio.Core.Tests/Engine/EngineHeadphonesTests.cs) | "Hear it in my headphones" on the built-in engine: which headphones it plays through. Declares EngineHeadphonesTests. |
| [EngineHostFilesTests.cs](../../tests/StreamStudio.Core.Tests/Engine/EngineHostFilesTests.cs) | Declares EngineHostFilesTests. Methods to explore: Dispose, MissingObsRuntimeAsksForTheDownload, MissingEngineProgramAsksForAReinstall. |
| [EngineObsTransportTests.cs](../../tests/StreamStudio.Core.Tests/Engine/EngineObsTransportTests.cs) | Declares EngineObsTransportTests. Methods to explore: RequestsGoThroughTheEngine, EngineErrorsBecomeObsRequestErrors, BatchesStopAtTheFirstFailureWhenAsked. |
| [EnginePreviewServiceTests.cs](../../tests/StreamStudio.Core.Tests/Engine/EnginePreviewServiceTests.cs) | The live picture's shared memory: given to each engine once, drawn only while someone can see it. Declares EnginePreviewServiceTests. |
| [EngineStartInfoTests.cs](../../tests/StreamStudio.Core.Tests/Engine/EngineStartInfoTests.cs) | Declares EngineStartInfoTests. Methods to explore: ReadsEverythingTheEngineReports, AnEmptyAnswerGivesSafeDefaults, CountsAcceptNumbersListsAndNumericText. |
| [EngineSupervisorGameCaptureTests.cs](../../tests/StreamStudio.Core.Tests/Engine/EngineSupervisorGameCaptureTests.cs) | Game capture's files are fetched before the engine starts (engines installed by 0.3 don't have them), without ever holding a start up for long or delaying a restart after a crash. Declares EngineSupervisorGameCaptureTests. |
| [EngineSupervisorTests.cs](../../tests/StreamStudio.Core.Tests/Engine/EngineSupervisorTests.cs) | Declares EngineSupervisorTests. Methods to explore: StartsTheEngineAndConnects, HandlersThatThrowAreLoggedAsWarningsAndSkipTheHandlersAfterThem, WaitsHalfASecondThenTwoFiveTenAndThirtySecondsBeforeRestartsInARow. |
| [EngineTestHarness.cs](../../tests/StreamStudio.Core.Tests/Engine/EngineTestHarness.cs) | An EngineSupervisor wired to in-process fake engines, with its data in a throwaway folder. Declares EngineTestHarness. |
| [FakeEngine.cs](../../tests/StreamStudio.Core.Tests/Engine/FakeEngine.cs) | How one fake engine process behaves. Declares FakeEnginePlan, FakeEngineLauncher, FakeEngineProcess, FakeEngineTools, FakeHostFiles, CaptureLogger. |
| [ObsControllerEngineTests.cs](../../tests/StreamStudio.Core.Tests/Engine/ObsControllerEngineTests.cs) | ObsController (what every page talks to) on the built-in engine: the same requests as with her own OBS, but over the engine's pipe, with the engine's own words while it isn't running. Declares ObsControllerEngineTests. |
| [TikTokChatGuardTests.cs](../../tests/StreamStudio.Core.Tests/Engine/TikTokChatGuardTests.cs) | Keeping Twitch chat off TikTok's own picture: what the video engine is told, and what it says is in her scenes. Declares TikTokChatGuardTests. |
| [TikTokLayoutServiceTests.cs](../../tests/StreamStudio.Core.Tests/Engine/TikTokLayoutServiceTests.cs) | TikTok's own picture in the built-in engine: read, changed, and shown in the live picture while she arranges it. Declares TikTokLayoutServiceTests. |
| [Win32EngineProcessTests.cs](../../tests/StreamStudio.Core.Tests/Engine/Win32EngineProcessTests.cs) | Declares Win32EngineProcessTests. Methods to explore: The\_exit\_is\_seen\_even\_while\_a\_helper\_it\_started\_still\_holds\_the\_error\_pipe. |

## tests/StreamStudio.Core.Tests/Engine/Import

| File | How to read it |
|---|---|
| [EngineSettingsFileTests.cs](../../tests/StreamStudio.Core.Tests/Engine/Import/EngineSettingsFileTests.cs) | Writing the copied picture and quality into the built-in engine's settings file. Declares EngineSettingsFileTests. |
| [ObsImportLocatorTests.cs](../../tests/StreamStudio.Core.Tests/Engine/Import/ObsImportLocatorTests.cs) | Finding and reading her OBS scenes, always read-only, in made-up OBS settings folders. Declares ObsImportLocatorTests. |
| [ObsImportMapperTests.cs](../../tests/StreamStudio.Core.Tests/Engine/Import/ObsImportMapperTests.cs) | Declares ObsImportMapperTests. Methods to explore: ASetupLikeHersComesAcrossWithNothingToMention, HerOwnFileIsNeverChanged, CountsScenesAndSourcesButNotGroups. |
| [ObsImportServiceTests.cs](../../tests/StreamStudio.Core.Tests/Engine/Import/ObsImportServiceTests.cs) | Copying her OBS scenes into the built-in engine, end to end with in-process fake engines: from a made-up OBS settings folder (never the real one) to the engine running the copied scenes, or everything put back. Declares ObsImportServiceTests. |
| [StreamlabsScenesTests.cs](../../tests/StreamStudio.Core.Tests/Engine/Import/StreamlabsScenesTests.cs) | Declares StreamlabsScenesTests. Methods to explore: Dispose, ListsActiveCollectionFirstAndChoosesNewestWhenActiveDeleted, ConvertsSourcesScenesScalingAndPrivateWidgetsWithoutLeakingNotes. |
| [StreamlabsWidgetFixtures.cs](../../tests/StreamStudio.Core.Tests/Engine/Import/StreamlabsWidgetFixtures.cs) | Every kind of Streamlabs widget, with a made-up token: the widget number Streamlabs saves next to it, its web address shape, and the friendly name Stream Studio shows instead of the address. Declares StreamlabsWidgetFixtures. |

## tests/StreamStudio.Core.Tests/Engine/Import/Reimport

| File | How to read it |
|---|---|
| [SceneImportBringOverServiceTests.cs](../../tests/StreamStudio.Core.Tests/Engine/Import/Reimport/SceneImportBringOverServiceTests.cs) | Declares SceneImportBringOverServiceTests. Methods to explore: DisposeAsync, AppliesWithBackupAndUndoRestoresPreviousScenesAndLedger, RefusesWhileLiveAndChangesNothing. |
| [SceneImportComparerTests.cs](../../tests/StreamStudio.Core.Tests/Engine/Import/Reimport/SceneImportComparerTests.cs) | Declares SceneImportComparerTests. Methods to explore: IdenticalCollectionHasNothingToDo, ScenesTheEngineSavedAgainAreNotChanges, NewSceneIsSafeToBringOver. |

## tests/StreamStudio.Core.Tests/FaceLooks

| File | How to read it |
|---|---|
| [FaceLookFilesTests.cs](../../tests/StreamStudio.Core.Tests/FaceLooks/FaceLookFilesTests.cs) | A look in a file, to share with a friend or to open in ReelForge. Declares FaceLookFilesTests. |
| [FaceLookFilterTests.cs](../../tests/StreamStudio.Core.Tests/FaceLooks/FaceLookFilterTests.cs) | The makeup and touch-up filter as the app sets it: the settings it is given and the ones read back. Declares FaceLookFilterTests. |
| [FaceLookLibraryTests.cs](../../tests/StreamStudio.Core.Tests/FaceLooks/FaceLookLibraryTests.cs) | "My looks": saved by name, kept in face-looks.json and still there after a restart. Declares FaceLookLibraryTests. |
| [FaceLookTests.cs](../../tests/StreamStudio.Core.Tests/FaceLooks/FaceLookTests.cs) | The makeup and touch-up look file. ReelForge reads and writes the same JSON, so the shape pinned here is a promise to the other app: change it and a look saved in one stops opening in the other. Declares FaceLookTests. |
| [FaceLookWordsTests.cs](../../tests/StreamStudio.Core.Tests/FaceLooks/FaceLookWordsTests.cs) | Makeup and touch-up's words: plain, short and true. Every line on screen for this feature is checked here. Declares FaceLookWordsTests. |
| [QuickMakeupTests.cs](../../tests/StreamStudio.Core.Tests/FaceLooks/QuickMakeupTests.cs) | The makeup switch on Go Live and Record: which cameras it offers, and what switching one on or off does. Declares QuickMakeupTests. |

## tests/StreamStudio.Core.Tests/History

| File | How to read it |
|---|---|
| [ChangeFeedbackTests.cs](../../tests/StreamStudio.Core.Tests/History/ChangeFeedbackTests.cs) | Declares ChangeFeedbackTests. Methods to explore: CreateHistory, Entry, A\_new\_change\_shows\_a\_quiet\_note\_with\_Undo\_that\_closes\_by\_itself. |
| [ClipHistoryTests.cs](../../tests/StreamStudio.Core.Tests/History/ClipHistoryTests.cs) | Deleting a saved clip is one undoable change that keeps the very same file, plus the confirm words and the key-secrecy boundary. Declares ClipHistoryTests. |
| [EngineEditTests.cs](../../tests/StreamStudio.Core.Tests/History/EngineEditTests.cs) | Settings, effects and the mixer: one entry per action, with a real undo and redo. Declares EngineEditTests. |
| [EngineIdentityTests.cs](../../tests/StreamStudio.Core.Tests/History/EngineIdentityTests.cs) | Engine changes follow what they changed, not a name or a number: both engines number a restored scene's items from 1 and a freed name can be taken by something new. These run on a fake that numbers items per scene, as the real ones do. Declares EngineIdentityTests. |
| [EngineSceneUndoTests.cs](../../tests/StreamStudio.Core.Tests/History/EngineSceneUndoTests.cs) | Declares EngineSceneUndoTests. Methods to explore: Dispose, Rig, StartServerAsync. |
| [EngineSourceUndoTests.cs](../../tests/StreamStudio.Core.Tests/History/EngineSourceUndoTests.cs) | Declares EngineSourceUndoTests. Methods to explore: Dispose, Rig, Cleanup. |
| [EngineStaleStateTests.cs](../../tests/StreamStudio.Core.Tests/History/EngineStaleStateTests.cs) | A change that adds or reorders scene items leaves the picture current, so whatever reads it next sees the change. Declares EngineStaleStateTests. |
| [FaceLookHistoryTests.cs](../../tests/StreamStudio.Core.Tests/History/FaceLookHistoryTests.cs) | Makeup looks: edits become entries (merged per setting), and "My looks" saves, renames and deletes can be undone. Declares FaceLookHistoryTests. |
| [HistoryAreasTests.cs](../../tests/StreamStudio.Core.Tests/History/HistoryAreasTests.cs) | Every place a change is recorded from has a plain name in the Recent changes list. Declares HistoryAreasTests. |
| [HistoryFileJanitorTests.cs](../../tests/StreamStudio.Core.Tests/History/HistoryFileJanitorTests.cs) | Declares HistoryFileJanitorTests. Methods to explore: Dispose, Stopping\_waits\_for\_a\_clean\_up\_that\_is\_still\_running, Stopping\_gives\_up\_waiting\_when\_asked\_to. |
| [HistoryLoggingTests.cs](../../tests/StreamStudio.Core.Tests/History/HistoryLoggingTests.cs) | Every recorded, undone, redone or refused change leaves a line in the log with its area and outcome, and never its name. Declares HistoryLoggingTests. |
| [HistoryReviewFixesTests.cs](../../tests/StreamStudio.Core.Tests/History/HistoryReviewFixesTests.cs) | Things the review of the history core found: stale engine offers, failing steps, list order, groups that outlive their action. Declares HistoryReviewFixesTests. |
| [ItemMoveTests.cs](../../tests/StreamStudio.Core.Tests/History/ItemMoveTests.cs) | Declares ItemMoveTests. Methods to explore: Dispose, Move\_SwapsWithTheNeighbourAndStopsAtTheEnds, MovingAGoal\_IsOneEntry\_AndUndoPutsTheOrderBack. |
| [OnePressTests.cs](../../tests/StreamStudio.Core.Tests/History/OnePressTests.cs) | One press undoes only the change it names: already-back changes, "Undo up to here" and Try again. Declares OnePressTests. |
| [RecentLineTests.cs](../../tests/StreamStudio.Core.Tests/History/RecentLineTests.cs) | Declares RecentLineTests. Methods to explore: A\_row\_names\_the\_change\_its\_area\_and\_how\_long\_ago\_without\_repeating\_the\_action, A\_greyed\_row\_says\_why. |
| [RecordingHistoryTests.cs](../../tests/StreamStudio.Core.Tests/History/RecordingHistoryTests.cs) | Renaming, deleting and bringing in sounds in My recordings, each undone and redone, on real files. Declares RecordingHistoryTests. |
| [ReviewFixesBatch32Tests.cs](../../tests/StreamStudio.Core.Tests/History/ReviewFixesBatch32Tests.cs) | Alert rules and rewards recorded one by one, merges that keep their files, and a clean-up that waits for a change to be recorded. Declares ReviewFixesBatch32Tests. |
| [RewardHistoryTests.cs](../../tests/StreamStudio.Core.Tests/History/RewardHistoryTests.cs) | Undoing a deleted sound reward makes it again once, never twice, and never over a reward she made herself. Declares RewardHistoryTests. |
| [SettingsHistoryTests.cs](../../tests/StreamStudio.Core.Tests/History/SettingsHistoryTests.cs) | The Settings page, shortcuts and destinations: each choice is one entry, and choices that restart things wait for the stream to end. Declares SettingsHistoryTests. |
| [ShallotHistoryTests.cs](../../tests/StreamStudio.Core.Tests/History/ShallotHistoryTests.cs) | Edits in ShallotStudio are undoable steps; live controls aren't; private scripts never reach the history words. Declares ShallotHistoryTests. |
| [StoreHistoryTests.cs](../../tests/StreamStudio.Core.Tests/History/StoreHistoryTests.cs) | Changes recorded at the stores, undone property by property, with the files they refer to kept until nothing needs them. Declares StoreHistoryTests. |
| [StreamKeyChangeTests.cs](../../tests/StreamStudio.Core.Tests/History/StreamKeyChangeTests.cs) | Declares StreamKeyChangeTests. Methods to explore: Dispose, Saving\_a\_new\_key\_undoes\_to\_the\_old\_one\_and\_redoes\_the\_new\_one\_without\_the\_key\_in\_the\_words, Clearing\_a\_key\_can\_be\_undone. |
| [UndoFailuresTests.cs](../../tests/StreamStudio.Core.Tests/History/UndoFailuresTests.cs) | Declares UndoFailuresTests. Methods to explore: A\_missing\_scene\_greys\_the\_change, A\_timeout\_or\_busy\_answer\_stays\_passing. |
| [UndoHistoryTests.cs](../../tests/StreamStudio.Core.Tests/History/UndoHistoryTests.cs) | The one global history: order, groups, merging, the limit, one change at a time, and engine sessions. Declares UndoHistoryTests. |

## tests/StreamStudio.Core.Tests/Hotkeys

| File | How to read it |
|---|---|
| [HotkeyBindingMapperTests.cs](../../tests/StreamStudio.Core.Tests/Hotkeys/HotkeyBindingMapperTests.cs) | Declares HotkeyBindingMapperTests. Methods to explore: MapsStateAndSettingsToBindingsAndIgnoresEmptyHotkeys, DetectsDuplicatesInApp, GoLiveAndStopStreamingHaveTheirOwnShortcuts. |
| [HotkeyGestureTests.cs](../../tests/StreamStudio.Core.Tests/Hotkeys/HotkeyGestureTests.cs) | Declares HotkeyGestureTests. Methods to explore: ParsesAndFormatsCanonicalOrder, RecognisesModifierOnlyCodes, HasRequiredDomCodeVirtualKeyMappings. |
| [HotkeyRegistrationPlanTests.cs](../../tests/StreamStudio.Core.Tests/Hotkeys/HotkeyRegistrationPlanTests.cs) | Which global shortcuts are let go of and which are registered when the set changes: opening or closing the chat window adds or removes its shortcut without letting go of her other shortcuts, even for a moment. Declares HotkeyRegistrationPlanTests. |
| [HotkeyRenamesTests.cs](../../tests/StreamStudio.Core.Tests/Hotkeys/HotkeyRenamesTests.cs) | Declares HotkeyRenamesTests. Methods to explore: ReadsRenamesFromObsAndEngineEvents, IgnoresOtherEventsAndIncompleteRenames, RenamingASceneMovesItsShortcutsWhereverItIsUsed. |
| [SoundKeyBindingsTests.cs](../../tests/StreamStudio.Core.Tests/Hotkeys/SoundKeyBindingsTests.cs) | 0.10.0: her sounds' keys are only registered while her sound keys are on (she's live, or testing them). The rest of the time they stand by: they're still in the list, so clashes with her other shortcuts show, but they're let go of so her game gets those keys. Declares SoundKeyBindingsTests. |
| [SoundKeysTests.cs](../../tests/StreamStudio.Core.Tests/Hotkeys/SoundKeysTests.cs) | 0.10.0: her sounds' keys are on while she's live (the stream is going out, or the relay is live), for a minute after the stream stops in case it's only reconnecting, and while she's testing them. A test only starts when she starts it, lasts ten minutes, and is never saved. Declares SoundKeysTests. |
| [SoundKeysWatchTests.cs](../../tests/StreamStudio.Core.Tests/Hotkeys/SoundKeysWatchTests.cs) | When a sound's key can't be registered as her sound keys switch on (another app has it), she's told once with a tray balloon, because she'll be in her game. Not again while they stay on, and not while they're off. Declares SoundKeysWatchTests. |

## tests/StreamStudio.Core.Tests/Layouts

| File | How to read it |
|---|---|
| [FakeTikTokLayout.cs](../../tests/StreamStudio.Core.Tests/Layouts/FakeTikTokLayout.cs) | TikTok's picture kept in memory over the normal picture of an IObsStudio, the way the built-in engine keeps it: an item with no place of its own follows the normal picture, and hidden items are hidden on TikTok only. Declares FakeTikTokLayout. |
| [LayoutHistoryTests.cs](../../tests/StreamStudio.Core.Tests/Layouts/LayoutHistoryTests.cs) | Declares LayoutHistoryTests. Methods to explore: Dispose, A\_listener\_that\_throws\_is\_logged\_and\_skips\_the\_listeners\_after\_it, ChangeCanBeUndoneAndRedone. |
| [LayoutHistoryTikTokTests.cs](../../tests/StreamStudio.Core.Tests/Layouts/LayoutHistoryTikTokTests.cs) | Undo and redo in TikTok's own picture, kept apart from the normal (Twitch) picture's. Declares LayoutHistoryTikTokTests. |
| [LayoutLibraryTests.cs](../../tests/StreamStudio.Core.Tests/Layouts/LayoutLibraryTests.cs) | Declares LayoutLibraryTests. Methods to explore: Dispose, SavedLayoutsComeBackAfterARestart, SavingWithTheSameNameReplacesItInPlace. |
| [LayoutSelectionTests.cs](../../tests/StreamStudio.Core.Tests/Layouts/LayoutSelectionTests.cs) | Declares LayoutSelectionTests. Methods to explore: NoneIsEmptyAndHasNoMainItem, TheLastPickIsTheMainOne, ToggleAddsOrRemoves. |
| [SavedLayoutMathTests.cs](../../tests/StreamStudio.Core.Tests/Layouts/SavedLayoutMathTests.cs) | Declares SavedLayoutMathTests. Methods to explore: SavingAndPuttingBackRestoresEveryItem, PuttingBackTheSameLayoutChangesNothing, SoundsAndThingsWithoutAPictureAreLeftOut. |
| [TikTokLayoutViewTests.cs](../../tests/StreamStudio.Core.Tests/Layouts/TikTokLayoutViewTests.cs) | Declares TikTokLayoutViewTests. Methods to explore: ReadsTheEnginesAnswerTopFirst, MissingPartsFallBackToTikToksSize, SameAsComparesEverythingShown. |

## tests/StreamStudio.Core.Tests/Logging

| File | How to read it |
|---|---|
| [CoreRegistrationTests.cs](../../tests/StreamStudio.Core.Tests/Logging/CoreRegistrationTests.cs) | The same Core registrations the app host uses: the services that logging, crash reports and undo depend on can be built. Declares CoreRegistrationTests. |
| [CrashReportTests.cs](../../tests/StreamStudio.Core.Tests/Logging/CrashReportTests.cs) | Declares CrashReportTests. Methods to explore: Dispose, Writer, A\_report\_holds\_the\_masked\_error\_and\_the\_recent\_log\_lines. |
| [LoggingTests.cs](../../tests/StreamStudio.Core.Tests/Logging/LoggingTests.cs) | Declares LoggingTests. Methods to explore: LoggerWritesMaskedHistoryAndFiles, StartingKeepsEveryLogTheLongestChoiceKeepsAndApplyTrimsAppAndEngineLogsToTheChoice, DebugLinesAreWrittenOnlyWhileExtraDetailIsOn. |
| [PreviousRunNoticeTests.cs](../../tests/StreamStudio.Core.Tests/Logging/PreviousRunNoticeTests.cs) | Declares PreviousRunNoticeTests. Methods to explore: Says\_it\_changed\_only\_when\_the\_notice\_comes\_or\_goes, A\_listener\_that\_throws\_reaches\_the\_caller\_after\_the\_notice\_changed. |
| [PrivacyOnRealOutputTests.cs](../../tests/StreamStudio.Core.Tests/Logging/PrivacyOnRealOutputTests.cs) | Real log files and a real report, read back from disk: a key she registered never appears in either. Declares PrivacyOnRealOutputTests. |
| [ProblemReportBuilderTests.cs](../../tests/StreamStudio.Core.Tests/Logging/ProblemReportBuilderTests.cs) | Declares ProblemReportBuilderTests. Methods to explore: Exports\_only\_recent\_diagnostics\_and\_masks\_all\_contents\_and\_filenames, Keeps\_only\_the\_selected\_retention\_period\_and\_writes\_generic\_entry\_names, Caps\_uncompressed\_utf8\_and\_keeps\_newest\_lines\_first. |
| [ScriptProblemLogTests.cs](../../tests/StreamStudio.Core.Tests/Logging/ScriptProblemLogTests.cs) | Declares ScriptProblemLogTests. Methods to explore: KeepsOnlyTheFileNamePositionAndAShortMessageWithoutLinks, CutsALongMessage, RefusesWhatIsNotAReport. |

## tests/StreamStudio.Core.Tests/Obs

| File | How to read it |
|---|---|
| [CaptureDevicesTests.cs](../../tests/StreamStudio.Core.Tests/Obs/CaptureDevicesTests.cs) | Declares CaptureDevicesTests. Methods to explore: TellsCaptureCardsFromWebcams, SpotsHdrCards, ReadsTheNameFromADeviceId. |
| [EngineWordingTests.cs](../../tests/StreamStudio.Core.Tests/Obs/EngineWordingTests.cs) | Declares EngineWordingTests. Methods to explore: Rewrites\_stage\_one\_messages\_in\_plain\_engine\_words, Leaves\_messages\_without\_OBS\_alone, Failures. |
| [FakeObsServer.cs](../../tests/StreamStudio.Core.Tests/Obs/FakeObsServer.cs) | Declares FakeObsServer. Methods to explore: BecomeHerObs, JitterAsync, StartAsync. |
| [GameFallbackSettingsTests.cs](../../tests/StreamStudio.Core.Tests/Obs/GameFallbackSettingsTests.cs) | Declares GameFallbackSettingsTests. Methods to explore: OnlyAGameSetToOneWindowHasAWindowToShowInstead, WindowStandInKeepsTheGamesMatchingCursorAndSound, WindowStandInUsesGameCapturesDefaultsWhenTheGameHasNone. |
| [IniDocumentAndProfileFilesTests.cs](../../tests/StreamStudio.Core.Tests/Obs/IniDocumentAndProfileFilesTests.cs) | Declares IniDocumentAndProfileFilesTests. Methods to explore: IniDocumentKeepsCommentsOrderLineEndingsAndBomWhileEditing, FindsActiveProfileFromUserIniBeforeGlobalIniAndRemovesOnlyTwitchTokens, BackupCopiesProfileWithReadme. |
| [LatestValueSenderTests.cs](../../tests/StreamStudio.Core.Tests/Obs/LatestValueSenderTests.cs) | Declares LatestValueSenderTests. Methods to explore: SendsOnlyTheNewestValueWhileOneIsBeingSent, NeverSendsTwoAtOnceAndAlwaysSendsTheLastValue, KeepsSendingAfterAFailedSendOrABrokenErrorHandler. |
| [ObsAdditionalProtocolTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsAdditionalProtocolTests.cs) | Declares ObsAdditionalProtocolTests. Methods to explore: NoAuthServerConnectsWithoutPassword, ConcurrentRequestsAreCorrelatedWhenResponsesArriveInReverseOrder, RequestTimeoutIsFastAndDoesNotHang. |
| [ObsArrangeTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsArrangeTests.cs) | Declares ObsArrangeTests. Methods to explore: OneItemLinesUpWithTheCanvas, SeveralItemsLineUpWithTheSelectionAndOnlyChangedOnesComeBack, TurnedItemsLineUpByWhatShows. |
| [ObsAudioMathTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsAudioMathTests.cs) | Declares ObsAudioMathTests. Methods to explore: SliderEndpointsMatchObsFader, MeterFractionsZonesAndFormattingAreStable, MonitorOnlyMeansHeardInHeadphonesButNotOnStream. |
| [ObsAudioServiceTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsAudioServiceTests.cs) | Declares ObsAudioServiceTests, ObsAudioServiceCollection. Methods to explore: Dispose, ChannelsComeFromStudioInputsGlobalsAndMainMicSetting, VolumeMuteMonitoringAndFilterHelpersSendExpectedRequests. |
| [ObsBatchTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsBatchTests.cs) | Declares ObsBatchTests. Methods to explore: BuildRequestsNumbersThemInOrder, BuildRequestsCopiesTheDataSoTheCallerKeepsIt, ParseResultsMatchesAnswersById. |
| [ObsControllerTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsControllerTests.cs) | Declares ObsControllerTests. Methods to explore: AuthHashMatchesKnownVector, ConnectRefreshesStatusAndMatchesRelaySettings, StreamSettingsMatchRules. |
| [ObsDeviceSharingTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsDeviceSharingTests.cs) | Declares ObsDeviceSharingTests. Methods to explore: Dispose, CreateStudio, TwoCopies. |
| [ObsEffectsTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsEffectsTests.cs) | Declares ObsEffectsTests. Methods to explore: Json, CatalogueShowsOnlyInstalledKindsForAChannel, MakeupAndTouchUpIsAVideoEffectOnlyWhenTheEngineHasIt. |
| [ObsLaunchOnStartServiceTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsLaunchOnStartServiceTests.cs) | Declares ObsLaunchOnStartServiceTests. Methods to explore: ShouldLaunchRequiresCompletedFirstRunSettingAndLocalObs, NeverOpensObsWhileTheBuiltInEngineIsUsed, ProcessManagerLocalHostMatchesLaunchSafety. |
| [ObsLayoutMathTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsLayoutMathTests.cs) | Declares ObsLayoutMathTests. Methods to explore: Canvases, PresetsStayInsideExpectedCanvasRegions, HalvesFitTheGameIntoTheTopOrBottomOfTikToksPicture. |
| [ObsOwnershipTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsOwnershipTests.cs) | The note of which OBS Stream Studio opened, kept so a Stream Studio that crashed still knows after it starts again. Declares ObsOwnershipTests. |
| [ObsPictureFilesTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsPictureFilesTests.cs) | Declares ObsPictureFilesTests. Methods to explore: CopiesOnceAndKeepsWorkingAfterTheOriginalIsDeleted, MissingPictureGivesAPlainMessage, Dispose. |
| [ObsPreviewServiceTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsPreviewServiceTests.cs) | Declares ObsPreviewServiceTests, ObsPreviewServiceCollection. Methods to explore: NextDelayHonorsFrameRateLatencyFloorAndCeiling, BackoffGrowsToTenSecondMaximum, NormalizeDataUrlAcceptsOnlyDataUrlsAndFixesJpgMime. |
| [ObsProcessManagerTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsProcessManagerTests.cs) | OBS in the background: finding it, opening it in the tray, and closing it only gracefully and only when it's safe. Declares ObsProcessManagerTests. |
| [ObsProfileServiceTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsProfileServiceTests.cs) | Finding the OBS profile in use and removing the old Twitch sign-in behind OBS's "Failed to authenticate Twitch" message. Declares ObsProfileServiceTests. |
| [ObsQualityServiceTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsQualityServiceTests.cs) | One-click quality presets against a fake OBS and real profile files: her setup is OBS's Simple mode with NVENC at 2500 kbps, drawing at 1920 × 1080 and scaling to 1280 × 720 at 30 fps. Declares ObsQualityServiceTests. |
| [ObsQualityTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsQualityTests.cs) | Declares ObsQualityTests. Methods to explore: Hers, PicksTheH264EncoderThisObsVersionHas, KnowsWhichHardwareAnEncoderUses. |
| [ObsQualityWatchTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsQualityWatchTests.cs) | The built-in engine's quality is read as soon as it is ready, however late the engine starts. Declares ObsQualityWatchTests. |
| [ObsRemoteComputerTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsRemoteComputerTests.cs) | OBS on another computer: the connection to it crosses her home network without a secure connection, and OBS's stream settings include her real stream key. So Stream Studio never asks for them there, never copies them, and never sends her old ones back. Declares ObsRemoteComputerTests. |
| [ObsRequestTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsRequestTests.cs) | Declares ObsRequestTests. Methods to explore: A\_field\_left\_null\_isnt\_sent\_and\_a\_request\_without\_fields\_sends\_nothing, Stream\_settings\_are\_sent\_even\_when\_a\_restored\_backup\_holds\_null. |
| [ObsRequestWireTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsRequestWireTests.cs) | What each feature asks OBS and the built-in engine, request by request: the type, the order, and exactly what each request says, as it arrives. Building the requests a different way in the app must change nothing here. Declares ObsRequestWireTests. |
| [ObsSourceFormsTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsSourceFormsTests.cs) | Declares ObsSourceFormsTests. Methods to explore: Json, ReadsTheFriendlyFieldsForEachKind, DirectShowSettingsRoundTripEveryFriendlyKey. |
| [ObsSourcesTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsSourcesTests.cs) | Declares ObsSourcesTests. Methods to explore: MapsKindsAndChoosesNewestVersionedKind, DefaultsNamesPlacementAndNameValidationAreFriendly, Names\_are\_numbered\_up\_to\_9999\_and\_then\_made\_unique\_at\_random. |
| [ObsStudioServiceGameFallbackTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsStudioServiceGameFallbackTests.cs) | Declares ObsStudioServiceGameFallbackTests. Methods to explore: Dispose, GamesWindowTakesTheGamesPlaceAndUndoPutsTheGameBack, WholeScreenPicksTheMainScreenAndKeepsTheCursorChoice. |
| [ObsStudioServiceLayoutTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsStudioServiceLayoutTests.cs) | Declares ObsStudioServiceLayoutTests. Methods to explore: Dispose, SeveralMovesGoInOneBatchAndShowStraightAway, OneMoveIsSentOnItsOwnAndThingsNotInTheSceneAreSkipped. |
| [ObsStudioServiceTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsStudioServiceTests.cs) | Declares ObsStudioServiceTests, ObsStudioServiceCollection. Methods to explore: Dispose, InitialLoadReadsScenesItemsInputsVideoAndCapabilities, AStateListenerThatThrowsIsLoggedAndTheListenersAfterItAreSkipped. |
| [ObsTestFakes.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsTestFakes.cs) | Settings in memory with OBS on this PC at port, after the first run. Declares TestSettings, TestSecrets, TestRelay, TestOverlay, TestVisibility, TestObsProcess, ObsTestFactory. |
| [ObsVerticalLayoutTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsVerticalLayoutTests.cs) | Declares ObsVerticalLayoutTests. Methods to explore: TheDefaultTikTokPictureIsTodaysCentreCrop, FullScreenItemsSpillOverTheSidesLikeTheCrop, OtherCanvasSizesMapTheSameWay. |
| [ObsWebSocketClientProtocolTests.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsWebSocketClientProtocolTests.cs) | Declares ObsWebSocketClientProtocolTests. Methods to explore: IdentifyUsesConfiguredSubscriptionMaskAndReidentifyChangesIt, RequestBatchReturnsOrderedResultsAndUnknownRequestsFail204, EventDispatchHonoursCurrentSubscriptionMask. |
| [ObsWire.cs](../../tests/StreamStudio.Core.Tests/Obs/ObsWire.cs) | Checks what the fake OBS (or the built-in engine in front of it) received, request by request. Declares ObsWire. |
| [SceneFollowingTests.cs](../../tests/StreamStudio.Core.Tests/Obs/SceneFollowingTests.cs) | Declares LiveSceneTrackerTests, SceneRenameFollowerTests. Methods to explore: It\_knows\_no\_scene\_until\_obs\_names\_one, It\_follows\_the\_scene\_viewers\_see\_and\_notes\_when\_it\_changed, It\_keeps\_the\_last\_scene\_while\_obs\_is\_away\_and\_coming\_back\_to\_it\_is\_not\_a\_change. |
| [StreamingAppDetectorTests.cs](../../tests/StreamStudio.Core.Tests/Obs/StreamingAppDetectorTests.cs) | Declares StreamingAppDetectorTests. Methods to explore: ClassifiesStreamingAppsWithoutCountingStreamStudio, DetectHandlesAccessDeniedPaths, ALookAtTheRunningProgramsCountsForAFewSecondsSoRedrawingDoesNotRepeatIt. |

## tests/StreamStudio.Core.Tests/Platforms

| File | How to read it |
|---|---|
| [ChannelWordsTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/ChannelWordsTests.cs) | The words she sees for her viewer count, connecting Twitch and her stream title (0.11.0): plain and short, the same on every page, and never a status code, a token or a word like "error". Declares ChannelWordsTests. |
| [FakeEventSubServer.cs](../../tests/StreamStudio.Core.Tests/Platforms/FakeEventSubServer.cs) | A stand-in for Twitch's EventSub WebSocket server on this PC (ws://127.0.0.1), scripted per connection, for the protocol tests. It speaks the messages in Twitch's docs and records anything the client sends (Twitch closes a connection whose client sends anything but a Pong). Declares FakeEventSubServer, FakeEventSubConnection. |
| [KickAccountTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/KickAccountTests.cs) | Declares KickAccountTests. Methods to explore: Sign\_in\_checks\_state\_stores\_credentials\_and\_renews\_rotated\_tokens, Cancelled\_callback\_cannot\_restore\_an\_account, Failed\_refresh\_requires\_a\_new\_sign\_in\_and\_does\_not\_send\_the\_old\_token. |
| [KickAuthorizationTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/KickAuthorizationTests.cs) | Declares KickAuthorizationTests. Methods to explore: Authorization\_uses\_PKCE\_and\_accepts\_the\_matching\_state\_only\_once, Authorizations\_are\_random\_and\_expire, Rejects\_unsafe\_redirects. |
| [KickChatTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/KickChatTests.cs) | Declares KickChatTests. Methods to explore: Parser\_reads\_plain\_text\_and\_rejects\_malformed\_or\_oversized\_messages, Settings\_reject\_unsafe\_addresses\_without\_overwriting\_existing\_credentials, Settings\_save\_and\_clear\_credentials\_together\_and\_mask\_the\_key. |
| [KickDeliveryStorageTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/KickDeliveryStorageTests.cs) | Declares KickDeliveryStorageTests. Methods to explore: Independent\_instances\_share\_the\_receipt\_and\_lease. |
| [KickDeliveryTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/KickDeliveryTests.cs) | Declares KickDeliveryTests. Methods to explore: Repeated\_delivery\_is\_forwarded\_only\_once, A\_failed\_send\_remains\_retryable, A\_concurrent\_duplicate\_is\_not\_acknowledged\_until\_the\_first\_finishes. |
| [KickEventTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/KickEventTests.cs) | Declares KickEventTests. Methods to explore: Only\_delivers\_signed\_chat\_for\_the\_configured\_channel, Checks\_the\_signed\_delivery\_timestamp. |
| [KickPublicKeyTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/KickPublicKeyTests.cs) | Declares KickPublicKeyTests. Methods to explore: Reads\_the\_public\_key\_from\_Kicks\_response\_and\_caches\_it, Missing\_key\_is\_an\_explicit\_failure, Oversized\_public\_key\_response\_is\_rejected. |
| [KickSignatureTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/KickSignatureTests.cs) | Declares KickSignatureTests. Methods to explore: Checks\_the\_exact\_headers\_and\_raw\_body. |
| [TwitchAccountAlertsTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/TwitchAccountAlertsTests.cs) | Twitch's permissions for alerts (0.12.0): connecting asks for what her alerts need, Twitch says what she approved, and connecting again while connected keeps her sign-in working until the new one is approved. Declares TwitchAccountAlertsTests, FixedNeeds. |
| [TwitchAccountTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/TwitchAccountTests.cs) | Connecting Twitch (0.11.0), against a strict fake Twitch API that checks every request against Twitch's docs: her own app's Client ID, the device code sign-in, checking the sign-in when Stream Studio starts and every hour, renewing it with one-time refresh tokens, losing it,... Declares TwitchAccountTests. |
| [TwitchAlertsTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/TwitchAlertsTests.cs) | When alerts listen to Twitch, and for what (0.12.0): only while alerts are on, Twitch is connected and she's live (or whenever Stream Studio is open, if she chose that), only for the kinds that are on and that she approved, and never again and again when Twitch refuses. Declares TwitchAlertsTests. |
| [TwitchApiTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/TwitchApiTests.cs) | Twitch's API as Stream Studio talks to it (0.11.0), and the strict fake it's tested against. Declares TwitchApiTests. |
| [TwitchChannelTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/TwitchChannelTests.cs) | Her viewer count and stream title on Twitch (0.11.0), against the strict fake Twitch API and the test clock. Declares TwitchChannelTests. |
| [TwitchEventSubParserTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/TwitchEventSubParserTests.cs) | Reading Twitch's EventSub messages (0.12.0), with payloads shaped like the examples in Twitch's docs (dev.twitch.tv/docs/eventsub/handling-websocket-events and eventsub-subscription-types). Declares TwitchEventSubParserTests. |
| [TwitchEventSubTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/TwitchEventSubTests.cs) | Twitch's EventSub WebSocket protocol (0.12.0), against a stand-in server on this PC: the welcome, subscribing after it, keepalives, Twitch moving the connection, close codes, pings, and messages sent twice. Nothing here reaches Twitch. Declares TwitchEventSubTests. |
| [TwitchFakes.cs](../../tests/StreamStudio.Core.Tests/Platforms/TwitchFakes.cs) | A clock that only moves when a test moves it. It lists the timers waiting on it, and fires them in order on the test's thread with no synchronization context, so the code they wake runs to its next wait before the test goes on. Declares WatchedTime, Checks, FakeTrouble, FakeReply, FakeGrant, FakeSubscription, FakeHold, SeenRequest, UnsizedContent, FakeTwitchApi, SharedLog, Recorder, FakeSoundKeys, TwitchTestSettings, LockedSecrets, TwitchRig. |
| [TwitchRewardsApiTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/TwitchRewardsApiTests.cs) | Declares TwitchRewardsApiTests. Methods to explore: Creating\_a\_reward\_starts\_disabled\_and\_keeps\_redemptions\_pending, Listing\_and\_deleting\_use\_manageable\_rewards\_and\_escape\_ids, Editing\_and\_pausing\_use\_the\_correct\_reward\_and\_request\_body. |
| [TwitchSoundRewardsTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/TwitchSoundRewardsTests.cs) | Declares TwitchSoundRewardsTests. Methods to explore: Creating\_reward\_enables\_it\_only\_after\_its\_sound\_is\_saved, A\_different\_account\_mapping\_cannot\_be\_modified, Missing\_sound\_cannot\_create\_or\_resume\_a\_reward. |
| [YouTubeAccountTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/YouTubeAccountTests.cs) | Declares YouTubeAccountTests. Methods to explore: Sign\_in\_saves\_and\_refreshes\_session\_and\_disconnect\_revokes\_it, Existing\_sign\_ins\_migrate\_their\_app\_credentials, Invalid\_connection\_attempt\_only\_changes\_the\_problem. |
| [YouTubeAuthorizationTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/YouTubeAuthorizationTests.cs) | Declares YouTubeAuthorizationTests. Methods to explore: Authorization\_uses\_PKCE\_and\_accepts\_matching\_state\_only\_once, Authorizations\_are\_random\_and\_expire, Rejects\_unsafe\_redirects. |
| [YouTubeBroadcastTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/YouTubeBroadcastTests.cs) | Declares YouTubeBroadcastTests. Methods to explore: Lists\_live\_and\_upcoming\_broadcasts\_across\_pages, Updating\_title\_preserves\_other\_mutable\_snippet\_fields, Chat\_respects\_poll\_interval\_and\_maps\_messages\_and\_removals. |
| [YouTubeChatTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/YouTubeChatTests.cs) | Declares YouTubeChatTests. Methods to explore: Chat\_connects\_for\_selected\_broadcast\_and\_clears\_on\_stop. |

## tests/StreamStudio.Core.Tests/Platforms/Twitch/Chat

| File | How to read it |
|---|---|
| [TwitchChatOptionsTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/Twitch/Chat/TwitchChatOptionsTests.cs) | Declares TwitchChatOptionsTests. Methods to explore: HerAppAlwaysUsesTwitch, ATestCopyCanUseAStandInOnThisPc, ATestCopyIgnoresAnythingButAStandInOnThisPc. |
| [TwitchChatParserTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/Twitch/Chat/TwitchChatParserTests.cs) | Declares TwitchChatParserTests. Methods to explore: ParsesChannelNames, ParsesTagsAndUnescapesValues, BuildsEmoteFragmentsUsingCodePoints. |
| [TwitchChatWebSocketTests.cs](../../tests/StreamStudio.Core.Tests/Platforms/Twitch/Chat/TwitchChatWebSocketTests.cs) | Declares TwitchChatWebSocketTests. Methods to explore: FakeServerHandshakePingSplitMessagesAndReconnect, NothingConnectsUntilChatIsWanted, NoRoomstateAndSuspendedNoticeFailFriendly. |

## tests/StreamStudio.Core.Tests/Presentation

| File | How to read it |
|---|---|
| [AlertsWordsTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/AlertsWordsTests.cs) | The Alerts page's words (0.12.0): plain, short and true. Declares AlertsWordsTests. |
| [DurationTextTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/DurationTextTests.cs) | Declares DurationTextTests. Methods to explore: A\_length\_reads\_like\_a\_clock, Part\_seconds\_are\_cut\_off\_and\_never\_rounded\_up, A\_negative\_length\_reads\_as\_nothing\_yet. |
| [FormValuesTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/FormValuesTests.cs) | Declares FormValuesTests. Methods to explore: TextIsWhatTheFieldSentOrTheFallbackWhenItSentNothing, OnlyATickedBoxIsChecked, NumbersThatCantBeReadKeepTheFallback. |
| [InOrderProgressTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/InOrderProgressTests.cs) | Declares InOrderProgressTests. Methods to explore: Reports\_are\_applied\_at\_once\_on\_the\_calling\_thread\_in\_order. |
| [RazorSnapshotGuardTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/RazorSnapshotGuardTests.cs) | A component's copy of its model's state must be taken while it draws. ShouldRender and OnParametersSet are skipped when a render is already queued, so a copy taken there can be stale (the Add a source window stayed on its choices). Declares RazorSnapshotGuardTests. |
| [StubInterface.cs](../../tests/StreamStudio.Core.Tests/Presentation/StubInterface.cs) | A stand-in for a big interface when a test uses only a few members: properties hold what the test sets, events are raised on demand, tasks finish at once, and On replaces any method. Declares StubInterface. |
| [StudioPresenterCameraBusyTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/StudioPresenterCameraBusyTests.cs) | Declares StudioPresenterCameraBusyTests. Methods to explore: CameraBusyMessageNamesDeviceAndOtherApp. |

## tests/StreamStudio.Core.Tests/Presentation/Camera

| File | How to read it |
|---|---|
| [CameraWindowPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Camera/CameraWindowPresenterTests.cs) | The camera window page's words: how the window is doing, what to do when it can't show, and the picker. Declares CameraWindowPresenterTests. |

## tests/StreamStudio.Core.Tests/Presentation/Changes

| File | How to read it |
|---|---|
| [HistoryWordsTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Changes/HistoryWordsTests.cs) | Every description in the history list is plain words, with no technical terms. Declares HistoryWordsTests. |

## tests/StreamStudio.Core.Tests/Presentation/Chat

| File | How to read it |
|---|---|
| [ChatListViewTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Chat/ChatListViewTests.cs) | Declares ChatListViewTests. Methods to explore: FollowingShowsEachMessageOnceOldestFirst, TheSameIdOnTwoPlatformsIsTwoMessages, WhileSheReadsOnlyRemovedMessagesGo. |
| [ChatOnStreamPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Chat/ChatOnStreamPresenterTests.cs) | Declares ChatOnStreamPresenterTests. Methods to explore: WhatTikTokGetsFollowsHerChoices, BeforeSheChoosesAnEngineTikTokGetsTheMiddle, ShowingChatOnTikTokIsOfferedOnlyWhereStreamStudioKeepsItOff. |
| [ChatPanelPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Chat/ChatPanelPresenterTests.cs) | Declares ChatPanelPresenterTests. Methods to explore: TikTokSaysPlainlyWhyItsCommentsCantShow, EachPlatformWithoutChatGetsOneNoteInGoLiveOrder, NotesAreOnlyForPlatformsSheStreamsToAndHasntDismissed. |
| [ChatWindowFeedTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Chat/ChatWindowFeedTests.cs) | What the chat window over a game shows, kept up to date from the shared chat feed (fake Twitch and YouTube sources behind the real feed, so the panel's filters and removals apply). Redraws are batched so the window stays light. Declares ChatWindowFeedTests. |
| [ChatWindowMessagesTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Chat/ChatWindowMessagesTests.cs) | The chat window's message rules (her answer: messages stay on screen until newer ones push them out). Newest at the bottom, from every platform, nothing fades; scrolling back holds what she's reading, and locking jumps back to the newest. Declares ChatWindowMessagesTests. |
| [ChatWindowPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Chat/ChatWindowPresenterTests.cs) | The chat window's words, its toolbar choices, and each message drawn as plain text. Declares ChatWindowPresenterTests. |

## tests/StreamStudio.Core.Tests/Presentation/CloudLibrary

| File | How to read it |
|---|---|
| [CloudFilesModelActionTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/CloudLibrary/CloudFilesModelActionTests.cs) | What the Cloud files page does when she acts on it (signs in, resyncs, clears) and when it opens and closes: that a request is only taken when it makes sense, that what she was shown is exactly what is sent to the sync, that a failure is said in plain words, and that a page... Declares CloudFilesModelActionTests. |
| [CloudFilesModelLoopTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/CloudLibrary/CloudFilesModelLoopTests.cs) | How the Cloud files page keeps itself live: how soon it looks again and why, what it does when the library can't be reached, and that an answer meant for a library she has since left never reaches the screen. The clock is the test's own, so every wait is exact. Declares CloudFilesModelLoopTests. |
| [CloudFilesModelRig.cs](../../tests/StreamStudio.Core.Tests/Presentation/CloudLibrary/CloudFilesModelRig.cs) | Who is listening to a fake's Changed event, so a test can prove the model let go of it. Declares Subscribers, FakeLister, FakeAccounts, FakeSignIn, CountedActivity, SyncAction, SyncCall, FakeSync, CloudFilesRig. |
| [CloudFilesPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/CloudLibrary/CloudFilesPresenterTests.cs) | The Cloud files list: which folder a file is in, how it is tagged and dated, how the list is searched and sorted, and what "Clear videos" would remove. Declares CloudFilesPresenterTests. |
| [CloudFilesSample.cs](../../tests/StreamStudio.Core.Tests/Presentation/CloudLibrary/CloudFilesSample.cs) | Library files for the Cloud files tests. Each role gets the kind and type the library keeps it as, unless a test says otherwise. Declares CloudFilesSample. |
| [CloudFilesWordsTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/CloudLibrary/CloudFilesWordsTests.cs) | The Cloud files page's words: plain, finished and true to what the page does. Declares CloudFilesWordsTests. |
| [SettingsTransferWordsTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/CloudLibrary/SettingsTransferWordsTests.cs) | Declares SettingsTransferWordsTests. Methods to explore: Everything\_the\_card\_says\_is\_plain. |

## tests/StreamStudio.Core.Tests/Presentation/Engine

| File | How to read it |
|---|---|
| [BuiltInObsWordingGuardTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Engine/BuiltInObsWordingGuardTests.cs) | Declares BuiltInObsWordingGuardTests. Methods to explore: BuiltInVisibleTextDoesNotSayObsExceptAllowedImportAndAppNames, WordingHelperRemovesObsFromSharedBuiltInMessages, AllowedByRule. |
| [VideoEnginePresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Engine/VideoEnginePresenterTests.cs) | Setting up and switching the video engine: the Go Live offer, the setup page, the report, Settings and the notices banner. Declares VideoEnginePresenterTests. |
| [WelcomeImportDetectorTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Engine/WelcomeImportDetectorTests.cs) | Declares WelcomeImportDetectorTests. Methods to explore: Dispose, FindsObsScenesWithExistenceChecksOnly, FindsStreamlabsCollectionOnlyWhenManifestAndCollectionExist. |

## tests/StreamStudio.Core.Tests/Presentation/GoLive

| File | How to read it |
|---|---|
| [GoLiveModelTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/GoLive/GoLiveModelTests.cs) | Declares GoLiveModelTests. Methods to explore: Redraws\_for\_a\_change\_in\_any\_service\_and\_once\_a\_second\_and\_stops\_after\_dispose, Redraws\_for\_the\_engine\_connection\_only\_when\_it\_connects\_or\_drops\_and\_for\_the\_recorder\_only\_when\_it\_starts\_or\_ends, Every\_change\_to\_its\_own\_state\_redraws\_even\_when\_nothing\_on\_the\_page\_changed. |
| [GoLivePresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/GoLive/GoLivePresenterTests.cs) | Declares GoLivePresenterTests. Methods to explore: StatusHeaderShowsLiveCount, StatusHeaderShowsReconnectingWhenObsIsPublishingButNoDestinationsAreLive, DestinationChipFormatsRetryAndLiveMbps. |

## tests/StreamStudio.Core.Tests/Presentation/News

| File | How to read it |
|---|---|
| [NewsWordsTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/News/NewsWordsTests.cs) | ShallotStudio is called News everywhere she looks, and every line on the page stays plain. Declares NewsWordsTests. |

## tests/StreamStudio.Core.Tests/Presentation/Obs

| File | How to read it |
|---|---|
| [ObsPagePresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Obs/ObsPagePresenterTests.cs) | Declares ObsPagePresenterTests. Methods to explore: StatusLineMapsState, ChecklistShowsStreamMatchStates, CanvasDetectsSixteenByNine. |
| [TwitchFixModelTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Obs/TwitchFixModelTests.cs) | Declares TwitchFixModelTests. Methods to explore: Shows\_the\_fix\_only\_while\_an\_old\_sign\_in\_is\_there\_and\_follows\_changes\_in\_the\_program\_and\_relay, Fixing\_asks\_first\_then\_shows\_progress\_and\_the\_result, A\_fix\_that\_throws\_says\_so\_and\_a\_second\_fix\_is\_ignored\_while\_one\_runs. |

## tests/StreamStudio.Core.Tests/Presentation/Recording

| File | How to read it |
|---|---|
| [RecorderPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Recording/RecorderPresenterTests.cs) | The words, numbers and buttons of the recorder window. Declares RecorderPresenterTests. |
| [RecordingsPickerPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Recording/RecordingsPickerPresenterTests.cs) | The words and numbers of My recordings: the button, each line of the list, sizes, lengths, dates and problems. Declares RecordingsPickerPresenterTests. |

## tests/StreamStudio.Core.Tests/Presentation/Settings

| File | How to read it |
|---|---|
| [AppVersionTextTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Settings/AppVersionTextTests.cs) | Declares AppVersionTextTests. Methods to explore: ShortVersionKeepsTheVersionAndAShortCommit. |
| [DiagnosticsBuilderTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Settings/DiagnosticsBuilderTests.cs) | Declares DiagnosticsBuilderTests. Methods to explore: DiagnosticsMasksSecretsEverywhere. |
| [SettingsPageModelTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Settings/SettingsPageModelTests.cs) | Declares SettingsPageModelTests. Methods to explore: Redraws\_for\_a\_change\_in\_any\_service\_and\_stops\_after\_dispose, Noting\_the\_same\_thing\_twice\_redraws\_once, Choosing\_the\_other\_engine\_waits\_for\_a\_yes\_and\_never\_while\_live. |

## tests/StreamStudio.Core.Tests/Presentation/Shortcuts

| File | How to read it |
|---|---|
| [ShortcutsPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Shortcuts/ShortcutsPresenterTests.cs) | Declares ShortcutsPresenterTests. Methods to explore: GoLiveWithTheEngineNeedsWhatTheGoLiveButtonNeedsAndARunningEngine, WithHerOwnObsTheShortcutsNeedObsAndHerPermission, StoppingDoesntNeedKeysOrTools. |

## tests/StreamStudio.Core.Tests/Presentation/Sounds

| File | How to read it |
|---|---|
| [SoundKeysPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Sounds/SoundKeysPresenterTests.cs) | The words for her sounds' keys (0.10.0): when they work and her test in plain words (not as a problem), the warning for keys her game would lose, the tip about good keys, and the tray balloon when some can't be used while she's live. Declares SoundKeysPresenterTests. |
| [SoundboardWindowPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Sounds/SoundboardWindowPresenterTests.cs) | What the pop-out soundboard shows (0.10.0): her boards to switch between, the board's sounds with their names, colours and keys as on the Soundboard page, whether her sound keys work right now, and the Test keys button. Declares SoundboardWindowPresenterTests. |

## tests/StreamStudio.Core.Tests/Presentation/Studio

| File | How to read it |
|---|---|
| [AddSourceModelTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/AddSourceModelTests.cs) | Declares AddSourceModelTests. Methods to explore: Choosing\_a\_camera\_names\_it\_loads\_the\_cameras\_and\_picks\_the\_first, The\_camera\_setup\_switch\_controls\_whether\_the\_new\_source\_is\_on, A\_device\_list\_that\_arrives\_after\_going\_back\_is\_dropped\_and\_its\_hidden\_helper\_removed. |
| [ArrangePresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/ArrangePresenterTests.cs) | Declares ArrangePresenterTests. Methods to explore: BringingToTheFrontStaysUnderTheAlertsOverlay, LockedThingsAreNeverMovedButCanStillChangePlaces, SaysWhyNothingChangedInPlainWords. |
| [ArrangeToolsModelTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/ArrangeToolsModelTests.cs) | Declares ArrangeToolsModelTests. Methods to explore: Dispose, Typing\_a\_position\_moves\_the\_thing\_says\_so\_and\_can\_be\_undone\_from\_the\_model, Something\_that\_is\_not\_a\_number\_is\_refused\_and\_saying\_it\_twice\_still\_changes\_the\_words. |
| [BuiltInEnginePresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/BuiltInEnginePresenterTests.cs) | Studio and Go Live when Stream Studio makes the picture with its built-in video engine: nothing waits for, or mentions, OBS. Declares BuiltInEnginePresenterTests. |
| [CameraFieldTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/CameraFieldTests.cs) | Declares CameraFieldTests. Methods to explore: Each\_field\_changes\_only\_its\_own\_setting\_from\_what\_the\_form\_sent, Nothing\_sent\_means\_none\_and\_the\_default\_colours, A\_value\_a\_list\_cannot\_have\_changes\_nothing. |
| [DuplicateDeviceWordsTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/DuplicateDeviceWordsTests.cs) | Declares DuplicateDeviceWordsTests. Methods to explore: TwoCopiesSayBothAndThreeSayAll, DifferentSetupsAreExplainedAndAreNotMixed, ABlockedShareSaysWhy. |
| [FaceLookEditorModelTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/FaceLookEditorModelTests.cs) | Declares FaceLookEditorModelTests. Methods to explore: DisposeAsync, Open, Save. |
| [GameCapturePresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/GameCapturePresenterTests.cs) | Declares GameCapturePresenterTests. Methods to explore: GamesCanBeAddedWhenTheEngineLoadedScreenCapture, WhenScreenCaptureDidntStartTheReasonSaysARestartUsuallyFixesIt, BlockedGameGetsABadgeAndOtherSourcesDont. |
| [HeadphonesPickerModelTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/HeadphonesPickerModelTests.cs) | Declares HeadphonesPickerModelTests. Methods to explore: Dispose, Undo\_then\_picking\_the\_same\_headphones\_again\_switches\_to\_them, Redo\_shows\_the\_headphones\_it\_switched\_to. |
| [HeadphonesWordsTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/HeadphonesWordsTests.cs) | Declares HeadphonesWordsTests. Methods to explore: Every\_sentence\_in\_HeadphonesWords\_is\_plain\_words, The\_sentences\_keep\_their\_wording. |
| [SavedLibraryModelTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/SavedLibraryModelTests.cs) | Declares SavedLibraryModelTests. Methods to explore: Dispose, Each\_menu\_choice\_reads\_back\_as\_what\_it\_asks\_for\_and\_other\_keys\_as\_nothing, A\_name\_must\_be\_given\_short\_enough\_and\_not\_be\_another\_ones. |
| [SourceSettingsModelTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/SourceSettingsModelTests.cs) | Declares SourceSettingsModelTests. Methods to explore: Opening\_a\_source\_reads\_its\_settings\_into\_the\_form, A\_read\_that\_finishes\_after\_the\_window\_closed\_and\_reopened\_is\_dropped, A\_change\_can\_be\_saved\_and\_the\_window\_then\_closes. |
| [StudioPresenterBranchTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/StudioPresenterBranchTests.cs) | Declares StudioPresenterBranchTests. Methods to explore: NavPillCoversOfflineBranches, LiveBadgeTruthTable, SceneTileStatusUsesProgramPreviewAndLive. |
| [StudioPresenterTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Studio/StudioPresenterTests.cs) | Declares StudioPresenterTests. Methods to explore: NavPillDoesNotSayLiveWhenOnlyDestinationIsRetrying, NavPillCountsLiveDestinationsAndUsesEarliestLiveUptime, NavPillCoversConnectingAndNoPlatformBranches. |

## tests/StreamStudio.Core.Tests/Presentation/Tools

| File | How to read it |
|---|---|
| [StageEditorMathTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Tools/StageEditorMathTests.cs) | Declares StageEditorMathTests. Methods to explore: KeepVisibleLeavesAtLeastFortyPixelsOnStage, NameChipGoesInsideWhenTheSpaceAboveIsTaken, AutoPlacedItemsKeepTheirNameChipsClearOfEachOther. |
| [StageItemsTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Tools/StageItemsTests.cs) | Declares StageItemsTests, StagePlacementTests. Methods to explore: Sample, FromStudioOrdersByZThenKindThenListAndAddsChatOnlyWhenEnabled, ASceneLeavesOutTextsThatBelongToOtherScenes. |
| [StudioItemListTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Tools/StudioItemListTests.cs) | Declares StudioItemListTests. Methods to explore: Dispose, AddingPicksTheNewOneAndPutsItInFrontOfEverything, ChangesToTheSameFieldInARowAreOneUndoStep. |

## tests/StreamStudio.Core.Tests/Presentation/Widgets

| File | How to read it |
|---|---|
| [WidgetsPresentationTests.cs](../../tests/StreamStudio.Core.Tests/Presentation/Widgets/WidgetsPresentationTests.cs) | Declares WidgetsPresentationTests. Methods to explore: GoalProgressFormatsUnitsCurrencyAndPercentages, GoalTemplatesHaveExpectedDefaults, NewWidgetsUseFreeNonOverlappingSafeZoneSpots. |

## tests/StreamStudio.Core.Tests/Processes

| File | How to read it |
|---|---|
| [HelperProcessesTests.cs](../../tests/StreamStudio.Core.Tests/Processes/HelperProcessesTests.cs) | These start real, harmless programs: copies of Windows' ping.exe (pinging this PC) placed in a temporary Stream Studio folder, standing in for FFmpeg, MediaMTX and the engine's helpers. Only processes a test started are ended. Declares HelperProcessesTests. |
| [HelperSweepTests.cs](../../tests/StreamStudio.Core.Tests/Processes/HelperSweepTests.cs) | Declares HelperSweepTests. Methods to explore: AHelperAnEarlierRunLeftBehindIsEnded, StreamlabsIsNeverTouchedEvenIfTheMarkerNamesItExactly, AProgramWithTheSameNameInAnotherFolderIsNeverTouched. |
| [ToolRunnerTests.cs](../../tests/StreamStudio.Core.Tests/Processes/ToolRunnerTests.cs) | Running a helper program and waiting for it: for real with Windows' own command prompt where it starts in place (the tools' quick checks), and against made-up programs for what happens when waiting is cancelled. Declares ToolRunnerTests. |

## tests/StreamStudio.Core.Tests/Recording

| File | How to read it |
|---|---|
| [CommentaryCutsTests.cs](../../tests/StreamStudio.Core.Tests/Recording/CommentaryCutsTests.cs) | Declares CommentaryCutsTests. Methods to explore: Reads\_silences\_including\_one\_still\_open\_at\_the\_end, Cuts\_long\_pauses\_but\_keeps\_a\_little\_breathing\_room\_around\_her\_words, Splits\_at\_her\_marks\_inside\_kept\_pieces\_and\_ignores\_marks\_in\_cut\_pauses. |
| [CommentaryEditPlannerTests.cs](../../tests/StreamStudio.Core.Tests/Recording/CommentaryEditPlannerTests.cs) | Running FFmpeg and ffprobe to find the pauses in a commentary video, against made-up programs. Declares CommentaryEditPlannerTests. |
| [LibraryRig.cs](../../tests/StreamStudio.Core.Tests/Recording/LibraryRig.cs) | A real My recordings, working on real files in a folder made for one test. The clock is made up, the log is kept, and there are helpers for putting sound files where a test needs them. The folder is removed afterwards. Declares LibraryRig, ChangeCounter. |
| [OfflineRecordingTests.cs](../../tests/StreamStudio.Core.Tests/Recording/OfflineRecordingTests.cs) | Declares OfflineRecordingTests. Methods to explore: A\_closed\_activity\_gate\_prevents\_an\_in\_app\_recording\_start, Records\_to\_a\_local\_file\_and\_waits\_for\_completion\_before\_claiming\_it\_is\_saved, Recording\_asks\_the\_engine\_with\_the\_same\_requests. |
| [RecorderFakes.cs](../../tests/StreamStudio.Core.Tests/Recording/RecorderFakes.cs) | A device being listened to, that sends whatever the test gives it. Declares FakeAudioInput, FakeAudioInputFactory, FakeAudioCatalog, FakeRecorderHost. |
| [RecordingFakes.cs](../../tests/StreamStudio.Core.Tests/Recording/RecordingFakes.cs) | My recordings, in memory: it keeps what it's told to, remembers what it was asked and fails when a test says so. Declares FakeRecordingLibrary, FakeRecordingOutput. |
| [RecordingFilesTests.cs](../../tests/StreamStudio.Core.Tests/Recording/RecordingFilesTests.cs) | The rules for the files My recordings keeps: what counts as an id and a format, where a sound may be, and how a failure is described without saying what it was about. Declares RecordingFilesTests. |
| [RecordingLibraryImportTests.cs](../../tests/StreamStudio.Core.Tests/Recording/RecordingLibraryImportTests.cs) | Bringing sounds that already exist (the soundboard's, for one) into My recordings: copied in once, safe to repeat, and the files they came from are only ever read. Declares RecordingLibraryImportTests. |
| [RecordingLibraryRecoveryTests.cs](../../tests/StreamStudio.Core.Tests/Recording/RecordingLibraryRecoveryTests.cs) | When the list of recordings on the drive is missing, damaged, half-written, locked or full of things nobody should trust, no sound file is lost, nothing outside the folder is touched, and nothing is thrown at the page. Declares RecordingLibraryRecoveryTests. |
| [RecordingLibraryTests.cs](../../tests/StreamStudio.Core.Tests/Recording/RecordingLibraryTests.cs) | My recordings as the rest of the app uses it: keep a sound, list it, rename it, delete it, use it, play it. All of it is on real files in a folder made for each test. Declares RecordingLibraryTests. |
| [RecordingNamesTests.cs](../../tests/StreamStudio.Core.Tests/Recording/RecordingNamesTests.cs) | What she calls a recorded sound is made safe to use as a file's name. Declares RecordingNamesTests. |
| [RecordingPlayerTests.cs](../../tests/StreamStudio.Core.Tests/Recording/RecordingPlayerTests.cs) | Playing a recording for a preview: one at a time, the first ends when another starts, a sound ends by itself when it is over, and nothing ever throws into the page. The speaker is a pretend one, so none of this makes a sound. Declares RecordingPlayerTests. |
| [RecordingStorageTests.cs](../../tests/StreamStudio.Core.Tests/Recording/RecordingStorageTests.cs) | Declares RecordingStorageTests. Methods to explore: Dispose, Cleanup\_is\_off\_by\_default\_and\_preserves\_existing\_recordings, Cleanup\_only\_removes\_completed\_app\_managed\_full\_streams. |
| [RecordingTimelineTests.cs](../../tests/StreamStudio.Core.Tests/Recording/RecordingTimelineTests.cs) | The recording itself: sources added in at the moment they were heard, never longer than a minute. Declares RecordingTimelineTests. |
| [SessionRig.cs](../../tests/StreamStudio.Core.Tests/Recording/SessionRig.cs) | A recorder session with fake devices, a clock the test moves, and a folder of its own to save in. Declares SessionRig. |
| [StreamRecordingTests.cs](../../tests/StreamStudio.Core.Tests/Recording/StreamRecordingTests.cs) | Declares StreamRecordingTests. Methods to explore: Only\_the\_requested\_phrase\_with\_confident\_recognition\_triggers\_a\_clip, The\_voice\_phrase\_can\_be\_changed\_and\_compares\_whole\_normalized\_words, Turning\_recording\_off\_never\_starts\_a\_capture\_and\_clipping\_explains\_why\_it\_cannot\_run. |
| [TestSounds.cs](../../tests/StreamStudio.Core.Tests/Recording/TestSounds.cs) | Made-up sound files for My recordings' tests. Declares TestSounds. |
| [Tone.cs](../../tests/StreamStudio.Core.Tests/Recording/Tone.cs) | Made-up sound for the recorder's tests. Declares Tone. |
| [TrimSuggestionTests.cs](../../tests/StreamStudio.Core.Tests/Recording/TrimSuggestionTests.cs) | Where trimming starts: the quiet before the first sound and after the last is cut, with a little kept either side. Declares TrimSuggestionTests. |

## tests/StreamStudio.Core.Tests/Relay

| File | How to read it |
|---|---|
| [DestinationUrlTests.cs](../../tests/StreamStudio.Core.Tests/Relay/DestinationUrlTests.cs) | Declares DestinationUrlTests. Methods to explore: BuildPreservesTikTokQueryString, CleanRemovesWhitespaceQuotesAndZeroWidthCharacters, BuildReturnsFriendlyErrors. |
| [LanIngestTests.cs](../../tests/StreamStudio.Core.Tests/Relay/LanIngestTests.cs) | "Allow OBS on another PC": which computers may send, found without touching a real network. Declares LanIngestTests. |
| [MediaMtxApiTests.cs](../../tests/StreamStudio.Core.Tests/Relay/MediaMtxApiTests.cs) | How Stream Studio tells the running relay who may send to it: through MediaMTX's control port on this PC, so a new address for her other PC applies even when MediaMTX misses its rewritten settings file. Declares MediaMtxApiTests. |
| [MediaMtxPublisherRulesTests.cs](../../tests/StreamStudio.Core.Tests/Relay/MediaMtxPublisherRulesTests.cs) | Who may send the picture to the relay, and whether a second sender can push hers off, in both of "Allow OBS on another PC"'s modes. Declares MediaMtxPublisherRulesTests. |
| [RelayEngineFactory.cs](../../tests/StreamStudio.Core.Tests/Relay/RelayEngineFactory.cs) | Declares RelayEngineFactory. Methods to explore: Create. |
| [RelayEngineTests.cs](../../tests/StreamStudio.Core.Tests/Relay/RelayEngineTests.cs) | Declares RelayEngineTests, RelayTestFixture, FakeSecrets, FakeTools, FakeMediaMtxApi, FakeVerticalPictureEngine, ScriptedProcessLauncher, FakeProcessKind, FakeChildProcess, PushStream, RecordingInputStream, ListLogger, FakeLan, FakeSecureCheck, FakeTrustedRoots, HeldTitle. Methods to explore: StartWithToolsNotReady\_IsStoppedWithToolsProblem\_AndStartsWhenToolsChange, Start\_GoesStartingThenWaitingForObs\_ThenLiveWhenPathAppears\_ThenBackToWaitingWhenItDisappears, Start\_PortBusy\_IsErrorWithPortMessage. |
| [RelayHelperTests.cs](../../tests/StreamStudio.Core.Tests/Relay/RelayHelperTests.cs) | Declares RelayHelperTests. Methods to explore: MediaMtxConfigUsesHashesDisablesMoqAndAvoidsDeprecatedKeys, MediaMtxConfig\_takes\_TikToks\_own\_picture\_only\_from\_this\_PC\_and\_lets\_the\_relay\_read\_it, TikToks\_own\_picture\_is\_forwarded\_as\_it\_is\_without\_an\_encoder. |
| [RelayLanIngestEngineTests.cs](../../tests/StreamStudio.Core.Tests/Relay/RelayLanIngestEngineTests.cs) | "Allow OBS on another PC" as the relay runs it: where it listens, who may send, and what Settings shows. The home network is made up (FakeLan), so nothing listens beyond this PC and nothing is looked up for real. Declares RelayLanIngestEngineTests. |
| [RelaySecureConnectionTests.cs](../../tests/StreamStudio.Core.Tests/Relay/RelaySecureConnectionTests.cs) | Platforms with a secure connection: Windows checks the server before FFmpeg sends anything, FFmpeg checks it again, and when it can't be trusted her key isn't sent, Go Live says so in plain words, and Stream Studio keeps trying. Declares RelaySecureConnectionTests. |
| [RelaySupervisorTests.cs](../../tests/StreamStudio.Core.Tests/Relay/RelaySupervisorTests.cs) | Declares RelaySupervisorTests. Methods to explore: Backoff\_Is\_2\_5\_10\_20\_30\_30, Backoff\_ResetsAfterAttemptLive30s, Backoff\_NotResetForShortAttemptAfterLongOne. |
| [RelayVerticalPictureTests.cs](../../tests/StreamStudio.Core.Tests/Relay/RelayVerticalPictureTests.cs) | With the built-in engine, TikTok gets the engine's own vertical picture (her TikTok layout), and the relay only forwards it. It falls back to the middle of the normal picture, as before, when that can't work. Declares RelayVerticalPictureTests. |
| [SecureServerTests.cs](../../tests/StreamStudio.Core.Tests/Relay/SecureServerTests.cs) | Secure connections to the platforms: which server addresses are secure, the warning and one-click switch for ones that aren't, FFmpeg's certificate options, and the plain words when a secure connection fails. Synthetic values only. Declares SecureServerTests. |
| [TrustedRootsFileTests.cs](../../tests/StreamStudio.Core.Tests/Relay/TrustedRootsFileTests.cs) | FFmpeg's list of trusted certificate authorities. Only made-up certificates are used, except the Refresh tests that don't make up their own list, which read (never change) Windows' own lists. Declares TrustedRootsFileTests. |

## tests/StreamStudio.Core.Tests/Repo

| File | How to read it |
|---|---|
| [EnginePreviewScriptTests.cs](../../tests/StreamStudio.Core.Tests/Repo/EnginePreviewScriptTests.cs) | The page reads the live picture with its own copy of the layout; a mismatch would only show as a blank or garbled picture. Declares EnginePreviewScriptTests. |
| [FaceModelPrivacyTests.cs](../../tests/StreamStudio.Core.Tests/Repo/FaceModelPrivacyTests.cs) | The face models run on Microsoft's ONNX Runtime, which writes usage notes about every model it opens to Windows' diagnostics log unless told not to. Telling it has to happen before the first model opens, so models are opened in one place that does it first, and nowhere else. Declares FaceModelPrivacyTests. |
| [InstallLatestScriptTests.test.mjs](../../tests/StreamStudio.Core.Tests/Repo/InstallLatestScriptTests.test.mjs) | Start with: productVersion; olderVersion; fixture. |
| [StylesheetSyntaxTests.cs](../../tests/StreamStudio.Core.Tests/Repo/StylesheetSyntaxTests.cs) | Browsers drop invalid CSS without any error. One unclosed var( swallows every rule after it, and in the scoped-CSS bundle that includes every later component's styles. These checks catch that kind of typo in the build. Declares StylesheetSyntaxTests, StylesheetChecker. |

## tests/StreamStudio.Core.Tests

| File | How to read it |
|---|---|
| [ScaffoldTests.cs](../../tests/StreamStudio.Core.Tests/ScaffoldTests.cs) | Declares ScaffoldTests. Methods to explore: VerticalSafeZoneIsTheCentre9By16Strip, MediaIdsAreStrict, StudioStateRoundTripsThroughJson. |
| [StreamStudio.Core.Tests.csproj](../../tests/StreamStudio.Core.Tests/StreamStudio.Core.Tests.csproj) | Build definition for StreamStudio.Core.Tests. References: StreamStudio.Core.csproj, StreamStudio.KickWebhook.csproj, StreamStudio.CloudLibrary.csproj. |

## tests/StreamStudio.Core.Tests/Security

| File | How to read it |
|---|---|
| [SecretMaskerTests.cs](../../tests/StreamStudio.Core.Tests/Security/SecretMaskerTests.cs) | Declares SecretMaskerTests. Methods to explore: The\_profile\_folder\_is\_shown\_as\_a\_placeholder\_in\_either\_slash\_style, MasksExactUrlEncodedSegmentsAndQueryValuesLongestFirst, SafetyNetMasksLikelySecrets. |
| [SecretStoreRegressionTests.cs](../../tests/StreamStudio.Core.Tests/Security/SecretStoreRegressionTests.cs) | Declares SecretStoreRegressionTests. Methods to explore: Dispose, LoadedValuesAreRegisteredAndRemoveWorks, SetRegistersBeforeSaveAndSaveFailureDoesNotThrow. |
| [SecretStoreTests.cs](../../tests/StreamStudio.Core.Tests/Security/SecretStoreTests.cs) | Declares SecretStoreTests. Methods to explore: Dispose, RoundTripsEncryptedSecretsAndRaisesChanged, UnreadableSecretFileIsMovedAside. |
| [WebAddressSecretsTests.cs](../../tests/StreamStudio.Core.Tests/Security/WebAddressSecretsTests.cs) | Declares WebAddressSecretsTests. Methods to explore: ClassifiesPrivateWebAddresses, EveryStreamlabsWidget, EveryStreamlabsWidgetIsPrivateAndShownByItsFriendlyName. |
| [WebPageSourcesTests.cs](../../tests/StreamStudio.Core.Tests/Security/WebPageSourcesTests.cs) | Declares WebPageSourcesTests. Methods to explore: Knows\_Stream\_Studios\_own\_overlay\_page\_on\_this\_PC, Knows\_a\_chat\_box\_from\_another\_site\_the\_way\_bringing\_scenes\_over\_does. |

## tests/StreamStudio.Core.Tests/Settings

| File | How to read it |
|---|---|
| [CameraWindowSettingsTests.cs](../../tests/StreamStudio.Core.Tests/Settings/CameraWindowSettingsTests.cs) | The camera window's settings: closed on her first camera in its default spot to begin with, everything about it kept across a restart, and the limits that keep a damaged file from losing the window. Declares CameraWindowSettingsTests. |
| [ChatWindowSettingsTests.cs](../../tests/StreamStudio.Core.Tests/Settings/ChatWindowSettingsTests.cs) | 0.9.0's chat window settings: what it starts with, the Ctrl+Alt+C shortcut that existing settings files get once (and that stays cleared or changed the way she leaves it), and the limits that keep a damaged file from making the window unreadable or lost. Declares ChatWindowSettingsTests. |
| [RecorderSettingsTests.cs](../../tests/StreamStudio.Core.Tests/Settings/RecorderSettingsTests.cs) | 0.13.0's sound recorder settings: both the microphone and the speakers on, each on the device Windows uses, the choices kept across a restart, and the limit that keeps a damaged file from pointing it at a device that can't exist. Declares RecorderSettingsTests. |
| [SecureServersMigrationTests.cs](../../tests/StreamStudio.Core.Tests/Settings/SecureServersMigrationTests.cs) | 0.8.0 moves Twitch and YouTube servers that still have the old defaults (no secure connection) to the secure ones, once, and keeps everything else she set, including any server she typed herself. Declares SecureServersMigrationTests. |
| [SettingsServiceRegressionTests.cs](../../tests/StreamStudio.Core.Tests/Settings/SettingsServiceRegressionTests.cs) | Declares SettingsServiceRegressionTests. Methods to explore: Dispose, MissingFileLoadsDefaultsWithoutWarning, BrandNewInstallUsesBuiltInEngine. |
| [SettingsServiceTests.cs](../../tests/StreamStudio.Core.Tests/Settings/SettingsServiceTests.cs) | Declares SettingsServiceTests. Methods to explore: Dispose, NormalizesDestinationsAndPorts, Recording\_cleanup\_defaults\_off\_and\_damaged\_limits\_return\_to\_safe\_values. |
| [SoundboardWindowSettingsTests.cs](../../tests/StreamStudio.Core.Tests/Settings/SoundboardWindowSettingsTests.cs) | 0.10.0's pop-out soundboard settings: closed with no board or spot picked to begin with, everything about it kept across a restart (but never a key test), and the limits that keep a damaged file from losing the window or pointing it at a board that can't exist. Declares SoundboardWindowSettingsTests. |

## tests/StreamStudio.Core.Tests/SettingsTransfer

| File | How to read it |
|---|---|
| [SettingsCipherTests.cs](../../tests/StreamStudio.Core.Tests/SettingsTransfer/SettingsCipherTests.cs) | Declares SettingsCipherTests. Methods to explore: What\_is\_locked\_opens\_with\_the\_same\_password, A\_wrong\_password\_doesnt\_open\_it, A\_copy\_cut\_short\_at\_a\_piece\_boundary\_or\_changed\_doesnt\_open. |
| [SettingsTransferTests.cs](../../tests/StreamStudio.Core.Tests/SettingsTransfer/SettingsTransferTests.cs) | Settings saved on one PC and brought to another, through the real uploader, downloader, lock and swap. Declares SettingsTransferTests. |

## tests/StreamStudio.Core.Tests/Shallot

| File | How to read it |
|---|---|
| [ShallotBroadcastTests.cs](../../tests/StreamStudio.Core.Tests/Shallot/ShallotBroadcastTests.cs) | Declares ShallotBroadcastTests. Methods to explore: SelectedDefault, Takes\_managed\_graphics\_without\_copying\_private\_script, Reuses\_managed\_items\_and\_preserves\_layout. |
| [ShallotServiceTests.cs](../../tests/StreamStudio.Core.Tests/Shallot/ShallotServiceTests.cs) | Declares ShallotServiceTests. Methods to explore: Dispose, Private\_run\_down\_and\_script\_survive\_saving, Normalizes\_rundown\_values\_and\_repairs\_ids. |

## tests/StreamStudio.Core.Tests/SharedLibrary

| File | How to read it |
|---|---|
| [CreatorLibraryContractTests.cs](../../tests/StreamStudio.Core.Tests/SharedLibrary/CreatorLibraryContractTests.cs) | Declares CreatorLibraryContractTests. Methods to explore: ActualReelForgeFixtureRoundTripsWithItsClosedDependencySet, UnknownDocumentFieldsSurviveButDoNotMakeTheEnvelopeLossless, ANewerEnvelopeIsNotReadOrWrittenAsTheCurrentVersion. |

## tests/StreamStudio.Core.Tests/Shell

| File | How to read it |
|---|---|
| [BlazorWebViewInternalsTests.cs](../../tests/StreamStudio.Core.Tests/Shell/BlazorWebViewInternalsTests.cs) | The window takes BlazorWebView's own new-window handler off the browser by finding two private members by name (BlazorWebViewInternals). Declares BlazorWebViewInternalsTests. |
| [CameraWindowPlacementTests.cs](../../tests/StreamStudio.Core.Tests/Shell/CameraWindowPlacementTests.cs) | Where the camera window opens and how it resizes. Two made-up screens: the main screen, 3440×1440 at 100%, and a 3840×2160 screen at 150% above it at (-169, -2160). Everything is in screen pixels. Declares CameraWindowPlacementTests. |
| [ChatWindowDragTests.cs](../../tests/StreamStudio.Core.Tests/Shell/ChatWindowDragTests.cs) | Where the chat window goes while the streamer drags it. Two made-up screens: the main screen, 3440×1440 at 100% where a game runs, and a 3840×2160 screen at 150% above it, so everything on it has negative Top. Declares ChatWindowDragTests. |
| [ChatWindowPlacementTests.cs](../../tests/StreamStudio.Core.Tests/Shell/ChatWindowPlacementTests.cs) | Where the chat window over a game opens. Two made-up screens: the main screen, 3440×1440 at 100% where a game runs, and a 3840×2160 screen at 150% above it, so everything on it has negative Top. Placements are in screen pixels. Declares ChatWindowPlacementTests. |
| [CloseQuestionsTests.cs](../../tests/StreamStudio.Core.Tests/Shell/CloseQuestionsTests.cs) | Declares CloseQuestionsTests. Methods to explore: Create, A\_question\_that\_never\_reaches\_the\_screen\_is\_asked\_with\_the\_message\_box\_after\_two\_seconds, The\_pages\_question\_is\_taken\_away\_before\_the\_message\_box\_opens. |
| [ExitWatchdogTests.cs](../../tests/StreamStudio.Core.Tests/Shell/ExitWatchdogTests.cs) | Declares ExitWatchdogTests. Methods to explore: AQuitThatIsStillStuckWhenTimeRunsOutIsEnded, AQuitThatFinishesInTimeIsLeftAlone, ItSaysHowMuchTimeIsLeftOnlyWhileItCountsDown. |
| [PageSandboxTests.cs](../../tests/StreamStudio.Core.Tests/Shell/PageSandboxTests.cs) | Declares PageSandboxTests. Methods to explore: TheHeaderIsOneSandboxPolicyThatLeavesOutEveryWayToOpenAWindowOrLeaveThePage, BlocksNewWindowsWhenTheSandboxDoesNotAllowPopups, DoesNotBlockNewWindowsWithoutASandboxOrWhenItAllowsPopups. |
| [PopOutWindowControllerTests.cs](../../tests/StreamStudio.Core.Tests/Shell/PopOutWindowControllerTests.cs) | What the chat window, the pop-out soundboard and the camera window do alike, apart from drawing them: when their window is told about a change, and when their listeners hear about it. Each window's own tests cover the rest. Declares PopOutWindowControllerTests. |
| [QuitDecisionTests.cs](../../tests/StreamStudio.Core.Tests/Shell/QuitDecisionTests.cs) | Declares QuitDecisionTests. Methods to explore: TheXButtonQuitsHidesOrAsks, TheOneTimeQuestionIsRememberedOnlyWhenTicked, TheLiveQuestionNeverChangesTheSetting. |
| [RestorableWindowRegistrationTests.cs](../../tests/StreamStudio.Core.Tests/Shell/RestorableWindowRegistrationTests.cs) | Declares RestorableWindowRegistrationTests. Methods to explore: A\_window\_that\_cant\_be\_made\_doesnt\_keep\_the\_others\_from\_opening\_again\_or\_closing. |
| [ShellUtilityTests.cs](../../tests/StreamStudio.Core.Tests/Shell/ShellUtilityTests.cs) | Declares ShellUtilityTests. Methods to explore: SingleInstanceNamesAreStableCaseInsensitiveAndRootSpecific, WindowPlacementCentersOffScreenWindows, WindowPlacementKeepsVisibleWindowAndMaximizedState. |
| [SoundboardWindowPlacementTests.cs](../../tests/StreamStudio.Core.Tests/Shell/SoundboardWindowPlacementTests.cs) | Where the pop-out soundboard opens (0.10.0). Two made-up screens: the main screen, 3440×1440 at 100% where a game runs, and a 3840×2160 screen at 150% above it at (-169, -2160), so everything on it has negative Top. Placements are in screen pixels. Declares SoundboardWindowPlacementTests. |
| [StallWatchTests.cs](../../tests/StreamStudio.Core.Tests/Shell/StallWatchTests.cs) | Declares StallWatchTests. Methods to explore: AWindowThatKeepsAnsweringIsNeverReported, AFreezeIsReportedOnceAndItsEndSaysHowLongItLasted, TimeThePcSpentAsleepIsNotAFreeze. |
| [StudioActivityTests.cs](../../tests/StreamStudio.Core.Tests/Shell/StudioActivityTests.cs) | Declares StudioActivityTests. Methods to explore: Busy\_says\_what\_is\_running, Changed\_is\_raised\_when\_a\_recording\_starts\_or\_stops\_so\_the\_Settings\_page\_unlocks. |

## tests/StreamStudio.Core.Tests/Sounds/Recorder

| File | How to read it |
|---|---|
| [AudioConverterTests.cs](../../tests/StreamStudio.Core.Tests/Sounds/Recorder/AudioConverterTests.cs) | What a device hands over (any rate, any number of channels, any sample size) becomes plain stereo decimals. Declares AudioConverterTests. |
| [RecorderSessionDeviceTests.cs](../../tests/StreamStudio.Core.Tests/Sounds/Recorder/RecorderSessionDeviceTests.cs) | Which devices the recorder listens to, and what it says when it can't. Declares RecorderSessionDeviceTests. |
| [RecorderSessionRecordingTests.cs](../../tests/StreamStudio.Core.Tests/Sounds/Recorder/RecorderSessionRecordingTests.cs) | What the recorder keeps while it records: both sources mixed, each in its right place in time. Declares RecorderSessionRecordingTests. |
| [RecorderSessionReviewTests.cs](../../tests/StreamStudio.Core.Tests/Sounds/Recorder/RecorderSessionReviewTests.cs) | What she can do with a recording once it's made: trim it, listen, name it, save it, record again or throw it away. Declares RecorderSessionReviewTests. |
| [SoundRecorderTests.cs](../../tests/StreamStudio.Core.Tests/Sounds/Recorder/SoundRecorderTests.cs) | The recorder as a page uses it: ask for a sound, get a file back or nothing. Declares SoundRecorderTests. |
| [SoundboardImporterTests.cs](../../tests/StreamStudio.Core.Tests/Sounds/Recorder/SoundboardImporterTests.cs) | Bringing the sounds already on her soundboards into My recordings: soundboards saved by 0.13.0 are read as they are, nothing on the soundboard or in the media folder is changed, and anything missing, damaged or untrustworthy is skipped. Declares SoundboardImporterTests. |

## tests/StreamStudio.Core.Tests/Sounds

| File | How to read it |
|---|---|
| [SoundTagsTests.cs](../../tests/StreamStudio.Core.Tests/Sounds/SoundTagsTests.cs) | Declares SoundTagsTests. Methods to explore: Tag\_groups\_are\_shared\_but\_tags\_are\_stored\_on\_each\_sound, Choices\_are\_grouped\_and\_any\_selected\_tag\_matches\_a\_sound, Groups\_with\_sounds\_include\_ancestors\_and\_handle\_cycles\_and\_missing\_groups. |
| [SoundboardGroupsTests.cs](../../tests/StreamStudio.Core.Tests/Sounds/SoundboardGroupsTests.cs) | Declares SoundboardGroupsTests. Methods to explore: Names\_are\_required\_unique\_across\_the\_board\_and\_case\_insensitive, Rename\_rechecks\_board\_wide\_uniqueness\_inside\_the\_update, Choices\_are\_in\_folder\_order\_and\_show\_the\_full\_path\_with\_new\_group\_last. |
| [SoundboardWindowControllerTests.cs](../../tests/StreamStudio.Core.Tests/Sounds/SoundboardWindowControllerTests.cs) | The pop-out soundboard, apart from drawing it: it opens only when she pops it out, closes, and opens again next time when it was open as Stream Studio quit. The window itself is a fake. Declares SoundboardWindowControllerTests. |
| [SoundboardWindowModelTests.cs](../../tests/StreamStudio.Core.Tests/Sounds/SoundboardWindowModelTests.cs) | What the open pop-out soundboard shows and does: clicking a sound plays it exactly as the Soundboard page does, she can switch boards (a deleted one falls back to her first), and it only redraws when something she can see changed. Declares SoundboardWindowModelTests. |

## tests/StreamStudio.Core.Tests/Storage

| File | How to read it |
|---|---|
| [AppPathsTests.cs](../../tests/StreamStudio.Core.Tests/Storage/AppPathsTests.cs) | Declares AppPathsTests. Methods to explore: StreamStudioDataRootKeepsThePortableLayout, VelopackInstallKeepsMachineDataBesideTheInstallRoot, EnsureCreatedCreatesAllLocalDataFolders. |
| [AtomicFileTests.cs](../../tests/StreamStudio.Core.Tests/Storage/AtomicFileTests.cs) | Declares AtomicFileTests. Methods to explore: Dispose, Writing\_text\_replaces\_the\_file\_and\_leaves\_no\_temporary\_file, Writing\_text\_keeps\_the\_byte\_order\_mark\_only\_when\_the\_encoding\_has\_one. |
| [EmoteExporterTests.cs](../../tests/StreamStudio.Core.Tests/Storage/EmoteExporterTests.cs) | Declares EmoteExporterTests. Methods to explore: Exporter, FullSet, Saves\_one\_png\_per\_twitch\_size. |
| [InMemoryStateStore.cs](../../tests/StreamStudio.Core.Tests/Storage/InMemoryStateStore.cs) | A saved state kept in memory and changed the way the real stores change theirs: each update works on a copy, publishes it and then raises Changed. It counts the updates, remembers the words each came with, and can fail like a full disk. Declares InMemoryStateStore, InMemorySettings, InMemoryStudio. |
| [MediaCleanupTests.cs](../../tests/StreamStudio.Core.Tests/Storage/MediaCleanupTests.cs) | Declares MediaCleanupTests. Methods to explore: Dispose, DeletesOnlyOldTmpAndUnreferencedMedia, LoadWarningDeletesOnlyTmpFiles. |
| [MediaLibraryTests.cs](../../tests/StreamStudio.Core.Tests/Storage/MediaLibraryTests.cs) | Declares MediaLibraryTests. Methods to explore: Dispose, SniffsSupportedTypes, Samples. |
| [MediaRegressionTests.cs](../../tests/StreamStudio.Core.Tests/Storage/MediaRegressionTests.cs) | Declares MediaRegressionTests. Methods to explore: Dispose, RejectsAdtsAndUnsupportedTypesWithExactMessage, WrongExtensionSniffsAndWebmIsVisualSticker. |
| [PathGuardTests.cs](../../tests/StreamStudio.Core.Tests/Storage/PathGuardTests.cs) | Declares PathGuardTests. Methods to explore: A\_path\_counts\_only\_when\_it\_is\_inside\_the\_folder, The\_folder\_itself\_is\_not\_inside\_itself, Letter\_case\_and\_a\_trailing\_slash\_make\_no\_difference. |
| [SavedFileShapeTests.cs](../../tests/StreamStudio.Core.Tests/Storage/SavedFileShapeTests.cs) | Guard rails for what is written to disk: property and enum names are the file format, so renaming one silently loses what people saved. Each test reads a file written by an earlier version, and checks the names that must stay. Declares SavedFileShapeTests. |
| [StorageRegistrationTests.cs](../../tests/StreamStudio.Core.Tests/Storage/StorageRegistrationTests.cs) | The saved states as the app registers them: stopping the app writes what's still waiting, and settings save to the very end. Declares StorageRegistrationTests. |

## tests/StreamStudio.Core.Tests/Studio

| File | How to read it |
|---|---|
| [LayoutPlacementTests.cs](../../tests/StreamStudio.Core.Tests/Studio/LayoutPlacementTests.cs) | Declares LayoutPlacementTests. Methods to explore: EmptyStage\_UsesThePreferredSpotCentredInTheSafeZone, NewItemsDoNotLandOnTopOfEachOther\_AndStayInTheSafeZoneColumn, FullSafeZoneColumn\_MovesTheNewItemElsewhereOnTheStage. |
| [SceneVisibilityTests.cs](../../tests/StreamStudio.Core.Tests/Studio/SceneVisibilityTests.cs) | Declares SceneVisibilityTests. Methods to explore: Dispose, OnStream, A\_text\_belongs\_to\_every\_scene\_until\_it\_is\_narrowed\_down. |
| [SocialLinksTests.cs](../../tests/StreamStudio.Core.Tests/Studio/SocialLinksTests.cs) | Declares SocialLinksTests. Methods to explore: An\_account\_shows\_as\_a\_name\_or\_an\_address\_whichever\_way\_it\_was\_typed, An\_account\_with\_nothing\_typed\_has\_nothing\_to\_show, A\_very\_long\_name\_is\_cut\_short. |
| [SoundGroupDeletionTests.cs](../../tests/StreamStudio.Core.Tests/Studio/SoundGroupDeletionTests.cs) | Declares SoundGroupDeletionTests. Methods to explore: Deleting\_a\_populated\_group\_keeps\_sound\_colours\_and\_undo\_restores\_its\_position\_and\_memberships, Undo\_does\_not\_overwrite\_a\_sound\_reassigned\_after\_group\_deletion, Deleting\_a\_group\_promotes\_its\_children\_and\_undo\_restores\_only\_children\_still\_there. |
| [StickerTriggerTests.cs](../../tests/StreamStudio.Core.Tests/Studio/StickerTriggerTests.cs) | Declares StickerTriggerTests. Methods to explore: State, Showing\_a\_trigger\_shows\_its\_group\_then\_its\_own\_stickers, Clean\_drops\_unknown\_stickers\_and\_groups\_and\_empties\_to\_null. |
| [StudioRegressionTests.cs](../../tests/StreamStudio.Core.Tests/Studio/StudioRegressionTests.cs) | Declares StudioRegressionTests. Methods to explore: Dispose, HostedStopAndDisposeFlushChanges, SaveFailureStaysDirtyUntilNextFlush. |
| [StudioServiceAndActionsTests.cs](../../tests/StreamStudio.Core.Tests/Studio/StudioServiceAndActionsTests.cs) | Declares StudioServiceTests, StudioActionsTests. Methods to explore: Dispose, DebouncesAndFlushesStudioFile, Confirmed\_save\_reports\_failure\_and\_can\_retry. |

## tests/StreamStudio.Core.Tests/Tools

| File | How to read it |
|---|---|
| [EngineRuntimeInstallTests.cs](../../tests/StreamStudio.Core.Tests/Tools/EngineRuntimeInstallTests.cs) | The built-in video engine's OBS runtime: what's unpacked from the official zip, and how it's tracked. Declares EngineRuntimeInstallTests. |
| [GameCaptureFilesTests.cs](../../tests/StreamStudio.Core.Tests/Tools/GameCaptureFilesTests.cs) | Game capture's pinned files: reading just them out of the engine zip on the server, checking them against their fingerprints, and putting them in place. Everything here uses made-up files; the real pins are only checked for shape. Declares GameCaptureFilesTests. |
| [SyncProgress.cs](../../tests/StreamStudio.Core.Tests/Tools/SyncProgress.cs) | Reports synchronously on the calling thread. Progress{T} posts callbacks to the thread pool, so they can still be pending (or run concurrently on a List) when the awaited operation completes. Declares SyncProgress. |
| [ToolDataMigrationTests.cs](../../tests/StreamStudio.Core.Tests/Tools/ToolDataMigrationTests.cs) | Declares ToolDataMigrationTests. Methods to explore: MovesOldRootToolsAndLocalEngineDataToTheNewDataFolder, RecognizesToolFoldersEvenWhenMediaMtxIsNotInstalled, InstallHookMovesToolsFromVelopackRenamedSibling. |
| [ToolsManagerRegressionTests.cs](../../tests/StreamStudio.Core.Tests/Tools/ToolsManagerRegressionTests.cs) | Declares ToolsManagerRegressionTests. Methods to explore: Dispose, StartupDoesNotRunProcessesAndBackgroundDetectsDamage, ProgressZipSlipInstalledJsonAndNetworkToolName. |
| [ToolsManagerTests.cs](../../tests/StreamStudio.Core.Tests/Tools/ToolsManagerTests.cs) | Declares ToolsManagerTests. Methods to explore: Dispose, InstallsTinyPinnedZipsAndDetectsDamage, HashMismatchAndUnknownImportAreFriendlyFailures. |
