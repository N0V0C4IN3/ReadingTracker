using System.Security.Claims;
using System.Text.Json.Serialization;

namespace ReadingTracker.Web.Services;

/// <summary>
/// The address a shared book is sent as: its public page (ADR-0019), carrying the code of the
/// recommendation that names who sent it (ADR-0020). Only the code: the name stays with Library,
/// so editing the address cannot make it say someone else recommends the book.
/// </summary>
public static class ShareLinks
{
    /// <summary>The query parameter the code travels in.</summary>
    public const string Parameter = "from";

    /// <param name="baseUri">The app's own address, as NavigationManager.BaseUri gives it.</param>
    public static string For(string baseUri, Guid bookId, string code) =>
        $"{baseUri.TrimEnd('/')}/books/{bookId}?{Parameter}={Uri.EscapeDataString(code)}";

    /// <summary>The longest name Library keeps (Recommendation.LongestName).</summary>
    public const int LongestName = 40;

    /// <summary>
    /// The name Share starts from: the reader's first name as their sign-in gives it, or else the
    /// first word of their full name; empty when it gives neither. Theirs to change or clear.
    /// </summary>
    public static string NameFrom(ClaimsPrincipal user)
    {
        var name = user.FindFirst("given_name")?.Value is { } given && !string.IsNullOrWhiteSpace(given)
            ? given.Trim()
            : user.FindFirst("name")?.Value?.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";

        if (name.Length <= LongestName)
        {
            return name;
        }

        // Whole characters while they fit: an emoji is two halves in a string, and half of one is
        // not a name.
        var kept = new System.Text.StringBuilder();

        foreach (var character in name.EnumerateRunes())
        {
            if (kept.Length + character.Utf16SequenceLength > LongestName)
            {
                break;
            }

            kept.Append(character.ToString());
        }

        return kept.ToString().TrimEnd();
    }

    /// <summary>What the panel says once the link is out, by what js/share.js could do with it.</summary>
    public static string Said(LinkSent sent) => sent switch
    {
        { Shared: ShareOutcome.Shared, Copied: ShareOutcome.Copied } => "Shared, and copied too.",
        { Shared: ShareOutcome.Shared } => "Shared.",
        { Copied: ShareOutcome.Copied } => "Link copied. Paste it anywhere.",
        { Copied: ShareOutcome.Failed } => "Your browser would not copy it. Select the link and copy it yourself.",
        _ => "The link is ready. Copy it below.",
    };
}

/// <summary>What js/share.js says it did with a link, the same words on both sides.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ShareOutcome>))]
public enum ShareOutcome
{
    /// <summary>On the clipboard.</summary>
    Copied,

    /// <summary>Sent through the phone's share menu.</summary>
    Shared,

    /// <summary>The share menu was opened and closed again.</summary>
    Cancelled,

    /// <summary>The browser would not, so long after the tap: a tap on a button of the panel's own will.</summary>
    Blocked,

    /// <summary>No clipboard at all: the link is there to be selected by hand.</summary>
    Failed,
}

/// <summary>
/// A link sent on: copied or not, always tried first since it spends nothing of the tap; then
/// shared, where there is a share menu, or null where there is none.
/// </summary>
public sealed record LinkSent(ShareOutcome Copied, ShareOutcome? Shared);
