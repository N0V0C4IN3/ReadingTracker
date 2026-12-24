namespace ReadingTracker.Web.Components;

/// <summary>
/// The jackets on the welcome screen's deck, and which one it opens on.
/// </summary>
public static class Jackets
{
    /// <summary>
    /// The books in the deck, classics and modern novels mixed together, with Open Library's cover for each.
    ///
    /// The ids are written down rather than looked up. A welcome screen that has to search an API
    /// before it knows what to draw is a welcome screen that waits — and Open Library rate limits
    /// a run of searches, so the wait is not hypothetical. Fetching known images is a different
    /// thing from asking a question for each first.
    ///
    /// The jackets themselves are served from wwwroot/covers rather than from Open Library, and
    /// the ids survive only as the filenames, which is where each one came from. Fetching them
    /// live was measured at roughly two seconds apiece: covers.openlibrary.org answers most ids
    /// with a 302 to archive.org, which then pulls the jpeg out of a zip. A deck of those, on
    /// the screen a signed-out reader sees first and lands back on after signing out, routinely
    /// spent the whole cap below waiting. They are 650 KB together and they never change.
    ///
    /// Every title here has been checked to have a cover. That is the curation the drawn jackets
    /// underneath cannot do for us: one drawn jacket in a deck of photographed ones does not read
    /// as a considered fallback, it reads as a broken image. Anna Karenina was dropped for exactly
    /// this reason — Open Library has no cover for it.
    ///
    /// wwwroot/index.html prefetches these same covers while the runtime is still starting, so
    /// that by the time this renders they are already in the cache. Keep the two lists in step —
    /// an id only in one place costs that jacket its head start rather than breaking anything.
    /// </summary>
    public static readonly (string Title, string Author, int CoverId)[] Wall =
    [
        ("Normal People", "Sally Rooney", 8794265),
        ("The Road", "Cormac McCarthy", 198120),
        ("Frankenstein", "Mary Shelley", 12356249),
        ("Circe", "Madeline Miller", 8739376),
        ("Middlemarch", "George Eliot", 252882),
        ("Klara and the Sun", "Kazuo Ishiguro", 10648686),
        ("Moby-Dick", "Herman Melville", 10544254),
        ("The Goldfinch", "Donna Tartt", 8771366),
        ("Jane Eyre", "Charlotte Brontë", 8235363),
        ("Station Eleven", "Emily St. John Mandel", 7369961),
        ("The Odyssey", "Homer", 12474938),
        ("Beloved", "Toni Morrison", 8261367),
        ("Project Hail Mary", "Andy Weir", 11200092),
        ("Dracula", "Bram Stoker", 12216503),
        ("Pachinko", "Min Jin Lee", 8044605),
        ("Persuasion", "Jane Austen", 12824691),
        ("The Night Circus", "Erin Morgenstern", 8773134),
        ("Walden", "H. D. Thoreau", 11248037),
        ("Norwegian Wood", "Haruki Murakami", 13613167),
        // Not 9009316, whose cover art reads "THE TIME MASCHINE" in display type.
        ("The Time Machine", "H. G. Wells", 6907719),
        ("Where the Crawdads Sing", "Delia Owens", 8362947),
        ("Wuthering Heights", "Emily Brontë", 12818862),
        ("Piranesi", "Susanna Clarke", 15268930),
        ("Crime and Punishment", "F. Dostoevsky", 13116014),
        ("Life of Pi", "Yann Martel", 12840573),
        ("A Little Life", "Hanya Yanagihara", 12065783),
        ("The Awakening", "Kate Chopin", 8750241),
        ("The Midnight Library", "Matt Haig", 10313767),
        ("Great Expectations", "Charles Dickens", 13322313),
        ("The Handmaid's Tale", "Margaret Atwood", 8231851),
        ("Dubliners", "James Joyce", 8216412),
        ("Cloud Atlas", "David Mitchell", 6714077),
        ("The Iliad", "Homer", 12621988),
        ("The Book Thief", "Markus Zusak", 15267110),
        ("North and South", "E. Gaskell", 8242253),
        ("The Song of Achilles", "Madeline Miller", 7098465),
        ("The Turn of the Screw", "Henry James", 181493),
    ];

    /// <summary>
    /// The book at the front when the deck is first seen: any of them, at random. The wall keeps
    /// its order around whichever is chosen, so the procession is the same one from a different
    /// starting point, not a shuffle.
    /// </summary>
    public static int PickFront(Random random) => random.Next(Wall.Length);
}
