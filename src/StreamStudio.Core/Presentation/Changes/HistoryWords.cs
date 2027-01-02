using StreamStudio.Core.History;

namespace StreamStudio.Core.Presentation.Changes;

/// <summary>The words for the header Undo and Redo buttons and the change bar: plain, short, and never jargon.</summary>
public static class HistoryWords
{
    public const string UndoLabel = "Undo";
    public const string RedoLabel = "Redo";
    public const string NothingToUndo = "Undo (Ctrl+Z): nothing to undo yet";
    public const string NothingToRedo = "Redo (Ctrl+Y): nothing to redo";
    public const string Busy = "Wait a moment, something is still being changed.";
    public const string TryAgain = "Try again";
    public const string Dismiss = "Dismiss";
    public const string CouldNotPutBack = "That change could not be put back this time.";

    // What the Recent changes list says for edits made on the pages.
    public const string MovedChatOverlay = "Moved the chat overlay";
    public const string AddedToGoal = "Added to a goal";
    public const string ChangedGoalProgress = "Changed a goal's progress";
    public const string MovedGoal = "Moved a goal";
    public const string AddedSoundboard = "Added a soundboard";
    public const string ChangedMainVolume = "Changed the main volume";
    public const string AddedStickerGroup = "Added a sticker group";
    public const string MovedText = "Moved a text";
    public const string MovedTimer = "Moved a timer";
    public const string MovedOrResizedItem = "Moved or resized an item";
    public const string MovedItem = "Moved an item";
    public const string MovedItemIntoSafeArea = "Moved an item into the vertical safe area";
    public const string ResizedOrMovedItem = "Resized or moved an item";
    public const string AddedSocialLink = "Added a social link";
    public const string ChangedAlerts = "Changed alerts";
    public const string ChangedAlert = "Changed an alert";
    public const string ChangedChatOverlay = "Changed the chat overlay";
    public const string AddedGoal = "Added a goal";
    public const string ChangedGoal = "Changed a goal";
    public const string CopiedGoal = "Copied a goal";
    public const string ChangedScreen = "Changed a screen";
    public const string AddedScreen = "Added a screen";
    public const string BroughtBackStandardScreens = "Brought back the standard screens";
    public const string CopiedScreen = "Copied a screen";
    public const string ChangedScreenBackground = "Changed a screen's background";
    public const string ChangedScreenMusic = "Changed a screen's music";
    public const string AddedTimerToScreen = "Added a timer to a screen";
    public const string ChangedScreenTimer = "Changed a screen's timer";
    public const string TurnedSoundRewardsOn = "Turned sound rewards on";
    public const string TurnedSoundRewardsOff = "Turned sound rewards off";
    public const string ChangedStickersRewardShows = "Changed the stickers a reward shows";
    public const string RenamedSound = "Renamed a sound";
    public const string ChangedSoundEmoji = "Changed a sound’s emoji";
    public const string MovedSoundToAnotherGroup = "Moved a sound to another group";
    public const string ReorderedSound = "Changed a sound's place";
    public const string ChangedSoundColour = "Changed a sound’s colour";
    public const string ChangedSoundVolume = "Changed a sound’s volume";
    public const string TrimmedSound = "Trimmed a sound";
    public const string ChangedSoundShortcut = "Changed a sound’s shortcut";
    public const string ChangedStickersSoundShows = "Changed the stickers a sound shows";
    public const string ChangedSoundTags = "Changed a sound's tags";
    public const string AddedSoundTagGroup = "Added a tag group";
    public const string RenamedSoundboard = "Renamed a soundboard";
    public const string AddedGroup = "Added a group";
    public const string AddedSubgroup = "Added a subgroup";
    public const string ChangedGroup = "Changed a group";
    public const string RenamedGroup = "Renamed a group";
    public const string MovedGroup = "Moved a group";
    public const string TurnedSoundsOnStreamOn = "Turned sounds on stream on";
    public const string TurnedSoundsOnStreamOff = "Turned sounds on stream off";
    public const string ChangedSoundFile = "Changed a sound's file";
    public const string MovedSoundboard = "Moved a soundboard";
    public const string MovedSoundToAnotherSoundboard = "Moved a sound to another soundboard";
    public const string CopiedSound = "Copied a sound";
    public const string MadeSticker = "Made a sticker";
    public const string RenamedSticker = "Renamed a sticker";
    public const string ChangedStickerAnimation = "Changed a sticker’s animation";
    public const string ChangedStickerSeeThroughLevel = "Changed a sticker’s see-through level";
    public const string ChangedWhetherStickerKeepsItsShape = "Changed whether a sticker keeps its shape";
    public const string ChangedStickerShortcut = "Changed a sticker’s shortcut";
    public const string ChangedStickerFile = "Changed a sticker's file";
    public const string ChangedWhenStickerHidesItself = "Changed when a sticker hides itself";
    public const string CopiedSticker = "Copied a sticker";
    public const string CopiedStickerGroup = "Copied a sticker group";
    public const string ChangedStickerGroup = "Changed a sticker group";
    public const string AddedStickerToGroup = "Added a sticker to a group";
    public const string TookStickerOutOfGroup = "Took a sticker out of a group";
    public const string AddedText = "Added a text";
    public const string ChangedText = "Changed a text";
    public const string ChangedTextShortcut = "Changed a text's shortcut";
    public const string ShowedTextInScene = "Showed a text in a scene";
    public const string TookTextOutOfScene = "Took a text out of a scene";
    public const string CopiedText = "Copied a text";
    public const string AddedTimer = "Added a timer";
    public const string ChangedTimer = "Changed a timer";
    public const string ChangedTimerLength = "Changed a timer's length";
    public const string ChangedWhenTimerEnds = "Changed when a timer ends";
    public const string ChangedTimerEndSound = "Changed a timer's end sound";
    public const string CopiedTimer = "Copied a timer";
    public const string BroughtItemForward = "Brought an item forward";
    public const string SentItemBack = "Sent an item back";
    public const string ChangedSocialLink = "Changed a social link";
    public static string Reset(string name) => $"Reset “{name}”";
    public static string Deleted(string name) => $"Deleted “{name}”";
    public static string DeletedGroup(string name) => $"Deleted group “{name}”";
    public static string Removed(string name) => $"Removed {name}";
    public static string AddedTheGroup(string name) => $"Added the group “{name}”";
    public static string RenamedGroupTo(string name) => $"Renamed the group to “{name}”";
    public static string DeletedTheGroup(string name) => $"Deleted the group “{name}”";
    public static string TookOutOfGroup(string name) => $"Took “{name}” out of a group";
    public static string PutInGroup(string name) => $"Put “{name}” in a group";
    public static string CropSource(string name) => $"Crop “{name}”";

    /// <summary>What a drag on the arrange picture did: "crop", "resize", or anything else (a move).</summary>
    public static string DragStep(string mode, string subject) => mode switch
    {
        "crop" => $"Crop {subject}",
        "resize" => $"Resize {subject}",
        _ => $"Move {subject}",
    };

    /// <summary>The tooltip for the Undo button: what it would take back, or why the next change can't be undone.</summary>
    public static string UndoTip(HistoryItem? next, bool busy)
    {
        if (busy) return Busy;
        if (next is null) return NothingToUndo;
        return next.Available ? $"Undo: {next.Description} (Ctrl+Z)" : $"Can't undo “{next.Description}”: {next.UnavailableReason}";
    }

    /// <summary>The tooltip for the Redo button.</summary>
    public static string RedoTip(HistoryItem? next, bool busy)
    {
        if (busy) return Busy;
        if (next is null) return NothingToRedo;
        return next.Available ? $"Redo: {next.Description} (Ctrl+Y)" : $"Can't redo “{next.Description}”: {next.UnavailableReason}";
    }

    public const string RecentLabel = "Recent changes";
    public const string RecentTip = "Recent changes: see what you changed and go back several steps at once";
    public const string RecentEmpty = "Nothing changed yet.";

    /// <summary>Plain name for where a change was made, shown beside it in the Recent changes list.</summary>
    public static string AreaName(string? area) => area switch
    {
        HistoryAreas.Soundboards => "Soundboard",
        HistoryAreas.Stickers => "Stickers",
        HistoryAreas.Goals => "Goals",
        HistoryAreas.Timers => "Timers",
        HistoryAreas.Texts => "Text & banners",
        HistoryAreas.Socials => "Social links",
        HistoryAreas.Screens => "Screens",
        HistoryAreas.Chat => "Chat overlay",
        HistoryAreas.Alerts => "Alerts",
        HistoryAreas.Branding => "Brand kit",
        HistoryAreas.Settings => "Settings",
        HistoryAreas.Layout => "Layout",
        HistoryAreas.Layouts => "Saved layouts",
        HistoryAreas.Scenes => "Scenes",
        HistoryAreas.Sources => "Sources",
        HistoryAreas.Looks => FaceLooks.FaceLookWords.SavedTitle,
        HistoryAreas.Clips => "Editing",
        HistoryAreas.Recordings => "Editing",
        HistoryAreas.Shallot => News.NewsWords.PageName,
        HistoryAreas.Destinations => "Go Live",
        HistoryAreas.Audio => "Studio",
        HistoryAreas.Rewards => "Twitch",
        _ => "Other",
    };

    public const string RecentHeading = "Pick a change to undo it and everything after it";

    /// <summary>One line of the Recent changes list: the change, where, and how long ago. A change that can't be undone says why.</summary>
    public static string RecentLine(HistoryItem item, DateTimeOffset now)
    {
        var line = $"{item.Description} · {AreaName(item.Area)} · {Ago(now - item.At)}";
        return item.Available ? line : $"{line}: can't undo. {item.UnavailableReason}";
    }

    /// <summary>What a screen reader says for a line: the action first, then the line.</summary>
    public static string RecentAccessibleName(HistoryItem item, DateTimeOffset now) =>
        item.Available ? $"Undo up to here: {RecentLine(item, now)}" : RecentLine(item, now);

    public static string Ago(TimeSpan age) => age.TotalSeconds < 60 ? "just now"
        : age.TotalMinutes < 60 ? $"{(int)age.TotalMinutes} min ago"
        : age.TotalHours < 24 ? $"{(int)age.TotalHours} h ago"
        : $"{(int)age.TotalDays} d ago";

    /// <summary>The note shown after a change is made.</summary>
    public static string Changed(string description) => description;

    public static string Moved(string name, bool up) => $"Moved “{name}” {(up ? "up" : "down")}";

    public static string AddedScene(string name) => $"Added the scene “{name}”";

    public static string RenamedScene(string from, string to) => $"Renamed the scene “{from}” to “{to}”";

    public static string DuplicatedScene(string name) => $"Duplicated the scene “{name}”";

    public static string DeletedScene(string name) => $"Deleted the scene “{name}”";

    public static string HidItem(string name) => $"Hid “{name}”";

    public static string ShowedItem(string name) => $"Showed “{name}”";

    public static string LockedItem(string name) => $"Locked “{name}”";

    public static string UnlockedItem(string name) => $"Unlocked “{name}”";

    public static string RemovedItem(string name) => $"Removed “{name}”";

    public static string AddedSource(string name) => $"Added “{name}”";

    public static string AddedOverlay(IReadOnlyList<string> scenes) => scenes.Count == 1 ? $"Added the overlay to “{scenes[0]}”" : $"Added the overlay to {scenes.Count} scenes";

    public static string RenamedSource(string from, string to) => $"Renamed “{from}” to “{to}”";

    public static string ChangedSource(string name) => $"Changed “{name}”";

    public static string AddedEffect(string effect, string source) => $"Added the effect “{effect}” to “{source}”";

    public static string RemovedEffect(string effect, string source) => $"Removed the effect “{effect}” from “{source}”";

    public static string EffectOn(string effect, string source) => $"Turned on “{effect}” for “{source}”";

    public static string EffectOff(string effect, string source) => $"Turned off “{effect}” for “{source}”";

    public static string MovedEffect(string effect, string source) => $"Moved the effect “{effect}” on “{source}”";

    public static string ChangedEffect(string effect, string source) => $"Changed the effect “{effect}” on “{source}”";

    public static string ChangedVolume(string name) => $"Changed the volume of “{name}”";

    public const string PrivateLinkNotKept = "Undo can't bring back a private link. Paste it again.";
    public const string ChangedTheme = "Changed the colour theme";
    public const string AppliedBrandForgeKit = "Imported a BrandForge kit";
    public const string ReappliedBrandForgeKit = "Applied the BrandForge kit to stream graphics";
    public const string RemovedBrandForgeKit = "Removed the BrandForge kit";
    public const string ChangedCloseBehaviour = "Changed what closing the window does";
    public const string ChangedVideoQuality = "Changed the video quality";
    public const string ChangedVerticalLook = "Changed the phone-screen layout";
    public const string ChangedEncoder = "Changed the video encoder";
    public const string ChangedPort = "Changed the port";
    public const string ChangedOtherPc = "Changed the other-PC setting";
    public const string SwitchedVideoEngine = "Switched the video engine";
    public const string ChangedSetting = "Changed a setting";
    public const string ChangedRecordingSetting = "Changed a recording setting";
    public const string ChangedShortcut = "Changed a shortcut";
    public const string ChangedDestination = "Changed a stream destination";
    public const string TurnedDestinationOnOff = "Turned a stream destination on or off";
    public const string ChangedServer = "Changed a destination's server";
    public const string ResetServer = "Put a destination's server back to normal";
    public const string RenamedDestination = "Renamed a stream destination";
    public const string ChangedStreamKey = "Changed a stream key";
    public static string DeletedReward(string name) => $"Deleted the reward “{name}”";
    public const string RewardTitleTaken = "There is already a reward with that title on Twitch, so this one can't be made again.";
    public const string RewardNotMade = "Couldn't make that reward again. Check Twitch is connected and try again.";
    public static string DeletedClip(string name) => $"Deleted the clip “{name}”";
    public const string ClipNameTaken = "Another file now has that clip's name. Move or rename it, then try again.";
    public const string ClipGone = "That clip isn't in the trash any more.";
    public const string ClipBusy = "The clip is being used by another program. Close it and try again.";
    public const string ChangedStreamRecording = "Changed how streams are recorded";
    public const string ChangedRecordingOnOff = "Changed whether streams are recorded";
    public const string ChangedRecordingCleanup = "Changed automatic clean-up of recordings";
    public const string ChangedRecordingKeepDays = "Changed how many days recordings are kept";
    public const string ChangedRecordingMaxStorage = "Changed how much space recordings can use";
    public const string ChangedRecordingVoiceClips = "Changed voice clips";
    public const string ChangedClipWindow = "Changed how long a clip keeps";
    public const string ChangedClipPhrase = "Changed the words that save a clip";
    public const string StopTheStreamFirst = "Stop the stream first, then try again.";
    public const string StopTheRecordingFirst = "Stop the recording first, then try again.";
    public const string NothingToPutBack = "There's nothing to put back for this one.";
    public static string LetViewersHear(string name) => $"Let viewers hear “{name}” too";
    public static string HearInHeadphones(string name, bool on) => on ? $"Turned on hearing “{name}” in your headphones" : $"Turned off hearing “{name}” in your headphones";

    public static string ChoseMainMic(string name) => $"Chose “{name}” as your main microphone";

    public static string ChoseHeadphones(string name) => $"Chose {name} for your headphones";

    public static string SavedLayout(string name) => $"Saved “{name}” to My layouts";

    public static string RenamedLayout(string from, string to) => $"Renamed the layout “{from}” to “{to}”";

    public static string DeletedLayout(string name) => $"Deleted “{name}” from My layouts";

    public const string ChangedLook = "Changed your makeup look";

    public static string UsedLook(string name) => $"Used the look “{name}”";

    public const string StartedLookAgain = "Started your makeup look again";

    public const string SwitchedLookOff = "Switched all your makeup off";

    public static string SavedLook(string name) => $"Saved “{name}” to My looks";

    public static string RenamedLook(string from, string to) => $"Renamed the look “{from}” to “{to}”";

    public static string DeletedLook(string name) => $"Deleted “{name}” from My looks";

    public static string OpenedLook(string name) => $"Opened the look “{name}”";

    public static string RenamedRecording(string from, string to) => $"Renamed the recording “{from}” to “{to}”";

    public static string RemovedFromRundown(string slug) => $"Removed “{slug}” from the rundown";

    public static string AddedStory(string slug) => $"Added the story “{slug}”";

    public static string MovedStory(string slug, bool up) => $"Moved “{slug}” {(up ? "up" : "down")} the rundown";

    public const string ReorderedRundown = "Changed the order of the rundown";

    public static string RenamedStory(string from, string to) => $"Renamed the story “{from}” to “{to}”";

    public static string EditedScript(string slug) => $"Edited the script of “{slug}”";
    public static string AddedScript(string name) => $"Added the script “{name}”";
    public static string RemovedScript(string name) => $"Removed the script “{name}”";
    public static string RenamedScript(string name) => $"Renamed the script to “{name}”";
    public static string EditedScriptFile(string name) => $"Edited “{name}”";
    public static string AddedRundownType(string name) => $"Added the rundown type “{name}”";
    public static string RemovedRundownType(string name) => $"Removed the rundown type “{name}”";
    public static string RenamedRundownType(string name) => $"Renamed the rundown type to “{name}”";
    public static string AddedEdition(string name) => $"Added the edition “{name}”";
    public static string RemovedEdition(string name) => $"Removed the edition “{name}”";
    public static string ChangedEdition(string name) => $"Changed the edition “{name}”";

    public static string MarkedRefined(string slug, bool refined) => refined ? $"Marked “{slug}” as refined" : $"Marked “{slug}” as not refined";

    public static string ChangedStoryField(string field, string slug) => $"Changed the {field} of “{slug}”";

    public static string ChangedStory(string slug) => $"Changed “{slug}”";

    public const string ChangedShallot = "Changed " + News.NewsWords.PageName;
    public const string ChangedNewsTheme = "Changed the news theme";
    public const string ChangedSlogan = "Changed the slogan";
    public const string RenamedBroadcast = "Renamed the broadcast";
    public static string SwitchedDesk(bool live) => live ? "Switched to the live desk" : "Switched to the recording desk";
    public const string ChangedTransition = "Changed the transition";
    public const string ChangedTransitionLength = "Changed the transition length";
    public static string NetworkBugSwitch(bool on) => on ? "Turned the network bug on" : "Turned the network bug off";
    public static string LowerThirdSwitch(bool on) => on ? "Turned the lower third on" : "Turned the lower third off";
    public static string TickerSwitch(bool on) => on ? "Turned the ticker on" : "Turned the ticker off";
    public const string ChangedNetworkBugText = "Changed the network bug text";
    public const string ChangedTickerLabel = "Changed the ticker label";
    public const string ChangedTickerSpeed = "Changed the ticker speed";
    public const string ChangedTickerHeadlines = "Changed the ticker headlines";
    public const string ChangedPrompterSpeed = "Changed the prompter speed";
    public const string ChangedPrompterSize = "Changed the prompter text size";
    public static string PrompterMirrorSwitch(bool on) => on ? "Turned prompter mirroring on" : "Turned prompter mirroring off";
    public static string PrompterContrastSwitch(bool on) => on ? "Turned prompter high contrast on" : "Turned prompter high contrast off";

    public static string DeletedRecording(string name) => $"Deleted the recording “{name}”";

    public static string AddedRecording(string name) => $"Added the recording “{name}”";

    public static string AddedRecordings(int count) => count == 1 ? "Added 1 sound to My recordings" : $"Added {count} sounds to My recordings";

    /// <summary>Marks a change to something viewers are watching right now.</summary>
    public static string NameTaken(string name) => $"Something else is called “{name}” now, so this can't be put back.";

    public static string OnStream(string description) => $"{description} (on stream)";

    public static string AddedSounds(int count) => count == 1 ? "Added a sound" : $"Added {count} sounds";

    public static string AddedStickers(int count) => count == 1 ? "Added a sticker" : $"Added {count} stickers";

    /// <summary>The note after Undo or Redo worked, with a way to go back.</summary>
    public static string Stepped(bool undo, string description) => $"{(undo ? "Undone" : "Redone")}: {description}";

    /// <summary>The note when a change can't be undone or redone for a lasting reason.</summary>
    public static string CannotBecause(bool undo, string? description, string reason) =>
        string.IsNullOrWhiteSpace(description) ? reason : $"Can't {(undo ? "undo" : "redo")} “{description}”: {reason}";

    /// <summary>The note shown when Undo or Redo couldn't put something back.</summary>
    public static string AlreadyBack(string description) => $"“{description}” was already back the way it was.";

    public static string StoppedAt(string? description, string? reason, int count) =>
        (count > 0 ? $"{(count == 1 ? "Undid 1 change" : $"Undid {count} changes")}. " : "") +
        (string.IsNullOrWhiteSpace(description) ? reason : $"Stopped at “{description}”: {reason}");

    public static string SkippedOne(string description, string reason) => $"“{description}”: {reason}";

    /// <summary>The words after "Undo up to here" left some changes as they were.</summary>
    public static string Skipped(IReadOnlyList<string> skipped) =>
        (skipped.Count == 1 ? "1 change couldn’t be undone: " : $"{skipped.Count} changes couldn’t be undone: ") + string.Join("; ", skipped);

    public static string UndoneMany(int count) => count == 1 ? "Undid 1 change" : $"Undid {count} changes";

    public static string CouldNot(bool undo, string? reason) =>
        string.IsNullOrWhiteSpace(reason) ? $"Couldn't {(undo ? "undo" : "redo")} that." : $"Couldn't {(undo ? "undo" : "redo")} that. {reason}";
}
