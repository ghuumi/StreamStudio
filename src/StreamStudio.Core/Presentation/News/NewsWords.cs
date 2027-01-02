using StreamStudio.Core.Branding;
using StreamStudio.Core.Shallot;

namespace StreamStudio.Core.Presentation.News;

/// <summary>
/// The News page's words (ShallotStudio in code). The help is plain. The Glomerulus lines are her show's own parody
/// branding, and stay about kidneys, filtering and a very insistent TRUTH.
/// </summary>
public static class NewsWords
{
    /// <summary>The workspace name in the sidebar, window titles and the Recent changes list.</summary>
    public const string PageName = "News";

    public const string PageDescription = "Write private scripts, build named editions, cue live or recorded segments, then refine each take in ReelForge.";

    public const string Workspace = "News workspace";

    public const string ThemeLabel = "Theme";

    public const string ThemeHelp = "Changes this page now, and the network bug, lower third and ticker the next time you take them.";

    public const string GraphicsDeskNote = "Edit your on-screen graphics here. Changes, including the theme, wait for Take.";

    public const string PrivateNote = "Graphics, the theme and scene names stay private until you press Take. In record mode, take after recording starts so the transition lands in the recording.";

    public const string SloganLabel = "Slogan, after the label";

    public const string LiveDesk = "News switches scenes and takes graphics. Start or stop the platforms from Go Live.";

    public const string PrompterDidNotStart = "The teleprompter could not start. Close and reopen News, then try again.";

    public const string TransitionInKit = "News offers the video engine's own transition choices.";

    public static string ThemeName(string? themeId, BrandForgeKit? brand = null) => themeId switch
    {
        ShallotThemes.ClassicId => "Classic newsroom",
        ShallotThemes.BrandForgeId => brand is null ? "BrandForge kit" : brand.Name,
        _ => "The Glomerulus",
    };

    /// <summary>The stamp on The Glomerulus's rundown.</summary>
    public const string GlomerulusStamp = "100% FILTERED";

    /// <summary>The line under The Glomerulus's letterhead.</summary>
    public const string GlomerulusMotto = "180 litres of news filtered daily. Nonsense let through: NONE.";
}
