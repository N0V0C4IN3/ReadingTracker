namespace ReadingTracker.Web.Services;

/// <summary>
/// The covers the shelf fetches ahead of the reader (Components/CoverWarmer.razor). Every tab is
/// already in hand, but a jacket is only fetched once its card is first drawn, so the first visit
/// to a tab waited on a cold fetch from the cover's provider for every card: up to two and a half
/// seconds for one behind Open Library's redirects.
/// </summary>
public static class ShelfCovers
{
    /// <summary>
    /// Every cover on the shelf, once each, in the shelf's own order: the Reading tab's first,
    /// then Want to read and down, so the tabs a reader is likeliest to open are ready soonest.
    /// </summary>
    public static IReadOnlyList<string> Of(IReadOnlyList<LibraryEntry> shelf) =>
        [.. ShelfOrder.ByStatus(shelf)
            .Select(entry => entry.Book?.CoverUrl)
            .OfType<string>()
            .Where(cover => !string.IsNullOrWhiteSpace(cover))
            .Distinct()];
}
