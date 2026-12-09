using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>Which covers the shelf fetches ahead of the reader, so every tab's jackets are ready.</summary>
public class ShelfCoversTests
{
    private static LibraryEntry Entry(string status, string? cover, string title = "A Book") =>
        new(Guid.NewGuid(), Guid.NewGuid(), status, "Pages", DateTimeOffset.UnixEpoch, null, null, null,
            new BookDetails(title, ["A. Writer"], null, cover, null), null, null);

    [Fact]
    public void Takes_every_tabs_covers_in_shelf_order()
    {
        var shelf = new[]
        {
            Entry("Finished", "https://covers.test/finished.jpg"),
            Entry("WantToRead", "https://covers.test/wanted.jpg"),
            Entry("Reading", "https://covers.test/reading.jpg"),
            Entry("Dropped", "https://covers.test/dropped.jpg"),
        };

        Assert.Equal(
            ["https://covers.test/reading.jpg", "https://covers.test/wanted.jpg", "https://covers.test/finished.jpg", "https://covers.test/dropped.jpg"],
            ShelfCovers.Of(shelf));
    }

    [Fact]
    public void Skips_a_book_with_no_cover_and_one_whose_details_are_missing()
    {
        var unreachable = Entry("Reading", null) with { Book = null };

        Assert.Equal(
            ["https://covers.test/one.jpg"],
            ShelfCovers.Of([Entry("Reading", null), Entry("Reading", "  "), unreachable, Entry("WantToRead", "https://covers.test/one.jpg")]));
    }

    [Fact]
    public void Asks_for_a_cover_two_books_share_once()
    {
        Assert.Equal(
            ["https://covers.test/shared.jpg"],
            ShelfCovers.Of([Entry("Reading", "https://covers.test/shared.jpg"), Entry("WantToRead", "https://covers.test/shared.jpg")]));
    }

    [Fact]
    public void An_empty_shelf_has_nothing_to_fetch()
    {
        Assert.Empty(ShelfCovers.Of([]));
    }
}
