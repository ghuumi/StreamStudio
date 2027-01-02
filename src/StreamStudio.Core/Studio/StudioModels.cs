using StreamStudio.Core.Branding;

namespace StreamStudio.Core.Studio;

// The studio model (studio.json): everything the stream tools show on the overlay. It is shared by the
// app UI (which edits it through the studio service) and the overlay server (which sends snapshots of it
// to OBS and the in-app preview). Positions are in stage pixels on a 1920x1080 stage.

public enum MediaKind { Audio, Image, Video }

public enum ShowAnimation { None, Fade, Pop, Slide, Bounce }

/// <summary>Stage geometry. The vertical safe zone is the centre 9:16 strip that the Vertical (crop) mode keeps.</summary>
public static class Stage
{
    public const double Width = 1920;
    public const double Height = 1080;
    public const double VerticalSafeWidth = Height * 9.0 / 16.0;                   // 607.5
    public const double VerticalSafeLeft = (Width - VerticalSafeWidth) / 2.0;      // 656.25
    public const double VerticalSafeRight = VerticalSafeLeft + VerticalSafeWidth;  // 1263.75
}

public static class StudioIds
{
    public static string New() => Guid.NewGuid().ToString("N")[..12];
}

/// <summary>Something kept in the studio under an id that stays the same when it's renamed, moved or copied.</summary>
public interface IStudioItem
{
    string Id { get; set; }
}

/// <summary>Something with a place of its own on the stage.</summary>
public interface IStageItem : IStudioItem
{
    LayoutBox Box { get; set; }

    bool Visible { get; set; }
}

/// <summary>Where an item sits on the 1920x1080 stage. X/Y are the top-left corner before rotation (degrees, clockwise).</summary>
public sealed class LayoutBox
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; } = 300;
    public double Height { get; set; } = 300;
    public double Rotation { get; set; }
    public int Z { get; set; }

    public LayoutBox Clone() => (LayoutBox)MemberwiseClone();

    /// <summary>A box centred inside the vertical safe zone, so a new item shows up on both landscape and vertical streams.</summary>
    public static LayoutBox CenteredInSafeZone(double width, double height, double y = 390) => new()
    {
        Width = width,
        Height = height,
        X = Stage.VerticalSafeLeft + (Stage.VerticalSafeWidth - width) / 2.0,
        Y = y,
    };

    /// <summary>
    /// Where to put a NEW item so it doesn't land on top of existing ones. It tries the safe-zone centre column first
    /// (from <paramref name="preferredY"/> downwards, then upwards from just above it, so an item meant for the bottom of the
    /// stage stays near the bottom), then anywhere on the stage, and falls back to the preferred spot when the stage is full.
    /// Overlap uses unrotated boxes plus a small gap.
    /// </summary>
    public static LayoutBox FreeSpotInSafeZone(double width, double height, double preferredY, IEnumerable<LayoutBox> occupied)
    {
        const double Step = 20;
        var taken = occupied.ToList();
        var maxY = Math.Max(0, Stage.Height - height);
        var startY = Math.Clamp(preferredY, 0, maxY);
        var box = CenteredInSafeZone(width, height, startY);

        bool Free(double x, double y)
        {
            box.X = x;
            box.Y = y;
            return !taken.Any(t => box.Overlaps(t, gap: 12));
        }

        var centreX = box.X;
        for (var y = startY; y <= maxY; y += Step) if (Free(centreX, y)) return box;
        for (var y = startY - Step; y > -Step; y -= Step) if (Free(centreX, Math.Max(y, 0))) return box;

        var maxX = Math.Max(0, Stage.Width - width);
        for (var y = 0.0; y <= maxY; y += Step)
            for (var x = 0.0; x <= maxX; x += 2 * Step)
                if (Free(x, y)) return box;

        box.X = centreX;
        box.Y = startY;
        return box;
    }

    public bool Overlaps(LayoutBox other, double gap = 0) =>
        X < other.X + other.Width + gap && other.X < X + Width + gap &&
        Y < other.Y + other.Height + gap && other.Y < Y + Height + gap;
}

public sealed class TextStyle
{
    public string FontFamily { get; set; } = "Segoe UI";
    public double FontSize { get; set; } = 48;
    public bool Bold { get; set; } = true;
    public string Color { get; set; } = "#FFFFFF";

    /// <summary>Any CSS colour; transparent for none.</summary>
    public string Background { get; set; } = "rgba(0,0,0,0.55)";
    public string OutlineColor { get; set; } = "#000000";
    public double OutlineWidth { get; set; }
    public string Align { get; set; } = "center";

    public TextStyle Clone() => (TextStyle)MemberwiseClone();
}

public sealed class StudioState
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Optional BrandForge palette and type imported from a versioned kit.</summary>
    public BrandForgeKit? Brand { get; set; }

    public List<Soundboard> Soundboards { get; set; } = [];
    public List<SoundTagGroup> SoundTagGroups { get; set; } = [];

    /// <summary>True: sounds play on stream (OBS browser source). False: preview only, in the app (your headphones).</summary>
    public bool SoundsOnStream { get; set; } = true;
    public double MasterVolume { get; set; } = 1.0;

    public List<Sticker> Stickers { get; set; } = [];
    public List<StickerGroup> StickerGroups { get; set; } = [];
    public List<Goal> Goals { get; set; } = [];
    public List<StreamTimer> Timers { get; set; } = [];
    public List<TextItem> Texts { get; set; } = [];

    /// <summary>The viewer's social media accounts, shown by any social media bar in Text &amp; banners.</summary>
    public List<SocialLink> Socials { get; set; } = [];
    public List<Screen> Screens { get; set; } = [];

    /// <summary>The full-screen scene currently covering the stage (Starting soon / BRB / Ending), or null.</summary>
    public string? ActiveScreenId { get; set; }

    public ChatOverlaySettings Chat { get; set; } = new();

    /// <summary>Sound alerts for Twitch follows, subs, cheers, raids and more (0.12.0).</summary>
    public AlertSettings Alerts { get; set; } = new();

    /// <summary>
    /// The boxes of every item that sits on the stage (stickers, goals, timers, texts and the chat box when it's on); used to place new items in free space.
    /// With a <paramref name="scene"/>, texts that don't show in that scene are left out: they never share the screen with a new item there.
    /// </summary>
    public IEnumerable<LayoutBox> OccupiedBoxes(string? scene = null) => BoxesOnStage(t => scene is null || SceneVisibility.IsShownIn(t, scene));

    /// <summary>
    /// Like <see cref="OccupiedBoxes(string?)"/>, for a new <paramref name="text"/> that can also show in scenes other than <paramref name="scene"/>,
    /// such as a copy that keeps the original's scenes: the texts it has a scene in common with count too.
    /// </summary>
    public IEnumerable<LayoutBox> OccupiedBoxes(string? scene, TextItem text) =>
        BoxesOnStage(t => scene is null || SceneVisibility.IsShownIn(t, scene) || SceneVisibility.ShareAScene(t, text));

    private IEnumerable<LayoutBox> BoxesOnStage(Func<TextItem, bool> includeText)
    {
        foreach (var s in Stickers) yield return s.Box;
        foreach (var g in Goals) yield return g.Box;
        foreach (var t in Timers) yield return t.Box;
        foreach (var t in Texts)
        {
            if (includeText(t)) yield return t.Box;
        }

        if (Chat.Enabled) yield return Chat.Box;
    }

    public static StudioState CreateDefault() => new()
    {
        Soundboards = [new Soundboard { Id = StudioIds.New(), Name = "My sounds" }],
        Screens =
        [
            new Screen { Id = StudioIds.New(), Name = "Starting soon", Kind = ScreenKind.StartingSoon, Title = "Starting soon", Subtitle = "Grab a drink, we'll be live in a moment" },
            new Screen { Id = StudioIds.New(), Name = "Be right back", Kind = ScreenKind.BeRightBack, Title = "Be right back", Subtitle = "Don't go anywhere!" },
            new Screen { Id = StudioIds.New(), Name = "Ending", Kind = ScreenKind.Ending, Title = "Thanks for watching!", Subtitle = "See you next stream" },
        ],
    };
}

public sealed class Soundboard : IStudioItem
{
    public string Id { get; set; } = StudioIds.New();
    public string Name { get; set; } = "Soundboard";
    public List<SoundGroup> Groups { get; set; } = [];
    public List<SoundItem> Sounds { get; set; } = [];
}

public sealed class SoundGroup : IStudioItem
{
    public string Id { get; set; } = StudioIds.New();
    public string Name { get; set; } = "New group";
    public string Color { get; set; } = "#7C3AED";
    public string? ParentId { get; set; }
}

/// <summary>A tag group shared by every soundboard. A sound tag keeps this group id as its parent.</summary>
public sealed class SoundTagGroup : IStudioItem
{
    public string Id { get; set; } = StudioIds.New();
    public string Name { get; set; } = "Tag group";
}

/// <summary>One tag stored directly on a sound. Its parent group is shared across all boards.</summary>
public sealed class SoundTag
{
    public string Name { get; set; } = "";
    public string GroupId { get; set; } = "";
}

public sealed class SoundItem : IStudioItem
{
    public string Id { get; set; } = StudioIds.New();
    public string Name { get; set; } = "";
    public string? Emoji { get; set; }
    public string Color { get; set; } = "#7C3AED";
    public string? GroupId { get; set; }
    public List<SoundTag> Tags { get; set; } = [];

    /// <summary>File name in the media library (see <see cref="Storage.MediaIds"/>).</summary>
    public string MediaId { get; set; } = "";
    public string? OriginalFileName { get; set; }

    /// <summary>0..2 (200%), multiplied by <see cref="StudioState.MasterVolume"/>. Existing sounds default to 80%.</summary>
    public double Volume { get; set; } = 0.8;

    /// <summary>The part to play, without changing the original media. Null plays the whole file.</summary>
    public SoundTrim? Trim { get; set; }

    /// <summary>Global hotkey such as "Ctrl+Alt+1", or null.</summary>
    public string? Hotkey { get; set; }

    /// <summary>Stickers shown whenever this sound plays.</summary>
    public StickerTrigger? Stickers { get; set; }

    /// <summary>Uses the same name for the sound and its file, while keeping the media ID and playback links stable.</summary>
    public void Rename(string? name)
    {
        var value = name?.Trim() ?? "";
        if (Path.GetExtension(value).ToLowerInvariant() is ".wav" or ".mp3" or ".ogg") value = Path.GetFileNameWithoutExtension(value);
        Name = string.IsNullOrWhiteSpace(value) ? "Sound" : Recording.RecordingNames.Sanitize(value);
        var extension = Path.GetExtension(MediaId);
        if (string.IsNullOrEmpty(extension)) extension = Path.GetExtension(OriginalFileName);
        if (string.IsNullOrEmpty(extension)) extension = ".wav";
        OriginalFileName = Name + extension;
    }
}

public sealed class SoundTrim
{
    public double StartSeconds { get; set; }
    public double? EndSeconds { get; set; }

    /// <summary>Resolves an old media-only selection as well as a saved selection linked to a soundboard button.</summary>
    public static SoundTrim? For(StudioState state, string? mediaId, SoundTrim? saved = null, string? soundId = null)
    {
        if (string.IsNullOrWhiteSpace(mediaId)) return null;
        var sounds = (state.Soundboards ?? []).Where(b => b is not null).SelectMany(b => b.Sounds ?? []).Where(s => s is not null);
        if (soundId is not null)
        {
            var linked = sounds.FirstOrDefault(s => s.Id == soundId && s.MediaId == mediaId);
            if (linked is not null) return linked.Trim?.Normalized();
        }
        if (saved is not null) return saved.Normalized();
        return soundId is null ? sounds.FirstOrDefault(s => s.MediaId == mediaId)?.Trim?.Normalized() : null;
    }

    public SoundTrim? Normalized()
    {
        if (!double.IsFinite(StartSeconds) || EndSeconds is { } end && (!double.IsFinite(end) || end <= StartSeconds))
            return null;
        var start = Math.Max(0, StartSeconds);
        if (EndSeconds is { } finish && finish <= start) return null;
        return start == 0 && EndSeconds is null ? null : new SoundTrim { StartSeconds = start, EndSeconds = EndSeconds };
    }
}

public sealed class Sticker : IStageItem
{
    public string Id { get; set; } = StudioIds.New();
    public string Name { get; set; } = "";
    public string MediaId { get; set; } = "";
    public MediaKind Kind { get; set; } = MediaKind.Image;
    public int NaturalWidth { get; set; }
    public int NaturalHeight { get; set; }
    public LayoutBox Box { get; set; } = LayoutBox.CenteredInSafeZone(300, 300);
    public bool LockAspect { get; set; } = true;
    public double Opacity { get; set; } = 1.0;
    public bool Visible { get; set; }
    public ShowAnimation Animation { get; set; } = ShowAnimation.Pop;

    /// <summary>Hide automatically this many seconds after being shown; null = stay until hidden.</summary>
    public int? AutoHideSeconds { get; set; }

    /// <summary>When it was last shown (drives auto-hide and entry animations).</summary>
    public DateTimeOffset? ShownAt { get; set; }
    public string? Hotkey { get; set; }
}

/// <summary>A set of stickers shown/hidden together ("preset").</summary>
public sealed class StickerGroup : IStudioItem
{
    public string Id { get; set; } = StudioIds.New();
    public string Name { get; set; } = "";
    public List<string> StickerIds { get; set; } = [];

    /// <summary>Showing this group hides every sticker that isn't in it.</summary>
    public bool Exclusive { get; set; }
    public string? Hotkey { get; set; }
}

/// <summary>
/// Stickers an event shows alongside its sound: a sound button played, an alert, a Twitch sound reward, a goal reached
/// or a timer ending. Empty = shows nothing.
/// </summary>
public sealed class StickerTrigger
{
    public const int MaxHideAfterSeconds = 3600;

    public List<string> StickerIds { get; set; } = [];

    /// <summary>A sticker group shown together (an exclusive group hides the other stickers), or null.</summary>
    public string? GroupId { get; set; }

    /// <summary>Hide what this event showed after this many seconds. Null: each sticker's own auto-hide decides.</summary>
    public int? HideAfterSeconds { get; set; }

    public bool IsEmpty => StickerIds.Count == 0 && GroupId is null;

    public StickerTrigger Clone() => new() { StickerIds = [.. StickerIds], GroupId = GroupId, HideAfterSeconds = HideAfterSeconds };

    /// <summary>Drops unknown stickers and groups and puts the time in range. Returns null when nothing is left to show.</summary>
    public static StickerTrigger? Clean(StickerTrigger? trigger, ISet<string> stickerIds, ISet<string> groupIds)
    {
        if (trigger is null) return null;
        trigger.StickerIds = (trigger.StickerIds ?? []).Where(stickerIds.Contains).Distinct(StringComparer.Ordinal).ToList();
        if (trigger.GroupId is not null && !groupIds.Contains(trigger.GroupId)) trigger.GroupId = null;
        if (trigger.HideAfterSeconds is { } seconds) trigger.HideAfterSeconds = seconds < 1 ? null : Math.Min(seconds, MaxHideAfterSeconds);
        return trigger.IsEmpty ? null : trigger;
    }
}

public enum GoalKind { Followers, Subscribers, Tips, Custom }

public enum GoalStyle { Bar, Ring, Text }

/// <summary>Where a goal's number comes from. Only Manual exists today; automatic sources (e.g. Twitch EventSub) come later.</summary>
public enum GoalSource { Manual }

public sealed class Goal : IStageItem
{
    public string Id { get; set; } = StudioIds.New();
    public string Title { get; set; } = "";
    public GoalKind Kind { get; set; } = GoalKind.Custom;
    public GoalSource Source { get; set; } = GoalSource.Manual;
    public double Current { get; set; }
    public double Target { get; set; } = 100;

    /// <summary>ISO currency code for tips (e.g. USD), otherwise null.</summary>
    public string? Currency { get; set; }

    /// <summary>Unit label for custom goals (e.g. "push-ups").</summary>
    public string? Unit { get; set; }
    public GoalStyle Style { get; set; } = GoalStyle.Bar;
    public string Color { get; set; } = "#22C55E";
    public bool Visible { get; set; }
    public LayoutBox Box { get; set; } = LayoutBox.CenteredInSafeZone(560, 110, 40);
    public bool CelebrateWhenReached { get; set; } = true;
    public string? CelebrationSoundMediaId { get; set; }
    public string? CelebrationSoundId { get; set; }
    public SoundTrim? CelebrationSoundTrim { get; set; }

    /// <summary>Stickers shown when the goal is reached.</summary>
    public StickerTrigger? CelebrationStickers { get; set; }

    /// <summary>Set once the goal has been reached and celebrated, so it celebrates only once (reset clears it).</summary>
    public bool Celebrated { get; set; }
}

public enum TimerKind { Countdown, CountdownTo, Stopwatch, StreamUptime }

public enum TimerRunState { Stopped, Running, Paused }

/// <summary>
/// Timers are computed by the renderer from timestamps, so nothing is sent every second.
/// elapsed = ElapsedMsBeforeRun + (State == Running ? now - RunningSince : 0).
/// Countdown remaining = DurationMs + AddedMs - elapsed. CountdownTo remaining = TargetTime - now.
/// StreamUptime = now - live start (from the relay).
/// </summary>
public sealed class StreamTimer : IStageItem
{
    public string Id { get; set; } = StudioIds.New();
    public string Name { get; set; } = "";
    public TimerKind Kind { get; set; } = TimerKind.Countdown;
    public long DurationMs { get; set; } = 5 * 60 * 1000;
    public DateTimeOffset? TargetTime { get; set; }
    public TimerRunState State { get; set; } = TimerRunState.Stopped;
    public DateTimeOffset? RunningSince { get; set; }
    public long ElapsedMsBeforeRun { get; set; }

    /// <summary>Extra time added to a running countdown (subathon style).</summary>
    public long AddedMs { get; set; }
    public string Label { get; set; } = "";
    public string? EndText { get; set; } = "Time's up!";
    public string? EndSoundMediaId { get; set; }
    public string? EndSoundId { get; set; }
    public SoundTrim? EndSoundTrim { get; set; }

    /// <summary>Stickers shown when a countdown ends.</summary>
    public StickerTrigger? EndStickers { get; set; }
    public bool HideWhenDone { get; set; }
    public bool Visible { get; set; }
    public LayoutBox Box { get; set; } = LayoutBox.CenteredInSafeZone(420, 140, 60);
    public TextStyle Style { get; set; } = new() { FontSize = 72 };
}

public enum TextKind { Banner, Ticker, LowerThird, Socials }

/// <summary>How a social media bar lays its accounts out: scrolling one after the other, or standing still in a row.</summary>
public enum SocialLayout { Scroll, Static }

/// <summary>One of the viewer's social media accounts, kept once and shown in any social media bar.</summary>
public sealed class SocialLink : IStudioItem
{
    public string Id { get; set; } = StudioIds.New();

    /// <summary>The network's id in <see cref="SocialNetworks"/>.</summary>
    public string Network { get; set; } = "";

    /// <summary>What the viewer types: a name such as "myname" or a full address.</summary>
    public string Handle { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class TextItem : IStageItem
{
    public string Id { get; set; } = StudioIds.New();
    public string Name { get; set; } = "";
    public TextKind Kind { get; set; } = TextKind.Banner;
    public string Text { get; set; } = "";

    /// <summary>The scenes this text belongs to. Null: every scene. An empty list: none.</summary>
    public List<string>? Scenes { get; set; }

    /// <summary>When set, the text shows only for this many seconds after its scene goes live; null keeps it up while the scene is live.</summary>
    public int? SceneIntroSeconds { get; set; }

    /// <summary>Social media bars only: scroll the accounts or hold them still.</summary>
    public SocialLayout SocialLayout { get; set; } = SocialLayout.Scroll;

    /// <summary>Social media bars only: show each account's name next to its icon.</summary>
    public bool ShowHandles { get; set; } = true;

    /// <summary>Social media bars only: tint each icon in its network's colour.</summary>
    public bool ColoredIcons { get; set; } = true;

    /// <summary>Social media bars only: the accounts to show. Null: every account that is switched on.</summary>
    public List<string>? SocialIds { get; set; }

    /// <summary>Second line for lower thirds.</summary>
    public string? Subtitle { get; set; }
    public bool Visible { get; set; }
    public LayoutBox Box { get; set; } = LayoutBox.CenteredInSafeZone(560, 90, 900);
    public TextStyle Style { get; set; } = new();

    /// <summary>Ticker scroll speed in stage pixels per second.</summary>
    public double TickerSpeed { get; set; } = 120;
    public int? AutoHideSeconds { get; set; }
    public ShowAnimation Animation { get; set; } = ShowAnimation.Slide;
    public DateTimeOffset? ShownAt { get; set; }

    /// <summary>Global hotkey that shows/hides this text.</summary>
    public string? Hotkey { get; set; }
}

public enum ScreenKind { StartingSoon, BeRightBack, Ending, Custom }

public enum BackgroundKind { Color, Gradient, Media }

public sealed class ScreenBackground
{
    public BackgroundKind Kind { get; set; } = BackgroundKind.Gradient;
    public string Color1 { get; set; } = "#1E1B4B";
    public string Color2 { get; set; } = "#7C3AED";
    public string? MediaId { get; set; }
}

/// <summary>A full-screen cover (Starting soon, BRB, Ending) shown over everything while active.</summary>
public sealed class Screen : IStudioItem
{
    public string Id { get; set; } = StudioIds.New();
    public string Name { get; set; } = "";
    public ScreenKind Kind { get; set; } = ScreenKind.Custom;
    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }
    public ScreenBackground Background { get; set; } = new();
    public TextStyle TitleStyle { get; set; } = new() { FontSize = 110, Background = "transparent" };

    /// <summary>Optional timer shown under the title (e.g. a "starting in" countdown).</summary>
    public string? TimerId { get; set; }
    public string? MusicMediaId { get; set; }
    public double MusicVolume { get; set; } = 0.4;

    /// <summary>Global hotkey that shows this screen (or hides it when it is already showing).</summary>
    public string? Hotkey { get; set; }
}

public sealed class ChatOverlaySettings
{
    public bool Enabled { get; set; }

    /// <summary>Twitch channel login to read chat from (anonymous, read-only).</summary>
    public string Channel { get; set; } = "";
    public bool Visible { get; set; } = true;
    public LayoutBox Box { get; set; } = new() { X = 1440, Y = 120, Width = 440, Height = 640 };
    public int MaxMessages { get; set; } = 12;

    /// <summary>Remove messages after this many seconds; 0 = keep until pushed out.</summary>
    public int FadeAfterSeconds { get; set; }
    public bool HideCommands { get; set; } = true;
    public bool HideBots { get; set; } = true;
    public List<string> BotNames { get; set; } = ["nightbot", "streamelements", "streamlabs", "moobot", "fossabot", "wizebot", "soundalerts", "kofistreambot", "sery_bot", "botrixoficial"];
    public List<string> BlockedUsers { get; set; } = [];
    public double FontSize { get; set; } = 26;
    public string FontFamily { get; set; } = "Segoe UI";
    public bool ShowBadges { get; set; } = true;
    public string Background { get; set; } = "rgba(0,0,0,0.35)";

    /// <summary>Show each message's platform logo (or name) on stream. The chat panel always shows it.</summary>
    public bool ShowPlatformLogos { get; set; } = true;

    /// <summary>
    /// Show this chat box on her TikTok picture too. Off by default: TikTok's rules for going live don't allow chat
    /// from other sites, so the built-in engine keeps the chat box's area off TikTok's picture.
    /// </summary>
    public bool ShowOnTikTok { get; set; }
}

/// <summary>Something that happened on her Twitch channel that can play an alert (0.12.0).</summary>
public enum AlertKind { Follow, Subscribe, Resubscribe, GiftSubs, Cheer, Raid, Redemption, HypeTrainStart, HypeTrainEnd, Charity }

/// <summary>
/// Her alerts: one rule per <see cref="AlertKind"/> (the studio service adds any that are missing). Nothing listens to
/// Twitch until she turns <see cref="Enabled"/> on.
/// </summary>
public sealed class AlertSettings
{
    public bool Enabled { get; set; }

    /// <summary>Listen whenever Stream Studio is open. False (the default): only while she's live.</summary>
    public bool ListenWhenNotLive { get; set; }

    /// <summary>Ask for permission to create and manage Twitch sound rewards.</summary>
    public bool SoundRewardsEnabled { get; set; }

    /// <summary>Where popups show on the 1920x1080 stage: at the top of the vertical safe zone unless she moves them.</summary>
    public LayoutBox Box { get; set; } = LayoutBox.CenteredInSafeZone(600, 230, 40);

    /// <summary>Quiet seconds between one alert and the next.</summary>
    public int GapSeconds { get; set; } = 1;

    public List<AlertRule> Rules { get; set; } = [];

    /// <summary>Sounds associated with rewards created for a particular Twitch account and application.</summary>
    public List<SoundReward> SoundRewards { get; set; } = [];

    /// <summary>The rule for this kind, or null when there isn't one (only before the studio service has added them).</summary>
    public AlertRule? Rule(AlertKind kind) => Rules.FirstOrDefault(rule => rule.Kind == kind);
}

/// <summary>A local sound mapping; Twitch remains authoritative for the reward's details and availability.</summary>
public sealed class SoundReward
{
    public string BroadcasterId { get; set; } = "";
    public string ClientIdFingerprint { get; set; } = "";
    public string RewardId { get; set; } = "";
    public string? SoundMediaId { get; set; }
    public string? SoundId { get; set; }
    public SoundTrim? SoundTrim { get; set; }
    public string? SoundName { get; set; }
    public double Volume { get; set; } = 0.8;

    /// <summary>Stickers shown when a viewer redeems this reward.</summary>
    public StickerTrigger? Stickers { get; set; }

    /// <summary>Stream Studio paused this reward while quitting and may safely resume it when alert listening returns.</summary>
    public bool PausedByStreamStudio { get; set; }
}

/// <summary>What one kind of alert does: its sound, its popup and when it plays.</summary>
public sealed class AlertRule
{
    /// <summary>Stable name for this rule (set when missing), so a change to one rule is recorded on its own.</summary>
    public string Id { get; set; } = "";

    public AlertKind Kind { get; set; }
    public bool Enabled { get; set; }

    /// <summary>File name in the media library, or null for no sound.</summary>
    public string? SoundMediaId { get; set; }

    public string? SoundId { get; set; }
    public SoundTrim? SoundTrim { get; set; }

    /// <summary>The sound's name as she knows it (her soundboard button or the file she picked).</summary>
    public string? SoundName { get; set; }

    /// <summary>0..1, multiplied by <see cref="StudioState.MasterVolume"/>.</summary>
    public double Volume { get; set; } = 0.8;

    /// <summary>Stickers shown when this alert plays.</summary>
    public StickerTrigger? Stickers { get; set; }

    public bool ShowPopup { get; set; } = true;

    /// <summary>The popup's words. {name}, {amount}, {months}, {level}, {tier}, {reward} and {charity} are filled in.</summary>
    public string Text { get; set; } = "";

    /// <summary>Show the viewer's own message under the popup's words (cheers, resubs and rewards that ask for text).</summary>
    public bool ShowMessage { get; set; } = true;

    /// <summary>A picture, GIF or WebM shown in the popup, or null.</summary>
    public string? ImageMediaId { get; set; }
    public MediaKind ImageKind { get; set; } = MediaKind.Image;

    /// <summary>How long the popup shows, and how long the next alert waits.</summary>
    public int Seconds { get; set; } = 6;

    /// <summary>The smallest amount that plays: bits, raid viewers, gifted subs, resub months or a charity donation. 0 = any.</summary>
    public int Minimum { get; set; }
}
