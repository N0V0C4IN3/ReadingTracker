using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class ShelfMemoryTests
{
    private static LibraryEntry Entry(string title = "Dune", string status = "Reading", decimal? pages = 40) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            status,
            "Pages",
            new DateTimeOffset(2026, 9, 1, 10, 0, 0, TimeSpan.Zero),
            null,
            null,
            300,
            new BookDetails(title, ["Frank Herbert"], null, "https://covers.example/dune.jpg", 300),
            pages is null ? null : LibrarySays.Pages(pages.Value, 13),
            null);

    /// <summary>The same entry as Library would send it again: equal in every field, but a new object.</summary>
    private static LibraryEntry Again(LibraryEntry entry) =>
        entry with { Book = entry.Book! with { Authors = [.. entry.Book.Authors] } };

    [Fact]
    public void Nothing_is_kept_until_a_shelf_is_listed()
    {
        Assert.Null(new ShelfMemory().ShelfOf("kirill"));
    }

    [Fact]
    public void A_listed_shelf_is_kept_for_the_reader_whose_it_is()
    {
        var memory = new ShelfMemory();
        var shelf = new[] { Entry() };

        memory.Keep("kirill", shelf);

        Assert.Same(shelf, memory.ShelfOf("kirill"));
    }

    [Fact]
    public void Another_reader_never_gets_the_kept_shelf()
    {
        var memory = new ShelfMemory();
        memory.Keep("kirill", [Entry()]);

        Assert.Null(memory.ShelfOf("someone-else"));
    }

    [Fact]
    public void An_empty_shelf_is_kept_as_empty_not_as_nothing()
    {
        var memory = new ShelfMemory();
        memory.Keep("kirill", []);

        Assert.Empty(memory.ShelfOf("kirill")!);
    }

    [Fact]
    public void A_shelf_that_could_not_be_listed_keeps_nothing()
    {
        var memory = new ShelfMemory();
        memory.Keep("kirill", [Entry()]);

        memory.Keep("kirill", null);

        Assert.Null(memory.ShelfOf("kirill"));
    }

    [Fact]
    public void Forgetting_the_shelf_lets_the_kept_one_go()
    {
        var memory = new ShelfMemory();
        memory.Keep("kirill", [Entry()]);

        memory.Forget();

        Assert.Null(memory.ShelfOf("kirill"));
    }

    [Fact]
    public void A_change_made_on_a_books_page_is_on_the_kept_shelf()
    {
        var memory = new ShelfMemory();
        var dune = Entry();
        var other = Entry("Piranesi");
        memory.Keep("kirill", [dune, other]);

        var finished = dune with { Status = "Finished" };
        memory.Update(finished);

        Assert.Equal([finished, other], memory.ShelfOf("kirill")!);
        Assert.Same(finished, memory.Recall(dune.Id));
    }

    [Fact]
    public void A_book_taken_off_on_its_page_is_off_the_kept_shelf()
    {
        var memory = new ShelfMemory();
        var dune = Entry();
        var other = Entry("Piranesi");
        memory.Keep("kirill", [dune, other]);

        memory.Drop(dune.Id);

        Assert.Equal([other], memory.ShelfOf("kirill")!);
    }

    [Fact]
    public void Updating_a_book_the_kept_shelf_does_not_have_adds_nothing()
    {
        var memory = new ShelfMemory();
        var dune = Entry();
        memory.Keep("kirill", [dune]);

        memory.Update(Entry("Piranesi"));

        Assert.Equal([dune], memory.ShelfOf("kirill")!);
    }

    [Fact]
    public void Brought_up_to_date_an_unchanged_entry_keeps_the_card_it_was_drawn_from()
    {
        var dune = Entry();
        var other = Entry("Piranesi");

        var merged = ShelfMemory.Freshen([dune, other], [Again(dune), Again(other)]);

        Assert.Same(dune, merged[0]);
        Assert.Same(other, merged[1]);
    }

    [Fact]
    public void Brought_up_to_date_a_changed_entry_is_the_new_one()
    {
        var dune = Entry();
        var read = dune with { Progress = LibrarySays.Pages(80, 27) };

        var merged = ShelfMemory.Freshen([dune], [read]);

        Assert.Same(read, merged[0]);
    }

    [Fact]
    public void Brought_up_to_date_an_entry_whose_authors_changed_is_the_new_one()
    {
        var dune = Entry();
        var credited = dune with { Book = dune.Book! with { Authors = ["Frank Herbert", "Brian Herbert"] } };

        Assert.Same(credited, ShelfMemory.Freshen([dune], [credited])[0]);
    }

    [Fact]
    public void Brought_up_to_date_the_shelf_is_what_library_says_added_and_removed_included()
    {
        var dune = Entry();
        var gone = Entry("Piranesi");
        var added = Entry("Middlemarch");

        var merged = ShelfMemory.Freshen([dune, gone], [Again(dune), added]);

        Assert.Equal([dune, added], merged);
    }
}
