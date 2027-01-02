using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Shallot;

/// <summary>
/// Copies only public graphics fields, and the theme's look, into the normal overlay model. Teleprompter scripts never enter
/// this path.
/// </summary>
public static class ShallotBroadcast
{
    public const string NetworkBugName = "News network bug";
    public const string LowerThirdName = "News lower third";
    public const string TickerName = "News ticker";
    private const string Separator = "  •  ";

    public static void Take(StudioState studio, ShallotState shallot, ShallotRundownItem item, DateTimeOffset now) =>
        Take(studio, shallot, item, now, includeBug: true, includeLowerThird: true, includeTicker: true, hideDisabled: true);

    /// <summary>Builds an overlay-only preview from public fields without changing either live state.</summary>
    public static StudioState Preview(StudioState studio, ShallotState shallot, ShallotRundownItem item, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(studio);
        ArgumentNullException.ThrowIfNull(shallot);
        ArgumentNullException.ThrowIfNull(item);

        var preview = StudioJson.DeepClone(studio);
        var draft = new ShallotState
        {
            Graphics = StudioJson.DeepClone(shallot.Graphics),
        };
        draft.Graphics.NetworkBugTextId ??= PreviewId(preview, "shallot-preview-network-bug");
        draft.Graphics.LowerThirdTextId ??= PreviewId(preview, "shallot-preview-lower-third");
        draft.Graphics.TickerTextId ??= PreviewId(preview, "shallot-preview-ticker");
        Take(preview, draft, item, now);
        return preview;
    }

    public static void TakeTicker(StudioState studio, ShallotState shallot, DateTimeOffset now) =>
        Take(studio, shallot, shallot.Selected ?? new ShallotRundownItem(), now, includeBug: false, includeLowerThird: false);

    public static void TakeLowerThird(StudioState studio, ShallotState shallot, ShallotRundownItem item, DateTimeOffset now) =>
        Take(studio, shallot, item, now, includeBug: false, includeTicker: false);

    public static void TakeBug(StudioState studio, ShallotState shallot, DateTimeOffset now) =>
        Take(studio, shallot, shallot.Selected ?? new ShallotRundownItem(), now, includeLowerThird: false, includeTicker: false);

    public static void Hide(StudioState studio, ShallotState shallot, bool bug = true, bool lowerThird = true, bool ticker = true)
    {
        if (bug) Hide(studio, shallot.Graphics.NetworkBugTextId);
        if (lowerThird) Hide(studio, shallot.Graphics.LowerThirdTextId);
        if (ticker) Hide(studio, shallot.Graphics.TickerTextId);
    }

    public static void TakeOffAir(StudioState studio, ShallotState shallot)
    {
        Hide(studio, shallot);
        shallot.OnAirRundownId = null;
    }

    public static bool IsVisible(StudioState studio, string? id) =>
        id is not null && studio.Texts.FirstOrDefault(text => text.Id == id)?.Visible == true;

    /// <summary>
    /// After a take on a copy of the News state: which text items it used and the theme each took on, for the live state
    /// to remember. Nothing she edits is copied.
    /// </summary>
    public static void KeepTakenGraphics(ShallotGraphics live, ShallotGraphics taken)
    {
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(taken);
        live.NetworkBugTextId = taken.NetworkBugTextId;
        live.LowerThirdTextId = taken.LowerThirdTextId;
        live.TickerTextId = taken.TickerTextId;
        live.NetworkBugStyledWith = taken.NetworkBugStyledWith;
        live.LowerThirdStyledWith = taken.LowerThirdStyledWith;
        live.TickerStyledWith = taken.TickerStyledWith;
    }

    /// <summary>What the ticker says: its label, then the slogan, then each headline.</summary>
    private static string TickerText(ShallotGraphics graphics)
    {
        var parts = new List<string> { graphics.TickerLabel };
        if (!string.IsNullOrWhiteSpace(graphics.Slogan)) parts.Add(graphics.Slogan.Trim());
        parts.AddRange(graphics.TickerLines.Where(static line => !string.IsNullOrWhiteSpace(line)));
        return string.Join(Separator, parts);
    }

    private static void Take(
        StudioState studio,
        ShallotState shallot,
        ShallotRundownItem item,
        DateTimeOffset now,
        bool includeBug = true,
        bool includeLowerThird = true,
        bool includeTicker = true,
        bool hideDisabled = false)
    {
        ArgumentNullException.ThrowIfNull(studio);
        ArgumentNullException.ThrowIfNull(shallot);
        ArgumentNullException.ThrowIfNull(item);
        var graphics = shallot.Graphics;
        var theme = ShallotThemes.Get(graphics.Theme, studio.Brand);
        if (includeBug && !graphics.UseNetworkBug && hideDisabled)
        {
            Hide(studio, graphics.NetworkBugTextId);
        }
        else if (includeBug && graphics.UseNetworkBug)
        {
            var bug = GetOrAdd(studio, graphics.NetworkBugTextId, TextKind.Banner, NetworkBugName, NetworkBugBox, theme.NetworkBug.NewStyle("center"), out var made);
            graphics.NetworkBugTextId = bug.Id;
            graphics.NetworkBugStyledWith = Restyle(bug, theme, theme.NetworkBug, graphics.NetworkBugStyledWith, made);
            bug.Text = graphics.NetworkBug;
            Show(bug, now);
        }

        if (includeLowerThird && !graphics.UseLowerThird && hideDisabled)
        {
            Hide(studio, graphics.LowerThirdTextId);
        }
        else if (includeLowerThird && graphics.UseLowerThird)
        {
            var lower = GetOrAdd(studio, graphics.LowerThirdTextId, TextKind.LowerThird, LowerThirdName, LowerThirdBox, theme.LowerThird.NewStyle("left"), out var made);
            graphics.LowerThirdTextId = lower.Id;
            graphics.LowerThirdStyledWith = Restyle(lower, theme, theme.LowerThird, graphics.LowerThirdStyledWith, made);
            lower.Text = item.Presenter;
            lower.Subtitle = string.IsNullOrWhiteSpace(item.Location) ? item.Role : $"{item.Role}{Separator}{item.Location}";
            Show(lower, now);
        }

        if (includeTicker && !graphics.UseTicker && hideDisabled)
        {
            Hide(studio, graphics.TickerTextId);
        }
        else if (includeTicker && graphics.UseTicker)
        {
            var ticker = GetOrAdd(studio, graphics.TickerTextId, TextKind.Ticker, TickerName, TickerBox, theme.Ticker.NewStyle("left"), out var made);
            graphics.TickerTextId = ticker.Id;
            graphics.TickerStyledWith = Restyle(ticker, theme, theme.Ticker, graphics.TickerStyledWith, made);
            ticker.Text = TickerText(graphics);
            ticker.TickerSpeed = graphics.TickerSpeed;
            Show(ticker, now);
        }
    }

    // A graphic takes on the theme once, when the theme has changed since it was last styled, so what she sets in
    // Text & banners stays until she picks another theme. One made before themes was in the classic look.
    private static string Restyle(TextItem item, ShallotTheme theme, ShallotGraphicLook look, string? styledWith, bool made)
    {
        if (!made && !string.Equals(styledWith ?? ShallotThemes.ClassicId, theme.Id, StringComparison.Ordinal))
        {
            item.Style ??= new TextStyle();
            look.ApplyTo(item.Style);
        }

        return theme.Id;
    }

    private static TextItem GetOrAdd(
        StudioState studio,
        string? id,
        TextKind kind,
        string name,
        Func<int, LayoutBox> makeBox,
        TextStyle style,
        out bool made)
    {
        var existing = studio.Texts.FirstOrDefault(text => text.Id == id);
        if (existing is not null)
        {
            existing.Kind = kind;
            existing.Name = name;
            existing.Scenes = null;
            made = false;
            return existing;
        }

        var item = new TextItem
        {
            Id = id ?? StudioIds.New(),
            Name = name,
            Kind = kind,
            Scenes = null,
            Box = makeBox(NextZ(studio)),
            Style = style,
            Animation = kind == TextKind.Ticker ? ShowAnimation.Fade : ShowAnimation.Slide,
        };
        studio.Texts.Add(item);
        made = true;
        return item;
    }

    private static void Show(TextItem item, DateTimeOffset now)
    {
        item.Visible = true;
        item.ShownAt = now;
        item.AutoHideSeconds = null;
        item.SceneIntroSeconds = null;
    }

    private static void Hide(StudioState studio, string? id)
    {
        if (id is not null && studio.Texts.FirstOrDefault(text => text.Id == id) is { } item)
        {
            item.Visible = false;
        }
    }

    private static int NextZ(StudioState studio)
    {
        var boxes = studio.OccupiedBoxes().Select(box => box.Z).ToArray();
        return boxes.Length == 0 ? 1000 : boxes.Max() + 1;
    }

    private static string PreviewId(StudioState studio, string preferred)
    {
        var id = preferred;
        while (studio.Texts.Any(text => text.Id == id)) id += "-";
        return id;
    }

    private static LayoutBox NetworkBugBox(int z) => new() { X = 1620, Y = 48, Width = 248, Height = 72, Z = z };
    private static LayoutBox LowerThirdBox(int z) => new() { X = 76, Y = 800, Width = 940, Height = 140, Z = z };
    private static LayoutBox TickerBox(int z) => new() { X = 0, Y = 1000, Width = 1920, Height = 80, Z = z };
}
