using System.Buffers.Text;
using System.Text;
using System.Security.Cryptography;

namespace ReadingTracker.Library.Entries;

/// <summary>
/// A Reader recommending one of their books to whoever they send its link to: the public page of
/// the Book, saying "<see cref="Name"/> recommends this book" (ADR-0020). The name is kept here,
/// under a code nobody can guess, rather than written into the link, so a link cannot be edited to
/// say somebody else recommends a book.
///
/// It belongs to the LibraryEntry it was shared from, and goes when the entry goes or the Reader
/// stops it; a link to one that has gone shows the Book with no name. Nothing else of the Reader
/// is ever read out of it.
/// </summary>
public sealed class Recommendation
{
    /// <summary>The longest name shown: a first name, or a full one, and not a message.</summary>
    public const int LongestName = 40;

    public Guid Id { get; init; }

    /// <summary>What the link carries: 16 random bytes as 22 characters of base64url.</summary>
    public required string Code { get; init; }

    public Guid LibraryEntryId { get; init; }

    /// <summary>
    /// The Book it recommends, as it was when shared: the link names this Book, and keeps naming it
    /// if the Reader later moves their entry to another edition.
    /// </summary>
    public Guid BookId { get; init; }

    /// <summary>The name the page shows, as the Reader typed it; null shares the Book with no name.</summary>
    public string? Name { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>The marks that set which way the text after them runs, and the byte order mark.</summary>
    private static bool TurnsTextAround(Rune r) =>
        r.Value is 0x061C or 0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069) or 0xFEFF;

    public static string NewCode() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));

    /// <summary>Whether <paramref name="code"/> could be one: anything else is not looked up.</summary>
    public static bool IsShapedLike(string? code) =>
        code is { Length: 22 } && code.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    /// <summary>
    /// The name as it will be shown: trimmed, null when blank, with no control characters and no
    /// direction marks, such as a right-to-left override that would turn the words after it
    /// around; or false when it is longer than <see cref="LongestName"/>. Other invisible
    /// characters stay: a zero-width non-joiner is how Persian is spelled, and a zero-width joiner
    /// is what holds an emoji family together.
    /// </summary>
    public static bool TryTidyName(string? name, out string? tidy)
    {
        tidy = name is null
            ? null
            : string.Concat(name.EnumerateRunes().Where(r => !Rune.IsControl(r) && !TurnsTextAround(r))).Trim();

        if (string.IsNullOrEmpty(tidy))
        {
            tidy = null;
            return true;
        }

        return tidy.Length <= LongestName;
    }
}
