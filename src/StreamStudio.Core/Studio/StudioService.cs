using Microsoft.Extensions.Logging;
using StreamStudio.Core.Alerts;
using StreamStudio.Core.Branding;
using StreamStudio.Core.History;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.Studio;

/// <summary>studio.json: a burst of changes is written once, half a second after the last one.</summary>
internal sealed class StudioService : JsonStateStore<StudioState>, IStudioService
{
    public StudioService(AppPaths paths, TimeProvider timeProvider, ILogger<StudioService> logger, IUndoHistory? history = null)
        : base(new StateFile<StudioState>(paths.StudioFile, "studio", StudioState.CurrentSchemaVersion, StudioState.CreateDefault, Normalize), SavePolicy.Debounced(timeProvider), logger, history)
    {
    }

    public new event EventHandler<StudioChangedEventArgs>? Changed;

    public override StudioState Update(Action<StudioState> mutate) => Update(StudioAreas.All, mutate);

    public StudioState Update(string area, Action<StudioState> mutate) => Update(area, mutate, null);

    public StudioState Update(string area, Action<StudioState> mutate, string? description, string? mergeKey = null)
    {
        ArgumentNullException.ThrowIfNull(mutate);
        return Commit(area, mutate, StoreRecording.WhenDescribed, description, mergeKey);
    }

    protected override void OnChanged(string area)
    {
        var args = new StudioChangedEventArgs(area);
        Changed?.Invoke(this, args);
        RaiseChanged(args);
    }

    internal static StudioState Normalize(StudioState state)
    {
        state.SchemaVersion = Math.Max(1, state.SchemaVersion);
        state.Brand = BrandForgeKit.Normalize(state.Brand);
        state.Soundboards ??= [];
        state.SoundTagGroups ??= [];
        state.Stickers ??= [];
        state.StickerGroups ??= [];
        state.Goals ??= [];
        state.Timers ??= [];
        state.Texts ??= [];
        state.Socials ??= [];
        state.Screens ??= [];
        state.Chat ??= new ChatOverlaySettings();
        state.MasterVolume = Clamp01(state.MasterVolume);
        if (state.Soundboards.Count == 0)
        {
            state.Soundboards.Add(new Soundboard { Id = StudioIds.New(), Name = "My sounds" });
        }

        foreach (var board in state.Soundboards)
        {
            board.Sounds ??= [];
            board.Groups ??= [];
        }

        EnsureIds(state.Soundboards);
        EnsureIds(state.Soundboards.SelectMany(b => b.Groups));
        EnsureIds(state.Soundboards.SelectMany(b => b.Sounds));
        EnsureIds(state.Stickers);
        EnsureIds(state.StickerGroups);
        EnsureIds(state.Goals);
        EnsureIds(state.Timers);
        EnsureIds(state.Texts);
        EnsureIds(state.Socials);
        EnsureIds(state.Screens);

        foreach (var board in state.Soundboards)
        {
            if (string.IsNullOrWhiteSpace(board.Name)) board.Name = "Soundboard";
            SoundboardGroups.Normalize(board);
            foreach (var group in board.Groups)
            {
                if (string.IsNullOrWhiteSpace(group.Name)) group.Name = "Group";
            }
            foreach (var sound in board.Sounds)
            {
                sound.Volume = double.IsNaN(sound.Volume) ? 0 : Math.Clamp(sound.Volume, 0, 2);
                sound.Trim = sound.Trim?.Normalized();
                if (!board.Groups.Any(g => g.Id == sound.GroupId)) sound.GroupId = null;
            }
        }
        SoundTags.Normalize(state);

        foreach (var sticker in state.Stickers)
        {
            sticker.Box ??= LayoutBox.CenteredInSafeZone(300, 300);
            NormalizeBox(sticker.Box);
            sticker.Opacity = Clamp01(sticker.Opacity);
            if (sticker.AutoHideSeconds is < 1) sticker.AutoHideSeconds = 1;
        }

        var stickerIds = state.Stickers.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var group in state.StickerGroups)
        {
            group.StickerIds = (group.StickerIds ?? [])
                .Where(stickerIds.Contains)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        foreach (var goal in state.Goals)
        {
            goal.Box ??= LayoutBox.CenteredInSafeZone(560, 110, 40);
            NormalizeBox(goal.Box);
            if (goal.Target <= 0) goal.Target = 100;
            goal.Current = Math.Max(0, goal.Current);
            goal.CelebrationSoundTrim = goal.CelebrationSoundMediaId is null ? null : goal.CelebrationSoundTrim?.Normalized();
            if (goal.CelebrationSoundMediaId is null) goal.CelebrationSoundId = null;
        }

        foreach (var timer in state.Timers)
        {
            timer.Box ??= LayoutBox.CenteredInSafeZone(420, 140, 60);
            timer.Style ??= new TextStyle { FontSize = 72 };
            NormalizeBox(timer.Box);
            timer.ElapsedMsBeforeRun = Math.Max(0, timer.ElapsedMsBeforeRun);
            timer.DurationMs = Math.Max(0, timer.DurationMs);
            timer.EndSoundTrim = timer.EndSoundMediaId is null ? null : timer.EndSoundTrim?.Normalized();
            if (timer.EndSoundMediaId is null) timer.EndSoundId = null;
        }

        foreach (var social in state.Socials)
        {
            social.Network ??= "";
            social.Handle ??= "";
        }

        var socialIds = state.Socials.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var text in state.Texts)
        {
            text.Box ??= LayoutBox.CenteredInSafeZone(560, 90, 900);
            text.Style ??= new TextStyle();
            NormalizeBox(text.Box);
            if (text.AutoHideSeconds is < 1) text.AutoHideSeconds = 1;
            if (text.SceneIntroSeconds is < 1) text.SceneIntroSeconds = 1;

            // An empty list is meaningful ("no scene"), so only null stays null.
            text.Scenes = text.Scenes?.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.Ordinal).ToList();
            text.SocialIds = text.SocialIds?.Where(socialIds.Contains).Distinct(StringComparer.Ordinal).ToList();
        }

        var timerIds = state.Timers.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var screen in state.Screens)
        {
            screen.Background ??= new ScreenBackground();
            screen.TitleStyle ??= new TextStyle { FontSize = 110, Background = "transparent" };
            if (screen.TimerId is not null && !timerIds.Contains(screen.TimerId)) screen.TimerId = null;
            screen.MusicVolume = Clamp01(screen.MusicVolume);
        }

        var screenIds = state.Screens.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        if (state.ActiveScreenId is not null && !screenIds.Contains(state.ActiveScreenId)) state.ActiveScreenId = null;

        state.Chat.Box ??= new LayoutBox { X = 1440, Y = 120, Width = 440, Height = 640 };
        NormalizeBox(state.Chat.Box);
        state.Chat.MaxMessages = Math.Clamp(state.Chat.MaxMessages, 1, 50);
        state.Chat.FadeAfterSeconds = Math.Max(0, state.Chat.FadeAfterSeconds);
        state.Chat.BotNames ??= [];
        state.Chat.BlockedUsers ??= [];
        state.Chat.FontFamily = string.IsNullOrWhiteSpace(state.Chat.FontFamily)
            ? "Segoe UI"
            : state.Chat.FontFamily.Trim();
        NormalizeAlerts(state);
        NormalizeStickerTriggers(state);
        return state;
    }

    private static void NormalizeStickerTriggers(StudioState state)
    {
        var stickers = state.Stickers.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var groups = state.StickerGroups.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var board in state.Soundboards)
            foreach (var sound in board.Sounds) sound.Stickers = StickerTrigger.Clean(sound.Stickers, stickers, groups);
        foreach (var goal in state.Goals) goal.CelebrationStickers = StickerTrigger.Clean(goal.CelebrationStickers, stickers, groups);
        foreach (var timer in state.Timers) timer.EndStickers = StickerTrigger.Clean(timer.EndStickers, stickers, groups);
        foreach (var rule in state.Alerts.Rules) rule.Stickers = StickerTrigger.Clean(rule.Stickers, stickers, groups);
        foreach (var reward in state.Alerts.SoundRewards.Where(static reward => reward is not null))
            reward.Stickers = StickerTrigger.Clean(reward.Stickers, stickers, groups);
    }

    internal const int MinAlertSeconds = 2;
    internal const int MaxAlertSeconds = 30;
    internal const int MaxAlertGapSeconds = 10;
    internal const int MaxAlertMinimum = 1_000_000;
    private const int MaxSoundNameLength = 100;

    /// <summary>
    /// Exactly one rule per kind, in the Alerts page's order (missing ones are added with their defaults, extra or unknown
    /// ones dropped), with every number in range, her words short and on one line, and only valid media ids. A studio.json
    /// from before alerts existed gets the defaults, with alerts off.
    /// </summary>
    private static void NormalizeAlerts(StudioState state)
    {
        var alerts = state.Alerts ??= new AlertSettings();
        alerts.Box ??= new AlertSettings().Box;
        NormalizeBox(alerts.Box);
        alerts.GapSeconds = Math.Clamp(alerts.GapSeconds, 0, MaxAlertGapSeconds);
        alerts.SoundRewards ??= [];
        foreach (var reward in alerts.SoundRewards.Where(static reward => reward is not null))
        {
            reward.SoundMediaId = reward.SoundMediaId is not null && MediaIds.KindOf(reward.SoundMediaId) == MediaKind.Audio ? reward.SoundMediaId : null;
            reward.SoundTrim = reward.SoundMediaId is null ? null : reward.SoundTrim?.Normalized();
            if (reward.SoundMediaId is null) reward.SoundId = null;
            reward.SoundName = reward.SoundMediaId is not null && AlertText.Clean(reward.SoundName, MaxSoundNameLength) is { Length: > 0 } soundName ? soundName : null;
            reward.Volume = Clamp01(reward.Volume);
        }
        var saved = (alerts.Rules ?? []).Where(static rule => rule is not null).ToList();
        var rules = new List<AlertRule>(AlertCatalog.All.Count);
        foreach (var info in AlertCatalog.All)
        {
            var rule = saved.FirstOrDefault(r => r.Kind == info.Kind) ?? AlertCatalog.NewRule(info.Kind);
            if (string.IsNullOrEmpty(rule.Id)) rule.Id = info.Kind.ToString();
            rule.Volume = Clamp01(rule.Volume);
            rule.Seconds = Math.Clamp(rule.Seconds, MinAlertSeconds, MaxAlertSeconds);
            rule.Minimum = Math.Clamp(rule.Minimum, 0, MaxAlertMinimum);
            rule.Text = AlertText.Clean(rule.Text, AlertText.MaxTemplateLength) is { Length: > 0 } text ? text : info.DefaultText;
            rule.SoundMediaId = MediaIds.IsValid(rule.SoundMediaId) ? rule.SoundMediaId : null;
            rule.SoundTrim = rule.SoundMediaId is null ? null : rule.SoundTrim?.Normalized();
            if (rule.SoundMediaId is null) rule.SoundId = null;
            rule.SoundName = rule.SoundMediaId is not null && AlertText.Clean(rule.SoundName, MaxSoundNameLength) is { Length: > 0 } name ? name : null;
            rule.ImageMediaId = MediaIds.IsValid(rule.ImageMediaId) ? rule.ImageMediaId : null;
            if (rule.ImageKind == MediaKind.Audio || !Enum.IsDefined(rule.ImageKind)) rule.ImageKind = MediaKind.Image;
            rules.Add(rule);
        }

        alerts.Rules = rules;
    }

    private static void EnsureIds(IEnumerable<IStudioItem> items)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var id = item.Id;
            if (string.IsNullOrWhiteSpace(id) || !seen.Add(id))
            {
                do
                {
                    id = StudioIds.New();
                }
                while (!seen.Add(id));
                item.Id = id;
            }
        }
    }

    private static void NormalizeBox(LayoutBox box)
    {
        box.Width = Math.Max(1, box.Width);
        box.Height = Math.Max(1, box.Height);
    }

    private static double Clamp01(double value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);
}
