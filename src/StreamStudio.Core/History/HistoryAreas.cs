using StreamStudio.Core.Studio;

namespace StreamStudio.Core.History;

/// <summary>
/// Every place a change can be recorded from. Each one needs a plain name in HistoryWords.AreaName
/// (a test checks), so the Recent changes list can say where a change was made.
/// </summary>
public static class HistoryAreas
{
    public const string Soundboards = StudioAreas.Soundboards;
    public const string Stickers = StudioAreas.Stickers;
    public const string Goals = StudioAreas.Goals;
    public const string Timers = StudioAreas.Timers;
    public const string Texts = StudioAreas.Texts;
    public const string Socials = StudioAreas.Socials;
    public const string Screens = StudioAreas.Screens;
    public const string Chat = StudioAreas.Chat;
    public const string Alerts = StudioAreas.Alerts;
    public const string Branding = "branding";
    public const string Settings = "settings";
    public const string Layout = "layout";
    public const string Layouts = "layouts";
    public const string Scenes = "scenes";
    public const string Sources = "sources";
    public const string Looks = "looks";
    public const string Clips = "clips";
    public const string Recordings = "recordings";
    public const string Shallot = "shallot";
    public const string Destinations = "destinations";
    public const string Audio = "audio";
    public const string Rewards = "rewards";

    /// <summary>Every area above, found by reflection so a new one can't be forgotten.</summary>
    public static IReadOnlyList<string> All { get; } =
        [.. typeof(HistoryAreas).GetFields().Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()!)];
}
