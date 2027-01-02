using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Branding;

public sealed class BrandForgeKit
{
    public const int CurrentVersion = 1;
    public const int MaxJsonBytes = 2 * 1024 * 1024;

    public int Version { get; set; } = CurrentVersion;
    public string SourceId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Primary { get; set; } = "#000000";
    public string Secondary { get; set; } = "#000000";
    public string PaletteAccent { get; set; } = "#000000";
    public BrandForgeThemeColors Light { get; set; } = new();
    public BrandForgeThemeColors Dark { get; set; } = new();
    public BrandForgeTypography Typography { get; set; } = new();
    public BrandForgeSpacing Spacing { get; set; } = new();
    public BrandForgeRadius Radius { get; set; } = new();
    public BrandForgeShadow Shadow { get; set; } = new();

    public static bool TryRead(
        ReadOnlyMemory<byte> json,
        out BrandForgeKit? kit,
        out BrandForgeKitProblem? problem)
    {
        kit = null;
        problem = null;
        if (json.IsEmpty)
        {
            problem = new("$", "Choose a BrandForge v1 kit JSON file.");
            return false;
        }

        if (json.Length > MaxJsonBytes)
        {
            problem = new("$", "That BrandForge kit is too large.");
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            kit = Read(document.RootElement);
            return true;
        }
        catch (JsonException)
        {
            problem = new("$", "This file is not valid JSON.");
            return false;
        }
        catch (BrandForgeKitReadException ex)
        {
            problem = ex.Problem;
            return false;
        }
    }

    /// <summary>Drops a hand-edited or old studio file's invalid brand data instead of letting it reach CSS or XAML.</summary>
    public static BrandForgeKit? Normalize(BrandForgeKit? kit)
    {
        if (kit is null || !kit.IsValid()) return null;
        kit.Version = CurrentVersion;
        kit.Name = kit.Name.Trim();
        kit.Primary = kit.Primary.ToUpperInvariant();
        kit.Secondary = kit.Secondary.ToUpperInvariant();
        kit.PaletteAccent = kit.PaletteAccent.ToUpperInvariant();
        kit.Light.Uppercase();
        kit.Dark.Uppercase();
        return kit;
    }

    public bool IsValid()
    {
        return Version == CurrentVersion
            && IsText(SourceId, 1, 100)
            && IsText(Name, 1, 60)
            && Name.Trim().Length > 0
            && IsHex(Primary)
            && IsHex(Secondary)
            && IsHex(PaletteAccent)
            && Light?.IsValid() == true
            && Dark?.IsValid() == true
            && Typography?.IsValid() == true
            && Spacing?.IsValid() == true
            && Radius?.IsValid() == true
            && Shadow?.IsValid() == true;
    }

    /// <summary>Applies the imported kit to current stream graphics; layout, wording and custom sizes stay intact.</summary>
    public void ApplyTo(StudioState studio)
    {
        ArgumentNullException.ThrowIfNull(studio);
        if (!IsValid()) throw new InvalidOperationException("The BrandForge kit is not valid.");

        studio.Brand = StudioJson.DeepClone(this);
        var onStream = Dark;
        foreach (var text in studio.Texts ?? [])
        {
            if (text is null) continue;
            var background = text.Kind is TextKind.Ticker or TextKind.Socials
                ? Rgba(onStream.Surface, 0.92)
                : Rgba(onStream.Accent, 0.96);
            var foreground = text.Kind is TextKind.Ticker or TextKind.Socials
                ? onStream.Ink
                : onStream.OnAccent;
            ApplyTextStyle(text.Style ??= new TextStyle(), Typography.HeadingFontFamily, foreground, background);
        }

        foreach (var timer in studio.Timers ?? [])
        {
            if (timer is null) continue;
            ApplyTextStyle(
                timer.Style ??= new TextStyle { FontSize = 72 },
                Typography.HeadingFontFamily,
                onStream.Ink,
                Rgba(onStream.Surface, 0.92));
        }

        foreach (var goal in studio.Goals ?? [])
        {
            if (goal is not null) goal.Color = onStream.Accent;
        }

        foreach (var screen in studio.Screens ?? [])
        {
            if (screen is null) continue;
            if (screen.Background is null) screen.Background = new ScreenBackground();
            if (screen.Background.Kind != BackgroundKind.Media)
            {
                screen.Background.Kind = BackgroundKind.Gradient;
                screen.Background.Color1 = onStream.Surface;
                screen.Background.Color2 = onStream.Accent;
            }

            ApplyTextStyle(
                screen.TitleStyle ??= new TextStyle { FontSize = 110, Background = "transparent" },
                Typography.HeadingFontFamily,
                onStream.Ink,
                "transparent");
        }

        studio.Chat ??= new ChatOverlaySettings();
        studio.Chat.FontFamily = Typography.BodyFontFamily;
        studio.Chat.Background = Rgba(onStream.Surface, 0.78);
    }

    /// <summary>BrandForge token names used by its CSS and JSON exports, with safe validated values.</summary>
    public string CssVariables()
    {
        if (!IsValid()) return "";
        var values = new List<(string Name, string Value)>
        {
            ("--bf-color-palette-primary", Primary),
            ("--bf-color-palette-secondary", Secondary),
            ("--bf-color-palette-accent", PaletteAccent),
            ("--bf-color-light-surface", Light.Surface),
            ("--bf-color-light-ink", Light.Ink),
            ("--bf-color-light-accent", Light.Accent),
            ("--bf-color-light-on-accent", Light.OnAccent),
            ("--bf-color-dark-surface", Dark.Surface),
            ("--bf-color-dark-ink", Dark.Ink),
            ("--bf-color-dark-accent", Dark.Accent),
            ("--bf-color-dark-on-accent", Dark.OnAccent),
            ("--bf-typography-family-heading", Typography.HeadingFontFamily),
            ("--bf-typography-family-body", Typography.BodyFontFamily),
            ("--bf-spacing-small", Px(Spacing.Small)),
            ("--bf-spacing-medium", Px(Spacing.Medium)),
            ("--bf-spacing-large", Px(Spacing.Large)),
            ("--bf-radius-control", Px(Radius.Control)),
            ("--bf-radius-panel", Px(Radius.Panel)),
            ("--bf-shadow-raised", $"0 {Px(Shadow.Offset)} {Px(Shadow.Blur)} rgb(0 0 0 / {Number(Shadow.Opacity)})"),
        };

        var scaleSteps = new[] { 50, 100, 200, 300, 400, 500, 600, 700, 800, 900 };
        for (var index = 0; index < scaleSteps.Length; index++)
        {
            values.Add(($"--bf-color-scale-{scaleSteps[index]}", ColorScale(Primary, index)));
        }

        for (var step = -1; step <= 4; step++)
        {
            var name = step switch
            {
                -1 => "caption",
                0 => "body",
                1 => "lead",
                2 => "title",
                3 => "headline",
                _ => "display",
            };
            var size = Round(Typography.Base * Math.Pow(Typography.Ratio, step));
            var lineHeight = Round(size * (step >= 2 ? Typography.HeadingLeading : Typography.BodyLeading));
            values.Add(($"--bf-typography-scale-{name}-size", Px(size)));
            values.Add(($"--bf-typography-scale-{name}-line-height", Px(lineHeight)));
        }

        return string.Join("; ", values.Select(value => $"{value.Name}: {value.Value}")) + ";";
    }

    private static BrandForgeKit Read(JsonElement root)
    {
        var document = Object(root, "$");
        if (Integer(document, "version", "$.version") != CurrentVersion)
            throw new BrandForgeKitReadException(new("$.version", "Only BrandForge kit version 1 is supported."));

        var sourceId = Text(document, "id", "$.id", 1, 100);
        var name = Text(document, "name", "$.name", 1, 60);
        if (name.Trim().Length == 0)
            throw new BrandForgeKitReadException(new("$.name", "The kit name cannot be blank."));

        Hex(document, "base", "$.base");
        if (!Harmonies.Contains(Text(document, "harmony", "$.harmony", 1, 40)))
            throw new BrandForgeKitReadException(new("$.harmony", "The palette harmony is not supported."));

        var swatches = Member(document, "swatches", "$.swatches");
        if (swatches.ValueKind != JsonValueKind.Array || swatches.GetArrayLength() != 3)
            throw new BrandForgeKitReadException(new("$.swatches", "A BrandForge kit needs three palette swatches."));
        var colors = swatches.EnumerateArray().Select((swatch, index) =>
        {
            var value = Object(swatch, $"$.swatches[{index}]");
            var hex = Hex(value, "hex", $"$.swatches[{index}].hex");
            _ = Boolean(value, "locked", $"$.swatches[{index}].locked");
            return hex;
        }).ToArray();

        var roles = Object(Member(document, "colors", "$.colors"), "$.colors");
        var lightOverrides = ReadRoleOverrides(Member(roles, "light", "$.colors.light"), "$.colors.light");
        var darkOverrides = ReadRoleOverrides(Member(roles, "dark", "$.colors.dark"), "$.colors.dark");
        var light = ResolveRoles(colors[0], dark: false, lightOverrides);
        var dark = ResolveRoles(colors[0], dark: true, darkOverrides);

        var typography = Object(Member(document, "typography", "$.typography"), "$.typography");
        var heading = Text(typography, "heading", "$.typography.heading", 1, 40);
        var body = Text(typography, "body", "$.typography.body", 1, 40);
        if (!BrandForgeTypography.FontStacks.ContainsKey(heading))
            throw new BrandForgeKitReadException(new("$.typography.heading", "The heading font is not in BrandForge v1."));
        if (!BrandForgeTypography.FontStacks.ContainsKey(body))
            throw new BrandForgeKitReadException(new("$.typography.body", "The body font is not in BrandForge v1."));
        var typographyValue = new BrandForgeTypography
        {
            Heading = heading,
            Body = body,
            Base = Number(typography, "base", "$.typography.base", 12, 24),
            Ratio = Number(typography, "ratio", "$.typography.ratio", 1.05, 1.5),
            BodyLeading = Number(typography, "bodyLeading", "$.typography.bodyLeading", 1, 2),
            HeadingLeading = Number(typography, "headingLeading", "$.typography.headingLeading", 1, 2),
        };

        var spacing = Object(Member(document, "spacing", "$.spacing"), "$.spacing");
        var spacingValue = new BrandForgeSpacing
        {
            Small = Number(spacing, "small", "$.spacing.small", 0, 48),
            Medium = Number(spacing, "medium", "$.spacing.medium", 0, 48),
            Large = Number(spacing, "large", "$.spacing.large", 0, 48),
        };
        var radius = Object(Member(document, "radius", "$.radius"), "$.radius");
        var radiusValue = new BrandForgeRadius
        {
            Control = Number(radius, "control", "$.radius.control", 0, 48),
            Panel = Number(radius, "panel", "$.radius.panel", 0, 48),
        };
        var shadow = Object(Member(document, "shadow", "$.shadow"), "$.shadow");
        var shadowValue = new BrandForgeShadow
        {
            Offset = Number(shadow, "offset", "$.shadow.offset", 0, 40),
            Blur = Number(shadow, "blur", "$.shadow.blur", 0, 80),
            Opacity = Number(shadow, "opacity", "$.shadow.opacity", 0, 1),
        };

        var guidance = Object(Member(document, "guidance", "$.guidance"), "$.guidance");
        _ = Text(guidance, "use", "$.guidance.use", 0, 600);
        _ = Text(guidance, "avoid", "$.guidance.avoid", 0, 600);

        if (document.TryGetProperty("icon", out var icon)) ValidateIcon(icon);

        return new BrandForgeKit
        {
            SourceId = sourceId,
            Name = name.Trim(),
            Primary = colors[0],
            Secondary = colors[1],
            PaletteAccent = colors[2],
            Light = light,
            Dark = dark,
            Typography = typographyValue,
            Spacing = spacingValue,
            Radius = radiusValue,
            Shadow = shadowValue,
        };
    }

    private static BrandForgeThemeColors ResolveRoles(
        string primary,
        bool dark,
        BrandForgeThemeColorOverrides overrides)
    {
        var surface = overrides.Surface ?? Mix(primary, dark ? "#000000" : "#FFFFFF", dark ? 0.83 : 0.96);
        var accent = overrides.Accent ?? (dark ? Mix(primary, "#FFFFFF", 0.36) : primary);
        return new BrandForgeThemeColors
        {
            Surface = surface,
            Ink = overrides.Ink ?? ReadableInk(surface),
            Accent = accent,
            OnAccent = overrides.OnAccent ?? ReadableInk(accent),
        };
    }

    private static BrandForgeThemeColorOverrides ReadRoleOverrides(JsonElement value, string path)
    {
        var roles = Object(value, path);
        return new BrandForgeThemeColorOverrides
        {
            Surface = OptionalHex(roles, "surface", path + ".surface"),
            Ink = OptionalHex(roles, "ink", path + ".ink"),
            Accent = OptionalHex(roles, "accent", path + ".accent"),
            OnAccent = OptionalHex(roles, "onAccent", path + ".onAccent"),
        };
    }

    private static void ValidateIcon(JsonElement iconValue)
    {
        const string path = "$.icon";
        var icon = Object(iconValue, path);
        var source = Text(icon, "source", path + ".source", 1, 10);
        if (source is not ("monogram" or "logo"))
            throw new BrandForgeKitReadException(new(path + ".source", "The icon source is not supported."));
        _ = Text(icon, "monogram", path + ".monogram", 0, 3);
        if (icon.TryGetProperty("logo", out var logoValue) && logoValue.ValueKind != JsonValueKind.Null)
        {
            var logo = Object(logoValue, path + ".logo");
            _ = Text(logo, "name", path + ".logo.name", 1, 120);
            var dataUrl = Text(logo, "dataUrl", path + ".logo.dataUrl", 1, 1_500_000);
            if (!IsImageDataUrl(dataUrl))
                throw new BrandForgeKitReadException(new(path + ".logo.dataUrl", "The logo must be a PNG or SVG data URL."));
            _ = Number(logo, "width", path + ".logo.width", 0.0001, 4096);
            _ = Number(logo, "height", path + ".logo.height", 0.0001, 4096);
            _ = Boolean(logo, "opaque", path + ".logo.opaque");
        }

        _ = Boolean(icon, "tint", path + ".tint");
        _ = Paint(icon, "background", path + ".background");
        var foreground = Text(icon, "foreground", path + ".foreground", 1, 30);
        if (foreground != "auto" && !PaintKeys.Contains(foreground) && !IsHex(foreground))
            throw new BrandForgeKitReadException(new(path + ".foreground", "The icon text colour is not supported."));
        _ = Number(icon, "scale", path + ".scale", 0.3, 0.64);
        var splash = Object(Member(icon, "splash", path + ".splash"), path + ".splash");
        _ = Paint(splash, "light", path + ".splash.light");
        _ = Paint(splash, "dark", path + ".splash.dark");
    }

    private static string Paint(JsonElement value, string name, string path)
    {
        var paint = Text(value, name, path, 1, 30);
        if (!PaintKeys.Contains(paint) && !IsHex(paint))
            throw new BrandForgeKitReadException(new(path, "The BrandForge paint value is not supported."));
        return paint.StartsWith('#') ? paint.ToUpperInvariant() : paint;
    }

    private static bool IsImageDataUrl(string value)
    {
        const string png = "data:image/png;base64,";
        const string svg = "data:image/svg+xml;base64,";
        var prefix = value.StartsWith(png, StringComparison.Ordinal) ? png
            : value.StartsWith(svg, StringComparison.Ordinal) ? svg
            : null;
        if (prefix is null || value.Length == prefix.Length) return false;
        var payload = value.AsSpan(prefix.Length);
        var padding = 0;
        foreach (var character in payload)
        {
            if (character == '=')
            {
                padding++;
                continue;
            }

            if (padding > 0
                || character is not ('A' or 'B' or 'C' or 'D' or 'E' or 'F' or 'G' or 'H' or 'I' or 'J'
                    or 'K' or 'L' or 'M' or 'N' or 'O' or 'P' or 'Q' or 'R' or 'S' or 'T'
                    or 'U' or 'V' or 'W' or 'X' or 'Y' or 'Z'
                    or 'a' or 'b' or 'c' or 'd' or 'e' or 'f' or 'g' or 'h' or 'i' or 'j'
                    or 'k' or 'l' or 'm' or 'n' or 'o' or 'p' or 'q' or 'r' or 's' or 't'
                    or 'u' or 'v' or 'w' or 'x' or 'y' or 'z'
                    or '0' or '1' or '2' or '3' or '4' or '5' or '6' or '7' or '8' or '9'
                    or '+' or '/'))
            {
                return false;
            }
        }
        return padding <= 2 && payload.Length % 4 == 0;
    }

    private static JsonElement Object(JsonElement value, string path)
    {
        if (value.ValueKind == JsonValueKind.Object) return value;
        throw new BrandForgeKitReadException(new(path, "Expected an object."));
    }

    private static JsonElement Member(JsonElement value, string name, string path)
    {
        if (value.TryGetProperty(name, out var member)) return member;
        throw new BrandForgeKitReadException(new(path, "The required field is missing."));
    }

    private static string Text(JsonElement value, string name, string path, int minimum, int maximum)
    {
        var member = Member(value, name, path);
        if (member.ValueKind != JsonValueKind.String || member.GetString() is not { } text || text.Length < minimum || text.Length > maximum)
            throw new BrandForgeKitReadException(new(path, $"Expected text between {minimum} and {maximum} letters."));
        return text;
    }

    private static int Integer(JsonElement value, string name, string path)
    {
        var member = Member(value, name, path);
        if (member.ValueKind != JsonValueKind.Number || !member.TryGetInt32(out var number))
            throw new BrandForgeKitReadException(new(path, "Expected a whole number."));
        return number;
    }

    private static double Number(JsonElement value, string name, string path, double minimum, double maximum)
    {
        var member = Member(value, name, path);
        if (member.ValueKind != JsonValueKind.Number || !member.TryGetDouble(out var number)
            || !double.IsFinite(number) || number < minimum || number > maximum)
        {
            throw new BrandForgeKitReadException(new(path, $"Expected a number from {Number(minimum)} to {Number(maximum)}."));
        }
        return number;
    }

    private static bool Boolean(JsonElement value, string name, string path)
    {
        var member = Member(value, name, path);
        if (member.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new BrandForgeKitReadException(new(path, "Expected true or false."));
        return member.GetBoolean();
    }

    private static string Hex(JsonElement value, string name, string path)
    {
        var color = Text(value, name, path, 7, 7);
        if (!IsHex(color))
            throw new BrandForgeKitReadException(new(path, "Expected a six-digit hex colour such as #8B5CF6."));
        return color.ToUpperInvariant();
    }

    private static string? OptionalHex(JsonElement value, string name, string path)
    {
        if (!value.TryGetProperty(name, out var member)) return null;
        if (member.ValueKind != JsonValueKind.String || member.GetString() is not { } color || !IsHex(color))
            throw new BrandForgeKitReadException(new(path, "Expected a six-digit hex colour such as #8B5CF6."));
        return color.ToUpperInvariant();
    }

    private static bool IsHex(string? value)
    {
        if (value is not { Length: 7 } || value[0] != '#') return false;
        return value.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEFabcdef".AsSpan()) < 0;
    }

    private static bool IsText(string? value, int minimum, int maximum) =>
        value is not null && value.Length >= minimum && value.Length <= maximum;

    private static void ApplyTextStyle(TextStyle style, string fontFamily, string foreground, string background)
    {
        style.FontFamily = fontFamily;
        style.Bold = true;
        style.Color = foreground;
        style.Background = background;
        style.OutlineWidth = 0;
    }

    private static string ColorScale(string color, int index)
    {
        var amounts = new[] { 0.94, 0.83, 0.65, 0.45, 0.22, 0, -0.16, -0.33, -0.51, -0.69 };
        var amount = amounts[index];
        return amount == 0 ? color : Mix(color, amount > 0 ? "#FFFFFF" : "#000000", Math.Abs(amount));
    }

    private static string Mix(string first, string second, double amount)
    {
        var left = Rgb(first);
        var right = Rgb(second);
        static int MixChannel(int first, int second, double amount)
        {
            var left = first / 255.0;
            var right = second / 255.0;
            return Channel((left + (right - left) * amount) * 255);
        }
        return "#"
            + MixChannel(left.Red, right.Red, amount).ToString("X2", CultureInfo.InvariantCulture)
            + MixChannel(left.Green, right.Green, amount).ToString("X2", CultureInfo.InvariantCulture)
            + MixChannel(left.Blue, right.Blue, amount).ToString("X2", CultureInfo.InvariantCulture);
    }

    private static string ReadableInk(string color)
    {
        var againstBlack = Contrast(color, "#000000");
        var againstWhite = Contrast(color, "#FFFFFF");
        return againstBlack >= againstWhite ? "#000000" : "#FFFFFF";
    }

    private static double Contrast(string first, string second)
    {
        var one = Luminance(first);
        var two = Luminance(second);
        return (Math.Max(one, two) + 0.05) / (Math.Min(one, two) + 0.05);
    }

    private static double Luminance(string color)
    {
        var rgb = Rgb(color);
        static double Linear(int channel)
        {
            var value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(rgb.Red) + 0.7152 * Linear(rgb.Green) + 0.0722 * Linear(rgb.Blue);
    }

    private static (int Red, int Green, int Blue) Rgb(string color) => (
        int.Parse(color.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
        int.Parse(color.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
        int.Parse(color.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));

    private static int Channel(double value) =>
        Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);

    private static string Rgba(string color, double alpha)
    {
        var rgb = Rgb(color);
        return $"rgba({rgb.Red},{rgb.Green},{rgb.Blue},{Number(alpha)})";
    }

    private static double Round(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string Px(double value) => Number(value) + "px";
    private static string Number(double value) => value.ToString("0.################", CultureInfo.InvariantCulture);

    private static readonly HashSet<string> Harmonies =
    [
        "complementary",
        "analogous",
        "triadic",
        "split-complementary",
        "monochrome",
    ];

    private static readonly HashSet<string> PaintKeys =
    [
        "primary",
        "secondary",
        "accent",
        "lightSurface",
        "lightInk",
        "darkSurface",
        "darkInk",
    ];

    private sealed class BrandForgeKitReadException(BrandForgeKitProblem problem) : Exception
    {
        public BrandForgeKitProblem Problem { get; } = problem;
    }
}

public sealed record BrandForgeKitProblem(string Path, string Message);

public sealed class BrandForgeThemeColors
{
    public string Surface { get; set; } = "#000000";
    public string Ink { get; set; } = "#FFFFFF";
    public string Accent { get; set; } = "#000000";
    public string OnAccent { get; set; } = "#FFFFFF";

    public bool IsValid() =>
        BrandForgeKitValues.IsHex(Surface)
        && BrandForgeKitValues.IsHex(Ink)
        && BrandForgeKitValues.IsHex(Accent)
        && BrandForgeKitValues.IsHex(OnAccent);

    public void Uppercase()
    {
        Surface = Surface.ToUpperInvariant();
        Ink = Ink.ToUpperInvariant();
        Accent = Accent.ToUpperInvariant();
        OnAccent = OnAccent.ToUpperInvariant();
    }
}

public sealed class BrandForgeTypography
{
    public string Heading { get; set; } = "Manrope";
    public string Body { get; set; } = "DM Sans";
    public double Base { get; set; } = 16;
    public double Ratio { get; set; } = 1.2;
    public double BodyLeading { get; set; } = 1.5;
    public double HeadingLeading { get; set; } = 1.15;

    [JsonIgnore]
    public string HeadingFontFamily => FontStacks[Heading];

    [JsonIgnore]
    public string BodyFontFamily => FontStacks[Body];

    public bool IsValid() =>
        Heading is not null
        && Body is not null
        && FontStacks.ContainsKey(Heading)
        && FontStacks.ContainsKey(Body)
        && BrandForgeKitValues.InRange(Base, 12, 24)
        && BrandForgeKitValues.InRange(Ratio, 1.05, 1.5)
        && BrandForgeKitValues.InRange(BodyLeading, 1, 2)
        && BrandForgeKitValues.InRange(HeadingLeading, 1, 2);

    internal static readonly IReadOnlyDictionary<string, string> FontStacks =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Manrope"] = "\"Manrope\", sans-serif",
            ["DM Sans"] = "\"DM Sans\", sans-serif",
            ["Work Sans"] = "\"Work Sans\", sans-serif",
            ["Source Sans 3"] = "\"Source Sans 3\", sans-serif",
            ["Libre Baskerville"] = "\"Libre Baskerville\", serif",
            ["Bitter"] = "\"Bitter\", serif",
            ["Fraunces"] = "\"Fraunces\", serif",
            ["IBM Plex Mono"] = "\"IBM Plex Mono\", monospace",
        };
}

public sealed class BrandForgeSpacing
{
    public double Small { get; set; } = 8;
    public double Medium { get; set; } = 16;
    public double Large { get; set; } = 24;

    public bool IsValid() =>
        BrandForgeKitValues.InRange(Small, 0, 48)
        && BrandForgeKitValues.InRange(Medium, 0, 48)
        && BrandForgeKitValues.InRange(Large, 0, 48);
}

public sealed class BrandForgeRadius
{
    public double Control { get; set; } = 8;
    public double Panel { get; set; } = 16;

    public bool IsValid() =>
        BrandForgeKitValues.InRange(Control, 0, 48)
        && BrandForgeKitValues.InRange(Panel, 0, 48);
}

public sealed class BrandForgeShadow
{
    public double Offset { get; set; } = 4;
    public double Blur { get; set; } = 16;
    public double Opacity { get; set; } = 0.15;

    public bool IsValid() =>
        BrandForgeKitValues.InRange(Offset, 0, 40)
        && BrandForgeKitValues.InRange(Blur, 0, 80)
        && BrandForgeKitValues.InRange(Opacity, 0, 1);
}

internal static class BrandForgeKitValues
{
    public static bool InRange(double value, double minimum, double maximum) =>
        double.IsFinite(value) && value >= minimum && value <= maximum;

    public static bool IsHex(string? value) =>
        value is { Length: 7 }
        && value[0] == '#'
        && value.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEFabcdef".AsSpan()) < 0;
}

internal sealed class BrandForgeThemeColorOverrides
{
    public string? Surface { get; init; }
    public string? Ink { get; init; }
    public string? Accent { get; init; }
    public string? OnAccent { get; init; }
}
