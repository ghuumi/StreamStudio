using StreamStudio.Core.Branding;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Shallot;

/// <summary>How one managed graphic looks in a theme: its lettering and colours.</summary>
public sealed record ShallotGraphicLook(string FontFamily, double FontSize, string Color, string Background)
{
    /// <summary>The whole style of a graphic made for the first time.</summary>
    public TextStyle NewStyle(string align) => new()
    {
        FontFamily = FontFamily,
        FontSize = FontSize,
        Bold = true,
        Color = Color,
        Background = Background,
        Align = align,
    };

    /// <summary>Restyles a graphic she already has: its lettering and colours change, its size and alignment stay hers.</summary>
    public void ApplyTo(TextStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        style.FontFamily = FontFamily;
        style.Bold = true;
        style.Color = Color;
        style.Background = Background;
        style.OutlineWidth = 0;
    }
}

/// <summary>A look for the News page and for the network bug, lower third and ticker it takes.</summary>
public sealed record ShallotTheme(string Id, ShallotGraphicLook NetworkBug, ShallotGraphicLook LowerThird, ShallotGraphicLook Ticker);

public static class ShallotThemes
{
    public const string GlomerulusId = "glomerulus";
    public const string ClassicId = "classic";
    public const string BrandForgeId = "brandforge";

    /// <summary>The Glomerulus: kidney maroon and filtered gold, shouted in Impact.</summary>
    public static ShallotTheme Glomerulus { get; } = new(
        GlomerulusId,
        NetworkBug: new("Impact", 32, "#FFD54A", "rgba(110,14,38,0.98)"),
        LowerThird: new("Impact", 42, "#FFE7A3", "rgba(43,8,20,0.96)"),
        Ticker: new("Impact", 30, "#3A0614", "rgba(255,200,61,0.98)"));

    /// <summary>The original newsroom: graphite and signal red.</summary>
    public static ShallotTheme Classic { get; } = new(
        ClassicId,
        NetworkBug: new("Bahnschrift SemiCondensed", 32, "#FFFFFF", "rgba(184,32,48,0.98)"),
        LowerThird: new("Bahnschrift SemiCondensed", 42, "#FFFFFF", "rgba(10,16,24,0.96)"),
        Ticker: new("Bahnschrift SemiCondensed", 30, "#FFFFFF", "rgba(5,8,13,0.98)"));

    public static IReadOnlyList<ShallotTheme> All { get; } = [Glomerulus, Classic];

    public static ShallotTheme Default => Glomerulus;

    public static ShallotTheme? Find(string? id, BrandForgeKit? brand = null)
    {
        if (id == BrandForgeId && brand is not null) return FromBrandForge(brand);
        return All.FirstOrDefault(theme => string.Equals(theme.Id, id, StringComparison.Ordinal));
    }

    public static ShallotTheme Get(string? id, BrandForgeKit? brand = null) => Find(id, brand) ?? Default;

    public static bool IsKnown(string? id) =>
        id == BrandForgeId || All.Any(theme => string.Equals(theme.Id, id, StringComparison.Ordinal));

    public static ShallotTheme FromBrandForge(BrandForgeKit brand)
    {
        ArgumentNullException.ThrowIfNull(brand);
        if (!brand.IsValid()) throw new InvalidOperationException("The BrandForge kit is not valid.");
        var onStream = brand.Dark;
        var heading = brand.Typography.HeadingFontFamily;
        return new(
            BrandForgeId,
            NetworkBug: new(heading, 32, onStream.OnAccent, Rgba(onStream.Accent, 0.98)),
            LowerThird: new(heading, 42, onStream.OnAccent, Rgba(onStream.Accent, 0.96)),
            Ticker: new(heading, 30, onStream.Ink, Rgba(onStream.Surface, 0.98)));
    }

    private static string Rgba(string hex, double alpha)
    {
        var red = int.Parse(hex.AsSpan(1, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        var green = int.Parse(hex.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        var blue = int.Parse(hex.AsSpan(5, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"rgba({red},{green},{blue},{alpha})");
    }
}
