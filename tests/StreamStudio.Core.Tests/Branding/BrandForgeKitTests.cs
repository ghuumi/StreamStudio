using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using StreamStudio.Core.Branding;
using StreamStudio.Core.Shallot;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Tests.Branding;

public sealed class BrandForgeKitTests
{
    [Fact]
    public void ReadsBrandForgeV1AndResolvesTheSameLightAndDarkRoles()
    {
        Assert.True(BrandForgeKit.TryRead(Kit(), out var kit, out var problem), Problem(problem));
        Assert.NotNull(kit);

        Assert.Equal("Copper & Coast", kit.Name);
        Assert.Equal("#914529", kit.Primary);
        Assert.Equal("#299145", kit.Secondary);
        Assert.Equal("#294591", kit.PaletteAccent);
        Assert.Equal("#FBF8F6", kit.Light.Surface);
        Assert.Equal("#000000", kit.Light.Ink);
        Assert.Equal("#914529", kit.Light.Accent);
        Assert.Equal("#FFFFFF", kit.Light.OnAccent);
        Assert.Equal("#190C07", kit.Dark.Surface);
        Assert.Equal("#FFFFFF", kit.Dark.Ink);
        Assert.Equal("#B98876", kit.Dark.Accent);
        Assert.Equal("#000000", kit.Dark.OnAccent);
        Assert.Contains("--bf-color-dark-accent: #B98876", kit.CssVariables());
        Assert.Contains("--bf-typography-family-heading: \"Manrope\", sans-serif", kit.CssVariables());
        Assert.Contains("--bf-shadow-raised: 0 4px 16px rgb(0 0 0 / 0.15)", kit.CssVariables());
    }

    [Fact]
    public void KeepsExplicitRoleOverridesAndUppercasesThem()
    {
        var node = KitNode();
        node["colors"]!["light"]!["accent"] = "#123456";
        node["colors"]!["dark"]!["ink"] = "#fedcba";

        Assert.True(
            BrandForgeKit.TryRead(
                JsonSerializer.SerializeToUtf8Bytes(node),
                out var kit,
                out var problem),
            Problem(problem));
        Assert.NotNull(kit);
        Assert.Equal("#123456", kit.Light.Accent);
        Assert.Equal("#FEDCBA", kit.Dark.Ink);
    }

    [Theory]
    [InlineData("version", "2")]
    [InlineData("base", "#fff")]
    [InlineData("heading", "Comic Sans")]
    [InlineData("spacing", "49")]
    public void RejectsMalformedOrUnsupportedKitFiles(string field, string value)
    {
        var node = KitNode();
        switch (field)
        {
            case "version":
                node["version"] = int.Parse(value);
                break;
            case "base":
                node["base"] = value;
                break;
            case "heading":
                node["typography"]!["heading"] = value;
                break;
            case "spacing":
                node["spacing"]!["medium"] = int.Parse(value);
                break;
        }

        Assert.False(BrandForgeKit.TryRead(JsonSerializer.SerializeToUtf8Bytes(node), out var kit, out var problem));
        Assert.Null(kit);
        Assert.NotNull(problem);
    }

    [Fact]
    public void RejectsLargeFilesBeforeReadingCssOrPaths()
    {
        var oversized = new byte[BrandForgeKit.MaxJsonBytes + 1];

        Assert.False(BrandForgeKit.TryRead(oversized, out _, out var problem));
        Assert.Equal("That BrandForge kit is too large.", problem?.Message);
    }

    [Fact]
    public void AppliesPaletteAndTypeWithoutChangingGraphicCopySizesOrLayout()
    {
        var kit = ReadKit();
        var box = new LayoutBox { X = 42, Y = 84, Width = 560, Height = 90 };
        var studio = new StudioState
        {
            Texts =
            [
                new()
                {
                    Text = "Keep these words",
                    Kind = TextKind.LowerThird,
                    Box = box,
                    Style = new TextStyle { FontSize = 51, Align = "left" },
                },
            ],
            Timers = [new() { Label = "Countdown", Style = new TextStyle { FontSize = 76 } }],
            Goals = [new() { Title = "Followers", Color = "#00FF00" }],
            Screens = [new() { Title = "Starting soon", Background = new ScreenBackground() }],
        };

        kit.ApplyTo(studio);

        var text = Assert.Single(studio.Texts);
        Assert.Same(box, text.Box);
        Assert.Equal("Keep these words", text.Text);
        Assert.Equal(51, text.Style.FontSize);
        Assert.Equal("left", text.Style.Align);
        Assert.Equal("\"Manrope\", sans-serif", text.Style.FontFamily);
        Assert.Equal("#000000", text.Style.Color);
        Assert.Equal("rgba(185,136,118,0.96)", text.Style.Background);
        Assert.Equal(76, Assert.Single(studio.Timers).Style.FontSize);
        Assert.Equal("#B98876", Assert.Single(studio.Goals).Color);
        Assert.Equal("#190C07", Assert.Single(studio.Screens).Background.Color1);
        Assert.Equal("#B98876", Assert.Single(studio.Screens).Background.Color2);
        Assert.Equal("\"DM Sans\", sans-serif", studio.Chat.FontFamily);
        Assert.NotSame(kit, studio.Brand);
        Assert.Equal(kit.Name, studio.Brand!.Name);
    }

    [Fact]
    public void NormalizationDropsTamperedKitData()
    {
        var kit = ReadKit();
        kit.Light.Surface = "url(javascript:bad)";

        Assert.Null(BrandForgeKit.Normalize(kit));
        Assert.Null(StudioService.Normalize(new StudioState { Brand = kit }).Brand);

        kit = ReadKit();
        kit.Typography.Heading = null!;
        Assert.Null(BrandForgeKit.Normalize(kit));
    }

    [Fact]
    public void BrandForgeCanThemeNewsGraphicsAndPreviewUsesTheSameKit()
    {
        var kit = ReadKit();
        var studio = StudioState.CreateDefault();
        studio.Brand = kit;
        var news = new ShallotState
        {
            Graphics = new ShallotGraphics
            {
                Theme = ShallotThemes.BrandForgeId,
                UseNetworkBug = true,
                UseLowerThird = true,
                UseTicker = true,
            },
        };
        var story = new ShallotRundownItem { Presenter = "Anchor", Role = "Presenter" };

        var preview = ShallotBroadcast.Preview(studio, news, story, DateTimeOffset.UtcNow);

        Assert.All(preview.Texts, text => Assert.Equal("\"Manrope\", sans-serif", text.Style.FontFamily));
        Assert.Contains(preview.Texts, text => text.Style.Background == "rgba(185,136,118,0.98)");
        Assert.Equal(ShallotThemes.BrandForgeId, ShallotService.Normalize(news).Graphics.Theme);
    }

    private static BrandForgeKit ReadKit()
    {
        Assert.True(BrandForgeKit.TryRead(Kit(), out var kit, out var problem), Problem(problem));
        return Assert.IsType<BrandForgeKit>(kit);
    }

    private static byte[] Kit() => Encoding.UTF8.GetBytes(KitNode().ToJsonString());

    private static JsonObject KitNode() => new()
    {
        ["version"] = 1,
        ["id"] = "copper-coast",
        ["name"] = "Copper & Coast",
        ["base"] = "#914529",
        ["harmony"] = "triadic",
        ["swatches"] = new JsonArray
        {
            new JsonObject { ["hex"] = "#914529", ["locked"] = false },
            new JsonObject { ["hex"] = "#299145", ["locked"] = false },
            new JsonObject { ["hex"] = "#294591", ["locked"] = false },
        },
        ["colors"] = new JsonObject
        {
            ["light"] = new JsonObject(),
            ["dark"] = new JsonObject(),
        },
        ["typography"] = new JsonObject
        {
            ["heading"] = "Manrope",
            ["body"] = "DM Sans",
            ["base"] = 16,
            ["ratio"] = 1.2,
            ["bodyLeading"] = 1.5,
            ["headingLeading"] = 1.15,
        },
        ["spacing"] = new JsonObject { ["small"] = 8, ["medium"] = 16, ["large"] = 24 },
        ["radius"] = new JsonObject { ["control"] = 8, ["panel"] = 16 },
        ["shadow"] = new JsonObject { ["offset"] = 4, ["blur"] = 16, ["opacity"] = 0.15 },
        ["guidance"] = new JsonObject { ["use"] = "Use the kit.", ["avoid"] = "Do not overuse it." },
        ["icon"] = new JsonObject
        {
            ["source"] = "monogram",
            ["monogram"] = "",
            ["logo"] = null,
            ["tint"] = false,
            ["background"] = "primary",
            ["foreground"] = "auto",
            ["scale"] = 0.5,
            ["splash"] = new JsonObject
            {
                ["light"] = "lightSurface",
                ["dark"] = "darkSurface",
            },
        },
    };

    private static string Problem(BrandForgeKitProblem? problem) =>
        problem is null ? "expected a valid kit" : $"{problem.Path}: {problem.Message}";
}
