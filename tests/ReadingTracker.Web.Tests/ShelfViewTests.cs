using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class ShelfViewTests
{
    private static LibraryEntry Entry(string title, string status = "Reading", string author = "Frank Herbert", string? isbn = null) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            status,
            "Pages",
            new DateTimeOffset(2026, 9, 1, 10, 0, 0, TimeSpan.Zero),
            null,
            null,
            300,
            new BookDetails(title, [author], isbn, null, 300),
            null,
            null);

    [Fact]
    public void A_tab_is_its_status_alone_and_all_is_every_status_in_shelf_order()
    {
        var dropped = Entry("Ulysses", "Dropped");
        var reading = Entry("Dune");
        var queued = Entry("Piranesi", "WantToRead");

        Assert.Equal([reading, queued, dropped], ShelfView.OnTab([dropped, reading, queued], null));
        Assert.Equal([queued], ShelfView.OnTab([dropped, reading, queued], "WantToRead"));
    }

    [Fact]
    public void A_search_finds_title_or_author_across_every_status_ignoring_case()
    {
        var dune = Entry("Dune");
        var other = Entry("Piranesi", "Finished", "Susanna Clarke");

        Assert.Equal([dune], ShelfView.Matching([dune, other], "dUNE"));
        Assert.Equal([other], ShelfView.Matching([dune, other], "clarke"));
    }

    [Fact]
    public void A_search_finds_an_isbn_typed_with_or_without_hyphens()
    {
        var dune = Entry("Dune", isbn: "978-0-441-17271-9");

        Assert.Equal([dune], ShelfView.Matching([dune], "9780441172719"));
        Assert.Equal([dune], ShelfView.Matching([dune], "978-0441"));
    }

    [Fact]
    public void No_shelf_shows_nothing()
    {
        Assert.Empty(ShelfView.OnTab(null, null));
        Assert.Empty(ShelfView.Matching(null, "dune"));
    }

    [Fact]
    public void The_large_card_is_the_first_book_in_hand_and_none_in_a_search()
    {
        var first = Entry("Dune");
        var inOrder = ShelfView.OnTab([Entry("Piranesi", "WantToRead"), first, Entry("Emma")], null);

        Assert.Equal(first, ShelfView.Large(inOrder, searching: false));
        Assert.Null(ShelfView.Large(inOrder, searching: true));
        Assert.Null(ShelfView.Large(ShelfView.OnTab(inOrder, "WantToRead"), searching: false));
    }

    [Fact]
    public void A_tab_counts_what_is_under_it()
    {
        LibraryEntry[] shelf = [Entry("Dune"), Entry("Emma"), Entry("Piranesi", "WantToRead")];

        Assert.Equal(3, ShelfView.CountOn(shelf, null));
        Assert.Equal(2, ShelfView.CountOn(shelf, "Reading"));
        Assert.Equal(0, ShelfView.CountOn(shelf, "Dropped"));
        Assert.Equal(0, ShelfView.CountOn(null, null));
    }
}
