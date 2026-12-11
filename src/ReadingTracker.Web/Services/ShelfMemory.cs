namespace ReadingTracker.Web.Services;

/// <summary>
/// The shelf as the reader left it — which tab they were on, and what was on it — so that coming
/// back to it, from a book's page or by the browser's back button, finds the shelf where it was
/// rather than where it opens by default, and so that a book's page can start on what the shelf
/// already knew of the book before Library has answered for it. One scoped instance per app: it
/// lives as long as the page does, and no longer, since a shelf reloaded is a shelf opened afresh.
/// </summary>
public sealed class ShelfMemory
{
    /// <summary>
    /// The entries as Library last listed them for the shelf, with what the reader has changed
    /// on a book's page since. A head start, not an answer: the shelf drawn from it at once
    /// (#286) still asks Library, and shows what it says when it says it.
    /// </summary>
    private IReadOnlyList<LibraryEntry>? _entries;

    /// <summary>Whose shelf <see cref="_entries"/> is.</summary>
    private string? _reader;

    /// <summary>Keeps the shelf as Library listed it; one that could not be listed keeps nothing.</summary>
    public void Keep(string reader, IReadOnlyList<LibraryEntry>? entries)
    {
        _reader = entries is null ? null : reader;
        _entries = entries;
    }

    /// <summary>The kept shelf, if it is this reader's; null when there is none to draw from.</summary>
    public IReadOnlyList<LibraryEntry>? ShelfOf(string reader) => _reader == reader ? _entries : null;

    /// <summary>What the shelf knew of one entry the last time it was listed, if it was.</summary>
    public LibraryEntry? Recall(Guid entryId) => _entries?.FirstOrDefault(entry => entry.Id == entryId);

    /// <summary>
    /// A book's page changed its entry (a status, a session, a page count): the kept shelf has
    /// it as it now is, so the shelf comes back with the change on its card. An entry the kept
    /// shelf does not have is left out: the next listing brings it.
    /// </summary>
    public void Update(LibraryEntry entry) =>
        _entries = _entries?.Select(kept => kept.Id == entry.Id ? entry : kept).ToArray();

    /// <summary>A book's page took its entry off the shelf.</summary>
    public void Drop(Guid entryId) =>
        _entries = _entries?.Where(kept => kept.Id != entryId).ToArray();

    /// <summary>
    /// The shelf as Library now lists it, with every entry that has not changed kept as the very
    /// object the shelf already drew, so that bringing the shelf up to date draws again only the
    /// cards that changed (ShelfEntry skips an entry it was drawn from).
    /// </summary>
    public static IReadOnlyList<LibraryEntry> Freshen(IReadOnlyList<LibraryEntry> shown, IReadOnlyList<LibraryEntry> fresh)
    {
        var byId = shown.ToDictionary(entry => entry.Id);

        return [.. fresh.Select(entry => byId.TryGetValue(entry.Id, out var was) && Same(was, entry) ? was : entry)];
    }

    /// <summary>One list for both sides of a comparison, so it compares alike by reference.</summary>
    private static readonly string[] NoAuthors = [];

    /// <summary>
    /// Every field alike. A record's own equality would do but for the authors, a list, which it
    /// compares by reference, and Library's every answer is a new list.
    /// </summary>
    private static bool Same(LibraryEntry a, LibraryEntry b) =>
        a with { Book = null } == b with { Book = null }
        && (a.Book, b.Book) switch
        {
            (null, null) => true,
            ({ } x, { } y) => x with { Authors = NoAuthors } == y with { Authors = NoAuthors } && x.Authors.SequenceEqual(y.Authors),
            _ => false,
        };

    /// <summary>Whether the reader has left the shelf on a tab at all this visit.</summary>
    public bool Remembers { get; private set; }

    /// <summary>The status the shelf was narrowed to; null for everything. Meaningful only while <see cref="Remembers"/>.</summary>
    public string? Tab { get; private set; }

    public void Remember(string? tab)
    {
        // A book at the front of the cover flow belongs to the tab it was on: another tab chosen
        // is somewhere else to open.
        if (tab != Tab)
        {
            Front = null;
        }

        Tab = tab;
        Remembers = true;
    }

    /// <summary>
    /// The book at the front of the cover flow (a phone on its side), so coming back from its page,
    /// or turning the phone back, finds the flow on the same book rather than its shelf's first.
    /// </summary>
    public Guid? Front { get; private set; }

    public void RememberFront(Guid entryId) => Front = entryId;

    /// <summary>
    /// Where the reader was when they left the shelf for another page — how far down it, and the
    /// search they had open — so coming back puts them there rather than at the top with the
    /// search gone (ShelfPlaceKeeper). Taken once: the shelf that comes back to it lets it go.
    /// </summary>
    private ShelfPlace? _left;

    public void Leave(ShelfPlace place) => _left = place;

    public ShelfPlace? Return()
    {
        var place = _left;
        _left = null;
        return place;
    }

    /// <summary>Another reader's shelf is another shelf.</summary>
    public void Forget()
    {
        Tab = null;
        Remembers = false;
        Front = null;
        _entries = null;
        _reader = null;
        _left = null;
    }
}

/// <summary>A place on the shelf: the search as it stood, and where the screen was.</summary>
public sealed record ShelfPlace(ShelfSearch Search, ShelfScroll Scroll);

/// <summary>
/// The shelf's search as it stood: what was in the box, what was last searched for, the page of
/// results it answered with, and whether the phone's dock was open — and whose shelf it was.
/// </summary>
public sealed record ShelfSearch(string Reader, string Query, string? Searched, BookSearchPage? Results, bool DockOpen);

/// <summary>
/// How far the page was scrolled, how far the phone's results were scrolled inside their dock,
/// and the dock's height (js/sheet.js's peek, default or full; null where it is not a sheet).
/// </summary>
public sealed record ShelfScroll(double Page, double Results, string? Size);
