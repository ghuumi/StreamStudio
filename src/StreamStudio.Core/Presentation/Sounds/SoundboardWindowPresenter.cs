using System.Globalization;
using System.Text;
using StreamStudio.Core.Hotkeys;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Presentation.Sounds;

/// <summary>One sound button in the pop-out soundboard. Everything in it is plain text.</summary>
/// <param name="Color">The button's colour as #RRGGBB.</param>
/// <param name="Keys">Its key in words ("Ctrl + Alt + 1"), or "Not set".</param>
public sealed record SoundButtonView(string Id, string Name, string Emoji, string Color, string Keys, string? GroupId = null, string TagLabel = "");

public sealed record SoundGroupView(string Id, string Name, string Color, string? ParentId = null);

public sealed record SoundTagGroupView(string Id, string Name);

public sealed record SoundTagView(string Key, string Name, string GroupId);

/// <summary>One of her boards, to switch to.</summary>
public sealed record SoundboardTabView(string Id, string Name, bool Selected);

/// <summary>A compact sound or video recording control in the pop-out soundboard.</summary>
public sealed record SoundboardRecordingView(string Label, string Name, string? Detail, bool Active, bool Busy, bool IsProblem);

/// <summary>
/// Everything the pop-out soundboard shows. Two views are equal when the window would look the same, so it only
/// redraws when something she can see changed.
/// </summary>
/// <param name="BoardId">The board showing, or null when she has none.</param>
/// <param name="Empty">What shows instead of buttons when the board has none, or null.</param>
/// <param name="KeysStatus">Whether her sound keys work right now, in a few words.</param>
/// <param name="ShowsTest">The Test keys button shows (she isn't live, and has keys to test or a test to stop).</param>
public sealed record SoundboardWindowView(
    IReadOnlyList<SoundboardTabView> Boards,
    string? BoardId,
    IReadOnlyList<SoundButtonView> Sounds,
    string? Empty,
    string KeysStatus,
    bool ShowsTest,
    string TestLabel,
    bool Testing)
{
    public IReadOnlyList<SoundGroupView> Groups { get; init; } = [];

    public IReadOnlyList<SoundTagGroupView> TagGroups { get; init; } = [];

    public IReadOnlyList<SoundTagView> Tags { get; init; } = [];

    public IReadOnlyList<string> SelectedTagKeys { get; init; } = [];

    public SoundboardRecordingView Recording { get; init; } =
        new("Record sound", "Record a sound", null, false, false, false);

    public SoundboardRecordingView VideoRecording { get; init; } =
        new("Record video", "Start video recording", null, false, false, false);

    public bool Equals(SoundboardWindowView? other) =>
        other is not null
        && Boards.SequenceEqual(other.Boards)
        && BoardId == other.BoardId
        && Sounds.SequenceEqual(other.Sounds)
        && Groups.SequenceEqual(other.Groups)
        && TagGroups.SequenceEqual(other.TagGroups)
        && Tags.SequenceEqual(other.Tags)
        && SelectedTagKeys.SequenceEqual(other.SelectedTagKeys)
        && Recording == other.Recording
        && VideoRecording == other.VideoRecording
        && Empty == other.Empty
        && KeysStatus == other.KeysStatus
        && ShowsTest == other.ShowsTest
        && TestLabel == other.TestLabel
        && Testing == other.Testing;

    public override int GetHashCode() => HashCode.Combine(
        HashCode.Combine(Boards.Count, BoardId, Sounds.Count, Empty, KeysStatus, ShowsTest, TestLabel, Testing),
        HashCode.Combine(Groups.Count, TagGroups.Count, Tags.Count, SelectedTagKeys.Count),
        Recording,
        VideoRecording);
}

/// <summary>The words and buttons of the pop-out soundboard (0.10.0).</summary>
public static class SoundboardWindowPresenter
{
    public const string Title = "Soundboard";
    public const string StopAllLabel = "Stop all";
    public const string StopAllName = "Stop all sounds";
    public const string CloseName = "Close soundboard window";
    public const string NoBoards = "You don't have a soundboard yet. Make one on the Soundboard page in Stream Studio.";
    public const string NoSounds = "No sounds on this board yet. Add them on the Soundboard page in Stream Studio.";
    public const string NoMatchingTags = "No sounds match these tags. Clear the filter to show the whole board.";
    public const string NotSet = "Not set";
    public const string DefaultColor = "#7C3AED";
    public const string DefaultEmoji = "🔊";

    /// <summary>The colour of a button's key words. Its name is white.</summary>
    public const string KeyColor = "#EEE8F8";

    // No part of a button is lighter than this, so its white name and its key words keep a contrast of at least 4.5:1.
    private const double MaxShadeLuminance = 0.14;

    /// <summary>The Soundboard page's button that pops it out, and what it says about it.</summary>
    public const string PopOutLabel = "Pop out";
    public const string PopInLabel = "Close pop-out";
    public const string PopOutHint = "Puts your sound buttons in a small window on top of your game. Clicking it doesn't take the keyboard from your game, and viewers don't see it.";

    /// <summary>The tray menu's item.</summary>
    public const string TrayOpen = "Pop out soundboard";
    public const string TrayClose = "Close soundboard window";

    /// <summary>Longest name shown on a button or a board; longer ones end in "…".</summary>
    public const int MaxNameLength = 48;

    /// <summary>
    /// The board the window shows: the one she picked last time, or the first one when she hasn't picked one or it's
    /// been deleted. Null when she has no boards.
    /// </summary>
    public static Soundboard? PickBoard(StudioState state, string? savedId)
    {
        ArgumentNullException.ThrowIfNull(state);
        return (savedId is null ? null : state.Soundboards.FirstOrDefault(b => b.Id == savedId)) ?? state.Soundboards.FirstOrDefault();
    }

    /// <summary>Everything the window shows right now.</summary>
    /// <param name="savedBoardId">The board she picked in the window, or null.</param>
    public static SoundboardWindowView View(
        StudioState state,
        string? savedBoardId,
        SoundKeysState keys,
        DateTimeOffset now,
        bool recorderOpen = false,
        OfflineRecordingStatus? video = null,
        IEnumerable<string>? selectedTagKeys = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(keys);
        var board = PickBoard(state, savedBoardId);
        var tabs = state.Soundboards
            .Select(b => new SoundboardTabView(b.Id, Plain(b.Name, "Soundboard"), ReferenceEquals(b, board)))
            .ToList();
        var tagChoices = SoundTags.Choices(state, board?.Sounds ?? []);
        var requestedTags = (selectedTagKeys ?? []).ToHashSet(StringComparer.Ordinal);
        var selectedTags = tagChoices
            .SelectMany(g => g.Tags)
            .Where(t => requestedTags.Contains(t.Key))
            .Select(t => t.Key)
            .ToArray();
        var filteredSounds = SoundTags.Filter(board?.Sounds ?? [], selectedTags);
        var groupsWithSounds = board is not null && selectedTags.Length > 0
            ? SoundTags.GroupsWithSounds(board, filteredSounds)
            : null;
        var groups = board?.Groups
            .Where(g => groupsWithSounds is null || groupsWithSounds.Contains(g.Id))
            .Select(g => new SoundGroupView(g.Id, Plain(g.Name, "Group"), Color(g.Color), g.ParentId))
            .ToList() ?? [];
        var sounds = filteredSounds
            .Select(s =>
            {
                var group = groups.FirstOrDefault(g => g.Id == s.GroupId);
                var tagLabel = string.Join(" · ", SoundTags.ChoicesForSound(state, s).Select(t => t.Name).Take(2));
                return new SoundButtonView(s.Id, Plain(s.Name, "Sound"), Emoji(s.Emoji), group?.Color ?? Color(s.Color), KeyText(s.Hotkey), group?.Id, tagLabel);
            })
            .ToList();
        var empty = board is null
            ? NoBoards
            : selectedTags.Length > 0 && sounds.Count == 0
                ? NoMatchingTags
                : board.Sounds.Count == 0 && board.Groups.Count == 0
                    ? NoSounds
                    : null;
        var hasKeys = SoundKeysPresenter.HasKeys(state);
        return new SoundboardWindowView(
            tabs,
            board?.Id,
            sounds,
            empty,
            SoundKeysPresenter.ShortStatus(keys, now, hasKeys),
            SoundKeysPresenter.ShowsTest(keys, hasKeys),
            SoundKeysPresenter.TestButtonLabel(keys),
            keys.Testing)
        {
            Groups = groups,
            TagGroups = tagChoices.Select(g => new SoundTagGroupView(g.Id, Plain(g.Name, "Tag group"))).ToArray(),
            Tags = tagChoices.SelectMany(g => g.Tags.Select(t => new SoundTagView(t.Key, Plain(t.Name, "Tag"), g.Id))).ToArray(),
            SelectedTagKeys = selectedTags,
            Recording = RecordingView(recorderOpen),
            VideoRecording = VideoRecordingView(video ?? new OfflineRecordingStatus()),
        };
    }

    /// <summary>It stays clickable while the recorder is open, so it can bring it to the front.</summary>
    public static SoundboardRecordingView RecordingView(bool open = false) =>
        new("Record sound", open ? "The sound recorder is open. Bring it to the front." : "Record a sound", null, open, false, false);

    /// <summary>The separate local video control follows recording started here, on Record, or with a key.</summary>
    public static SoundboardRecordingView VideoRecordingView(OfflineRecordingStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        var clock = DurationText.Clock(status.Elapsed);
        return status.Phase switch
        {
            StreamRecordingPhase.Starting => new("Starting…", "Starting video recording", "Starting your recording…", true, true, false),
            StreamRecordingPhase.Recording => new(
                $"Stop {clock}",
                "Stop video recording",
                $"{(status.Paused ? "Paused" : "Recording")} · {clock}" + (status.Problem is null ? "" : $" · {status.Problem}"),
                true,
                false,
                status.Problem is not null),
            StreamRecordingPhase.Finishing => new("Saving…", "Saving video recording", "Saving your video…", true, true, false),
            StreamRecordingPhase.Failed => new(
                "Try again",
                "Try starting video recording again",
                status.Problem ?? "Recording needs attention.",
                false,
                false,
                true),
            _ => new(
                "Record video",
                "Start video recording",
                status.FilePath is null ? null : $"Video saved · {clock}",
                false,
                false,
                false),
        };
    }

    /// <summary>A sound's key in words, or "Not set". A key that can't be read shows as she typed it.</summary>
    public static string KeyText(string? hotkey)
    {
        if (string.IsNullOrWhiteSpace(hotkey)) return NotSet;
        return HotkeyGesture.TryParse(hotkey, out var gesture, out _) ? gesture.ToFriendlyString() : Plain(hotkey, NotSet);
    }

    /// <summary>A button's colour as #RRGGBB, or the soundboard's purple when it isn't one.</summary>
    public static string Color(string? color)
    {
        var text = color?.Trim();
        if (text is { Length: 7 } && text[0] == '#' && int.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _))
        {
            return text.ToUpperInvariant();
        }

        return DefaultColor;
    }

    /// <summary>A button's emoji: at most two characters as she sees them, or the speaker when there's none.</summary>
    public static string Emoji(string? emoji)
    {
        var text = emoji?.Trim();
        if (string.IsNullOrEmpty(text) || text.Any(char.IsControl)) return DefaultEmoji;
        var info = new StringInfo(text);
        return info.LengthInTextElements <= 2 ? text : info.SubstringByTextElements(0, 2);
    }

    /// <summary>
    /// A button's shades as #RRGGBB, from its colour: darker towards the bottom like the Soundboard page's buttons, and
    /// dark enough that the words on it stay easy to read whatever colour she picked. A light colour (white, yellow) is
    /// darkened further. The border is lighter.
    /// </summary>
    public static (string Top, string Bottom, string Border) Shades(string? color)
    {
        var rgb = int.Parse(Color(color).AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        double r = (rgb >> 16) & 0xFF, g = (rgb >> 8) & 0xFF, b = rgb & 0xFF;
        var darker = 1.0;
        while (darker > 0.05 && Luminance(r * 0.72 * darker, g * 0.72 * darker, b * 0.72 * darker) > MaxShadeLuminance) darker *= 0.95;
        return (
            Hex(r * 0.72 * darker, g * 0.72 * darker, b * 0.72 * darker),
            Hex(r * 0.42 * darker, g * 0.42 * darker, b * 0.42 * darker),
            Hex(r * 0.65 + 255 * 0.35, g * 0.65 + 255 * 0.35, b * 0.65 + 255 * 0.35));
    }

    private static string Hex(double r, double g, double b) =>
        string.Create(CultureInfo.InvariantCulture, $"#{Channel(r):X2}{Channel(g):X2}{Channel(b):X2}");

    private static int Channel(double value) => (int)Math.Clamp(Math.Round(value), 0, 255);

    // How light a colour looks (WCAG relative luminance), as it will be drawn.
    private static double Luminance(double r, double g, double b) =>
        0.2126 * Linear(Channel(r)) + 0.7152 * Linear(Channel(g)) + 0.0722 * Linear(Channel(b));

    private static double Linear(int channel)
    {
        var c = channel / 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    /// <summary>A name on one line, without control characters, cut short with "…" when it's long; the fallback when it's empty.</summary>
    public static string Plain(string? text, string fallback)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        var plain = new StringBuilder(Math.Min(text.Length, MaxNameLength + 1));
        var space = false;
        foreach (var c in text.Trim())
        {
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                space = plain.Length > 0;
                continue;
            }

            if (space)
            {
                plain.Append(' ');
                space = false;
            }

            plain.Append(c);
            if (plain.Length > MaxNameLength) break;
        }

        if (plain.Length == 0) return fallback;
        if (plain.Length <= MaxNameLength) return plain.ToString();

        // Cut on whole characters as she sees them, so an emoji or accent isn't split.
        var cut = new StringBuilder(MaxNameLength);
        var elements = StringInfo.GetTextElementEnumerator(plain.ToString());
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            if (cut.Length + element.Length > MaxNameLength - 1) break;
            cut.Append(element);
        }

        return cut.ToString().TrimEnd() + "…";
    }
}
