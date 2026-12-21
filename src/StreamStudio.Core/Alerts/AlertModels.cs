using System.Globalization;
using System.Text;
using StreamStudio.Core.Platforms;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Alerts;

/// <summary>
/// Something that happened on her channel, as Twitch said it. Names and messages come from strangers: they're cleaned by
/// <see cref="AlertText.Clean"/> before they're shown, and never logged.
/// </summary>
/// <param name="Name">Who did it (their display name), "Anonymous", or empty for a hype train.</param>
public sealed record AlertEvent(AlertKind Kind, string Name)
{
    /// <summary>Bits, raid viewers, gifted subs, resub months, the hype train's level, or a donation's whole amount.</summary>
    public long Amount { get; init; }

    /// <summary>How {amount} reads when it isn't just the number (a donation: "5.00 USD").</summary>
    public string? AmountText { get; init; }

    /// <summary>The sub's tier: "1", "2" or "3".</summary>
    public string? Tier { get; init; }

    /// <summary>The viewer's own words: a cheer's or resub's message, or what a reward asked them to type.</summary>
    public string? Message { get; init; }

    /// <summary>The channel point reward's title.</summary>
    public string? Reward { get; init; }

    /// <summary>Twitch's stable ID for the custom reward, when supplied.</summary>
    public string? RewardId { get; init; }

    /// <summary>Twitch's ID for this redemption, when supplied.</summary>
    public string? RedemptionId { get; init; }

    /// <summary>The charity's name.</summary>
    public string? Charity { get; init; }

    /// <summary>A test alert she sent herself: it plays even while alerts or this kind are off.</summary>
    public bool Test { get; init; }

    public override string ToString() => $"{Kind} alert";
}

/// <summary>One alert as the overlay shows it: everything filled in and checked, so the page only draws it.</summary>
/// <param name="Id">Unique per showing; the overlay plays its sound under this id too.</param>
/// <param name="Text">The popup's words, filled in.</param>
/// <param name="Message">The viewer's own words under them, or null.</param>
/// <param name="Volume">0..1, already multiplied by the master volume.</param>
public sealed record AlertShow(
    string Id,
    AlertKind Kind,
    bool ShowPopup,
    string Text,
    string? Message,
    string? ImageMediaId,
    MediaKind ImageKind,
    string? SoundMediaId,
    double Volume,
    LayoutBox Box,
    TimeSpan Duration,
    bool Test)
{
    public SoundTrim? Trim { get; init; }

    public override string ToString() => $"{Kind} alert {Id}";
}

/// <summary>The words on an alert's popup.</summary>
public static class AlertText
{
    /// <summary>The longest words she can type for a popup.</summary>
    public const int MaxTemplateLength = 150;

    /// <summary>The longest name shown (Twitch's display names are shorter; this is a guard).</summary>
    public const int MaxNameLength = 40;

    /// <summary>The longest of a viewer's own words shown under the popup's words.</summary>
    public const int MaxMessageLength = 200;

    /// <summary>The longest popup line once it's filled in.</summary>
    public const int MaxShownLength = 220;

    private static readonly string[] Plurals = [" subs", " bits", " viewers", " months", " gifts"];

    /// <summary>
    /// Text from a stranger (a name, a message, a reward's title) as one plain line: line breaks and tabs become spaces,
    /// other control and formatting characters that can hide or reorder text are dropped, runs of spaces become one, and
    /// it's cut at <paramref name="max"/> characters with "…".
    /// </summary>
    public static string Clean(string? text, int max)
    {
        var line = TitleText.Clean(text);
        if (line.Length == 0) return string.Empty;
        var builder = new StringBuilder(line.Length);
        var lastWasSpace = false;
        foreach (var c in line)
        {
            if (IsHiding(c)) continue;
            var space = char.IsWhiteSpace(c);
            if (space && lastWasSpace) continue;
            builder.Append(space ? ' ' : c);
            lastWasSpace = space;
        }

        var clean = builder.ToString().Trim();
        if (clean.Length <= max) return clean;
        var cut = max - 1;
        if (cut > 0 && char.IsHighSurrogate(clean[cut - 1])) cut--;
        return clean[..Math.Max(0, cut)].TrimEnd() + "…";
    }

    /// <summary>
    /// Her words with the event's details filled in. Each {word} is replaced once, from her words only: a name that
    /// itself looks like "{amount}" stays as it is. "1 subs" (and bits, viewers, months, gifts) reads as "1 sub".
    /// Unknown {words} stay as she typed them.
    /// </summary>
    public static string Fill(string? template, AlertEvent alert)
    {
        ArgumentNullException.ThrowIfNull(alert);
        var text = string.IsNullOrWhiteSpace(template) ? AlertCatalog.Of(alert.Kind).DefaultText : template;
        var builder = new StringBuilder(text.Length + 32);
        var i = 0;
        while (i < text.Length)
        {
            var open = text.IndexOf('{', i);
            if (open < 0)
            {
                builder.Append(text, i, text.Length - i);
                break;
            }

            builder.Append(text, i, open - i);
            var close = text.IndexOf('}', open + 1);
            if (close < 0)
            {
                builder.Append(text, open, text.Length - open);
                break;
            }

            var word = text[(open + 1)..close].Trim().ToLowerInvariant();
            var value = Value(word, alert);
            if (value is null)
            {
                builder.Append(text, open, close - open + 1);
                i = close + 1;
                continue;
            }

            builder.Append(value);
            i = close + 1;
            if (word is "amount" or "months" or "level" && alert.Amount == 1 && alert.AmountText is null)
            {
                foreach (var plural in Plurals)
                {
                    if (string.CompareOrdinal(text, i, plural, 0, plural.Length) == 0 && (i + plural.Length == text.Length || !char.IsLetter(text[i + plural.Length])))
                    {
                        builder.Append(plural, 0, plural.Length - 1);
                        i += plural.Length;
                        break;
                    }
                }
            }
        }

        return Clean(builder.ToString(), MaxShownLength);
    }

    /// <summary>A tier as words: "1", "2" or "3" from Twitch's "1000", "2000" or "3000".</summary>
    public static string? Tier(string? twitchTier) => twitchTier switch
    {
        "1000" => "1",
        "2000" => "2",
        "3000" => "3",
        _ => null,
    };

    /// <summary>A money amount as words: the value shifted by its decimal places, then the currency ("5.00 USD").</summary>
    public static string Money(long value, int decimalPlaces, string? currency)
    {
        var places = Math.Clamp(decimalPlaces, 0, 6);
        var amount = (decimal)value / (decimal)Math.Pow(10, places);
        var number = amount.ToString("N" + places.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        var code = Clean(currency, 3).ToUpperInvariant();
        return code.Length == 3 && code.All(char.IsAsciiLetterUpper) ? number + " " + code : number;
    }

    private static string? Value(string word, AlertEvent alert) => word switch
    {
        "name" => Clean(alert.Name, MaxNameLength) is { Length: > 0 } name ? name : "Someone",
        "amount" or "months" or "level" => alert.AmountText ?? alert.Amount.ToString("N0", CultureInfo.InvariantCulture),
        "tier" => alert.Tier ?? "1",
        "reward" => Clean(alert.Reward, 60) is { Length: > 0 } reward ? reward : "a reward",
        "charity" => Clean(alert.Charity, 60) is { Length: > 0 } charity ? charity : "charity",
        _ => null,
    };

    // Characters that can hide text or flip its direction on stream (zero-width spaces, bidi controls) are dropped. Joiners
    // stay: emoji and some scripts need them.
    private static bool IsHiding(char c) => c is '\u200B' or '\u2060' or '\uFEFF'
        || c is >= '\u202A' and <= '\u202E'
        || c is >= '\u2066' and <= '\u2069'
        || c is '\u200E' or '\u200F' or '\u061C';
}
