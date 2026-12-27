using System.Text.Json;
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
            new BookDetails(title, ["Frank Herbert"], null, "https://covers.example/dune.jpg", 300, ["Fiction / Science Fiction"]),
            pages is null ? null : LibrarySays.Pages(pages.Value, 13),
            null);

    /// <summary>
    /// The same entry as Library would send it again: equal in every field, but a new object, and new
    /// lists in it. Written out and read back, as an answer is, so a field added later is new here too.
    /// </summary>
    private static LibraryEntry Again(LibraryEntry entry) =>
        JsonSerializer.Deserialize<LibraryEntry>(JsonSerializer.Serialize(entry, JsonSerializerOptions.Web), JsonSerializerOptions.Web)!;

    /// <summary>A memory that has been handed this shelf, listed for kirill.</summary>
    private static ShelfMemory Keeping(params LibraryEntry[] shelf)
    {
        var memory = new ShelfMemory();
        memory.Freshen("kirill", shelf, memory.Asking());
        return memory;
    }

    /// <summary>The shelf a memory keeping <paramref name="shown"/> makes of a listing of <paramref name="fresh"/>.</summary>
    private static IReadOnlyList<LibraryEntry> Freshened(LibraryEntry[] shown, LibraryEntry[] fresh)
    {
        var memory = Keeping(shown);
        return memory.Freshen("kirill", fresh, memory.Asking());
    }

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

        memory.Freshen("kirill", shelf, memory.Asking());

        Assert.Same(shelf, memory.ShelfOf("kirill"));
    }

    [Fact]
    public void Another_reader_never_gets_the_kept_shelf()
    {
        var memory = Keeping(Entry());

        Assert.Null(memory.ShelfOf("someone-else"));
    }

    [Fact]
    public void An_empty_shelf_is_kept_as_empty_not_as_nothing()
    {
        var memory = Keeping();

        Assert.Empty(memory.ShelfOf("kirill")!);
    }

    [Fact]
    public void Forgetting_the_shelf_lets_the_kept_one_go()
    {
        var memory = Keeping(Entry());

        memory.Forget();

        Assert.Null(memory.ShelfOf("kirill"));
    }

    [Fact]
    public void A_change_made_on_a_books_page_is_on_the_kept_shelf()
    {
        var dune = Entry();
        var other = Entry("Piranesi");
        var memory = Keeping(dune, other);

        var finished = dune with { Status = "Finished" };
        memory.Update(finished);

        Assert.Equal([finished, other], memory.ShelfOf("kirill")!);
        Assert.Same(finished, memory.Recall("kirill", dune.Id));
    }

    [Fact]
    public void A_book_taken_off_on_its_page_is_off_the_kept_shelf()
    {
        var dune = Entry();
        var other = Entry("Piranesi");
        var memory = Keeping(dune, other);

        memory.Drop(dune.Id);

        Assert.Equal([other], memory.ShelfOf("kirill")!);
    }

    [Fact]
    public void Updating_a_book_the_kept_shelf_does_not_have_adds_nothing()
    {
        var dune = Entry();
        var memory = Keeping(dune);

        memory.Update(Entry("Piranesi"));

        Assert.Equal([dune], memory.ShelfOf("kirill")!);
    }

    [Fact]
    public void Brought_up_to_date_an_unchanged_entry_keeps_the_card_it_was_drawn_from()
    {
        var dune = Entry();
        var other = Entry("Piranesi");

        var merged = Freshened([dune, other], [Again(dune), Again(other)]);

        Assert.Same(dune, merged[0]);
        Assert.Same(other, merged[1]);
    }

    [Fact]
    public void Brought_up_to_date_a_changed_entry_is_the_new_one()
    {
        var dune = Entry();
        var read = dune with { Progress = LibrarySays.Pages(80, 27) };

        var merged = Freshened([dune], [read]);

        Assert.Same(read, merged[0]);
    }

    [Fact]
    public void Brought_up_to_date_an_entry_whose_authors_changed_is_the_new_one()
    {
        var dune = Entry();
        var credited = dune with { Book = dune.Book! with { Authors = ["Frank Herbert", "Brian Herbert"] } };

        Assert.Same(credited, Freshened([dune], [credited])[0]);
    }

    [Fact]
    public void Brought_up_to_date_an_entry_whose_categories_changed_is_the_new_one()
    {
        var shown = Entry();
        var fresh = Again(shown) with { Book = shown.Book! with { Categories = ["Fiction / Classics"] } };

        Assert.Same(fresh, Freshened([shown], [fresh])[0]);
    }

    [Fact]
    public void Brought_up_to_date_the_shelf_is_what_library_says_added_and_removed_included()
    {
        var dune = Entry();
        var gone = Entry("Piranesi");
        var added = Entry("Middlemarch");

        var merged = Freshened([dune, gone], [Again(dune), added]);

        Assert.Equal([dune, added], merged);
    }

    [Fact]
    public void Brought_up_to_date_with_nothing_changed_the_shelf_is_the_one_already_drawn()
    {
        var dune = Entry();
        var memory = Keeping(dune);
        var drawn = memory.ShelfOf("kirill");

        Assert.Same(drawn, memory.Freshen("kirill", [Again(dune)], memory.Asking()));
    }

    [Fact]
    public void A_change_made_while_library_was_answering_outlives_the_answer()
    {
        var dune = Entry();
        var other = Entry("Piranesi");
        var memory = Keeping(dune, other);
        var asked = memory.Asking();

        var finished = dune with { Status = "Finished" };
        memory.Update(finished);
        var read = other with { Progress = LibrarySays.Pages(80, 27) };

        var shelf = memory.Freshen("kirill", [Again(dune), read], asked);

        Assert.Equal([finished, read], shelf);
        Assert.Same(finished, shelf[0]);
    }

    [Fact]
    public void A_book_taken_off_while_library_was_answering_stays_off()
    {
        var dune = Entry();
        var other = Entry("Piranesi");
        var memory = Keeping(dune, other);
        var asked = memory.Asking();

        memory.Drop(dune.Id);

        Assert.Equal([other], memory.Freshen("kirill", [Again(dune), Again(other)], asked));
    }

    [Fact]
    public void A_listing_asked_for_before_the_shelf_was_forgotten_is_not_kept()
    {
        var memory = Keeping(Entry());
        var asked = memory.Asking();

        memory.Forget();

        Assert.Null(memory.Freshen("kirill", [Entry("Piranesi")], asked));
        Assert.Null(memory.ShelfOf("kirill"));
    }

    [Fact]
    public void Another_readers_listing_replaces_the_kept_shelf()
    {
        var memory = Keeping(Entry());
        var theirs = new[] { Entry("Piranesi") };

        memory.Freshen("someone-else", theirs, memory.Asking());

        Assert.Null(memory.ShelfOf("kirill"));
        Assert.Same(theirs, memory.ShelfOf("someone-else"));
    }

    [Fact]
    public void A_listing_answering_after_a_later_one_changes_nothing()
    {
        var dune = Entry();
        var memory = Keeping(dune);
        var older = memory.Asking();
        var newer = memory.Asking();
        var added = Entry("Middlemarch");

        memory.Freshen("kirill", [Again(dune), added], newer);
        var shelf = memory.Freshen("kirill", [Again(dune)], older);

        Assert.Equal([dune, added], shelf);
        Assert.Equal([dune, added], memory.ShelfOf("kirill")!);
    }

    [Fact]
    public void A_book_added_when_library_could_not_be_asked_again_is_on_the_kept_shelf_once()
    {
        var dune = Entry();
        var added = Entry("Middlemarch");
        var memory = Keeping(dune);

        memory.Add(added);

        Assert.Equal([dune, added], memory.Add(added)!);
        Assert.Equal([dune, added], memory.ShelfOf("kirill")!);
        Assert.Equal([dune, added], memory.Freshen("kirill", [Again(dune), Again(added)], memory.Asking())!);
    }

    [Fact]
    public void A_book_added_with_no_shelf_kept_waits_for_library_to_list_it()
    {
        Assert.Null(new ShelfMemory().Add(Entry()));
    }

    [Fact]
    public void Another_reader_recalls_nothing_of_the_kept_shelf()
    {
        var dune = Entry();
        var memory = Keeping(dune);

        Assert.Null(memory.Recall("someone-else", dune.Id));
    }

    // The phone turned on its side and back (#277): the list goes to the book the flow was turned
    // to, and stays where it was if the flow was left alone.

    [Fact]
    public void The_book_the_flow_was_turned_to_is_kept_until_the_list_goes_to_it_and_then_let_go()
    {
        var memory = new ShelfMemory();
        var book = Guid.NewGuid();
        memory.Remember("Finished");
        memory.RememberFront(book);

        Assert.Equal(book, memory.TakeTurnedTo());

        // Turned on its side again and left alone: nowhere new for the list to go, and the flow
        // still opens on the book.
        Assert.Null(memory.TakeTurnedTo());
        Assert.Equal(book, memory.Front);
    }

    [Fact]
    public void A_book_opened_from_the_list_is_the_one_the_flow_opens_on_and_the_list_stays_where_it_was()
    {
        var memory = new ShelfMemory();
        var opened = Guid.NewGuid();
        memory.Remember("Reading");
        memory.RememberFront(Guid.NewGuid());
        memory.TakeTurnedTo();

        memory.Opened(opened);

        Assert.Equal(opened, memory.Front);
        Assert.Null(memory.TakeTurnedTo());
    }

    [Fact]
    public void Opening_a_page_leaves_the_flow_and_the_list_at_the_book_the_flow_was_turned_to()
    {
        var memory = new ShelfMemory();
        var turnedTo = Guid.NewGuid();
        memory.RememberFront(turnedTo);

        memory.Opened(turnedTo);
        memory.Opened(Guid.NewGuid());

        Assert.Equal(turnedTo, memory.Front);
        Assert.Equal(turnedTo, memory.TakeTurnedTo());
    }

    [Fact]
    public void A_book_opened_after_the_one_the_flow_was_turned_to_was_removed_is_where_the_flow_opens()
    {
        var removed = Entry();
        var opened = Entry("Middlemarch");
        var memory = Keeping(removed, opened);
        memory.RememberFront(removed.Id);

        memory.Drop(removed.Id);
        memory.Opened(opened.Id);

        Assert.Equal(opened.Id, memory.Front);
        Assert.Null(memory.TakeTurnedTo());
    }

    [Fact]
    public void A_book_the_flow_was_turned_to_takes_the_tab_with_it_when_its_status_changes()
    {
        var dune = Entry();
        var other = Entry("Middlemarch");
        var memory = Keeping(dune, other);
        memory.Remember("Reading");
        memory.RememberFront(dune.Id);

        memory.Update(other with { Status = "Dropped" });
        Assert.Equal("Reading", memory.Tab);

        memory.Update(dune with { Status = "Finished" });
        Assert.Equal("Finished", memory.Tab);
        Assert.Equal(dune.Id, memory.TakeTurnedTo());

        // The list has been to it: its status is no longer what decides the tab.
        memory.Update(dune with { Status = "OnHold" });
        Assert.Equal("Finished", memory.Tab);
    }

    [Fact]
    public void A_tab_chosen_or_a_shelf_forgotten_lets_go_of_the_book_the_flow_was_turned_to()
    {
        var chosen = new ShelfMemory();
        chosen.Remember("Reading");
        chosen.RememberFront(Guid.NewGuid());
        chosen.Remember("Finished");
        Assert.Null(chosen.TakeTurnedTo());

        var forgotten = new ShelfMemory();
        forgotten.RememberFront(Guid.NewGuid());
        forgotten.Forget();
        Assert.Null(forgotten.TakeTurnedTo());
    }
}
