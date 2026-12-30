namespace ReadingTracker.Web.Services;

/// <summary>
/// What the shelf shows of itself: the books under a status tab, or the books a search on the
/// shelf finds. Worked out where the cards are read, from the whole shelf already in hand, so a
/// tab chosen or a key typed is instant and fetches nothing.
/// </summary>
public static class ShelfView
{
    /// <summary>
    /// The books under a status tab (null for All), in shelf order: the whole shelf grouped by
    /// status, Reading at the top and Dropped at the bottom, a tab one of those groups on its own.
    /// </summary>
    public static IReadOnlyList<LibraryEntry> OnTab(IReadOnlyList<LibraryEntry>? shelf, string? status) =>
        shelf is null ? [] : ShelfOrder.ByStatus(status is null ? shelf : [.. shelf.Where(entry => entry.Status == status)]);

    /// <summary>How many books are under a status tab (null for All).</summary>
    public static int CountOn(IReadOnlyList<LibraryEntry>? shelf, string? status) =>
        shelf?.Count(entry => status is null || entry.Status == status) ?? 0;

    /// <summary>
    /// The one book a wide shelf shows large: the first in hand, in shelf order. None while
    /// searching, where every book found stands the same.
    /// </summary>
    public static LibraryEntry? Large(IReadOnlyList<LibraryEntry> inOrder, bool searching) =>
        searching ? null : inOrder.FirstOrDefault(entry => entry.Status == "Reading");

    /// <summary>
    /// Every book whose title, author or ISBN contains <paramref name="query"/> (trimmed, not
    /// empty), across every status.
    /// </summary>
    public static IReadOnlyList<LibraryEntry> Matching(IReadOnlyList<LibraryEntry>? shelf, string query) =>
        shelf is null ? [] : [.. shelf.Where(entry => Matches(entry, query))];

    private static bool Matches(LibraryEntry entry, string query)
    {
        if (entry.Book is not { } book)
        {
            return false;
        }

        if (book.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
            || book.Authors.Any(author => author.Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        // An ISBN typed with or without its hyphens should still find the book it belongs to.
        var bare = query.Replace("-", "").Replace(" ", "");

        return bare.Length > 0
            && book.Isbn is { } isbn
            && isbn.Replace("-", "").Contains(bare, StringComparison.OrdinalIgnoreCase);
    }
}
