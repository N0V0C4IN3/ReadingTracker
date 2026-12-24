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

    /// <summary>
    /// Counts every change made here (an entry changed or dropped, the shelf forgotten) and every
    /// listing asked for. A listing is asked for at one count (<see cref="Asking"/>) and answers
    /// some time later, by when the reader may have changed an entry Library's answer predates,
    /// or a listing asked for later may have answered first.
    /// </summary>
    private int _version;

    /// <summary>The count at which the listing the kept shelf was last brought up to date by was asked for.</summary>
    private int _listedAt;

    /// <summary>The count at which each entry was last changed or dropped here.</summary>
    private readonly Dictionary<Guid, int> _changedAt = [];

    /// <summary>The count at which the shelf was last forgotten: a listing asked for before then is another reader's.</summary>
    private int _forgottenAt;

    /// <summary>A listing is being asked for: the count to hand back to <see cref="Freshen"/> with its answer.</summary>
    public int Asking() => ++_version;

    /// <summary>The kept shelf, if it is this reader's; null when there is none to draw from.</summary>
    public IReadOnlyList<LibraryEntry>? ShelfOf(string reader) => _reader == reader ? _entries : null;

    /// <summary>What the shelf knew of one entry the last time it was listed, if it was.</summary>
    public LibraryEntry? Recall(string reader, Guid entryId) =>
        _reader == reader ? _entries?.FirstOrDefault(entry => entry.Id == entryId) : null;

    /// <summary>
    /// A book's page changed its entry (a status, a session, a page count): the kept shelf has
    /// it as it now is, so the shelf comes back with the change on its card. An entry the kept
    /// shelf does not have is left out: the next listing brings it.
    /// </summary>
    public void Update(LibraryEntry entry)
    {
        _changedAt[entry.Id] = ++_version;
        _entries = _entries?.Select(kept => kept.Id == entry.Id ? entry : kept).ToArray();

        // The list is still to go to this book, so it opens on the tab the book is on now.
        if (entry.Id == _turnedTo)
        {
            Tab = entry.Status;
        }
    }

    /// <summary>The entry was taken off the shelf, on the shelf or on its page.</summary>
    public void Drop(Guid entryId)
    {
        _changedAt[entryId] = ++_version;
        _entries = _entries?.Where(kept => kept.Id != entryId).ToArray();

        // Nowhere to go to any more, so the next book opened is not kept from the flow by it.
        if (entryId == _turnedTo)
        {
            _turnedTo = null;
        }
    }

    /// <summary>
    /// Puts in the shelf as Library listed it to <paramref name="reader"/>, asked for at
    /// <paramref name="asked"/> (<see cref="Asking"/>), keeps it, and answers what the shelf now is.
    /// <list type="bullet">
    /// <item>An entry changed or dropped here since it was asked for stays as it is here: the
    /// listing may predate the change.</item>
    /// <item>Every other entry that has not changed is kept as the very object the shelf already
    /// drew, so that bringing the shelf up to date draws again only the cards that changed
    /// (ShelfEntry skips an entry it was drawn from). Nothing changed at all, and the kept shelf
    /// itself is the answer.</item>
    /// <item>A listing asked for before one already put in is older news: the kept shelf stands.</item>
    /// <item>A listing asked for before the shelf was forgotten may be another reader's: it is
    /// not kept, and the answer is null, nothing to draw.</item>
    /// </list>
    /// </summary>
    public IReadOnlyList<LibraryEntry>? Freshen(string reader, IReadOnlyList<LibraryEntry> fresh, int asked)
    {
        if (asked < _forgottenAt)
        {
            return null;
        }

        if (_reader != reader || _entries is not { } kept)
        {
            (_reader, _entries, _listedAt) = (reader, fresh, asked);
            return fresh;
        }

        if (asked < _listedAt)
        {
            return kept;
        }

        _listedAt = asked;

        var byId = kept.ToDictionary(entry => entry.Id);
        var changedSince = new HashSet<Guid>(_changedAt.Where(change => change.Value > asked).Select(change => change.Key));

        LibraryEntry[] now =
        [
            .. fresh
                .Where(entry => !changedSince.Contains(entry.Id) || byId.ContainsKey(entry.Id))
                .Select(entry => byId.TryGetValue(entry.Id, out var was) && (changedSince.Contains(entry.Id) || Same(was, entry)) ? was : entry),
        ];

        if (!now.SequenceEqual(kept, ReferenceEqualityComparer.Instance))
        {
            _entries = now;
        }

        return _entries;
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
            Front = _turnedTo = null;
        }

        Tab = tab;
        Remembers = true;
    }

    /// <summary>
    /// The book the cover flow (a phone on its side) opens at: the one last at its front, or last
    /// opened from the list. So coming back from its page, or turning the phone back, finds the flow
    /// on the same book rather than its shelf's first.
    /// </summary>
    public Guid? Front { get; private set; }

    public void RememberFront(Guid entryId) => Front = _turnedTo = entryId;

    /// <summary>
    /// A book's page was opened, from the list or the flow: a phone turned on its side on that page
    /// comes back to the flow at that book. Where the list goes is not changed. Nor is the flow, while
    /// the list still has to go to a book it was turned to: that one stays at the front of both, for
    /// a page come to by the browser's forward button.
    /// </summary>
    public void Opened(Guid entryId) => Front = _turnedTo ?? entryId;

    /// <summary>
    /// The book the reader has turned the cover flow to and the list has not been to yet, which is
    /// where the list opens when the phone is upright again. Kept until then however often the
    /// phone is turned meanwhile on another page; null once taken, so a flow left alone after that
    /// leaves the list where it was (#277).
    /// </summary>
    private Guid? _turnedTo;

    public Guid? TakeTurnedTo()
    {
        var book = _turnedTo;
        _turnedTo = null;
        return book;
    }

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
        Front = _turnedTo = null;
        _entries = null;
        _reader = null;
        _left = null;
        _changedAt.Clear();
        _forgottenAt = ++_version;
        _listedAt = 0;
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
