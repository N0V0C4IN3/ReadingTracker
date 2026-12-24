namespace ReadingTracker.Web.Services;

/// <summary>The cards of Your stats, in the order they are told.</summary>
public enum StoryCard
{
    /// <summary>The only card of a year with nothing logged.</summary>
    Nothing,
    Streak,
    Pages,
    EveryDay,
    When,
    MostRead,
    Genres,
    Finished,
    Kind,
    AllInOne,
}

/// <summary>The book most of the pages logged in a year were of.</summary>
/// <param name="Length">How many pages it has; null when unknown.</param>
public sealed record MostReadBook(string Title, string? Cover, int? Length, decimal Pages, int DaysRead);

/// <summary>
/// A year as Your stats tells it: the year's reading, the books finished in it, the reader's goal,
/// and which cards there is something to say on. A card with nothing to say is left out rather
/// than shown empty.
/// </summary>
public sealed class YearStory
{
    private readonly IReadOnlyDictionary<Guid, LibraryEntry> _shelf;
    private string? _marks;

    /// <param name="goal">The year's ReadingGoal, or null when there is none or it could not be fetched.</param>
    public YearStory(ReadingYear year, IReadOnlyList<LibraryEntry> shelf, int? goal)
    {
        Year = year;
        Goal = goal;
        _shelf = shelf.ToDictionary(entry => entry.Id);
        Finished = [.. shelf
            .Where(entry => ShelfOrder.FinishedOn(entry)?.Year == year.Year)
            .OrderByDescending(ShelfOrder.FinishedOn)];
        Unlogged = [.. Finished.Where(entry => entry is { AmountRead: Services.AmountRead.NotStarted, EffectivePageCount: > 0 })];
        UnloggedPages = Unlogged.Sum(entry => (decimal)entry.EffectivePageCount!.Value);
        Pages = year.LoggedPages + UnloggedPages;
        Months = Unlogged.Count == 0 ? year.LoggedMonths : [.. year.LoggedMonths.Select(month => month with
        {
            Pages = month.Pages + Unlogged.Where(entry => ShelfOrder.FinishedOn(entry)!.Value.Month == month.Month).Sum(entry => entry.EffectivePageCount!.Value),
        })];
        ReadingNow = shelf.Count(entry => entry.Status == "Reading");
        Books = [.. Finished.Concat(year.Books.Select(book => _shelf.GetValueOrDefault(book.EntryId)).OfType<LibraryEntry>()).DistinctBy(entry => entry.Id)];
        Genres = [.. Books
            .GroupBy(entry => Genre.Of(entry.Book?.Categories))
            .Where(genre => genre.Key is not null)
            // Stable, so of two level the one finished last comes first.
            .OrderByDescending(genre => genre.Count())
            .Select(genre => new GenreOfYear(genre.Key!, [.. genre]))];
        Kind = ReaderKind.Of(year);
        // Under half a page there is no figure to show.
        MostRead = year.Books is [{ Pages: >= 0.5m } top, ..]
            ? new(year.TitleOf(top.EntryId), CoverOf(top.EntryId), _shelf.GetValueOrDefault(top.EntryId)?.EffectivePageCount, top.Pages, top.DaysRead)
            : null;
        Cards = [.. CardsOf()];
        Sums = [.. SumsOf()];
    }

    public ReadingYear Year { get; }

    /// <summary>The books finished in the year, the latest first: the ones the ReadingGoal counts.</summary>
    public IReadOnlyList<LibraryEntry> Finished { get; }

    /// <summary>The books finished in the year, and then the others read from in it: put aside, or still open.</summary>
    public IReadOnlyList<LibraryEntry> Books { get; }

    /// <summary>Those books by genre, the one with the most first. A book whose categories say nothing is in none.</summary>
    public IReadOnlyList<GenreOfYear> Genres { get; }

    /// <summary>The genre with more books than any other, or null when two are level or none has more than one.</summary>
    public string? Favourite => Genres.Count > 0 && Genres[0].Books.Count > (Genres.Count > 1 ? Genres[1].Books.Count : 1)
        ? Genres[0].Name
        : null;

    /// <summary>How many books are being read now, whatever the year.</summary>
    public int ReadingNow { get; }

    public int? Goal { get; }

    /// <summary>Null when too little was read to say.</summary>
    public ReaderKind? Kind { get; }

    public IReadOnlyList<StoryCard> Cards { get; }

    /// <summary>
    /// The books finished in the year with nothing ever logged on them, of those whose length is known:
    /// finished before the reader kept a log, or marked so afterwards.
    /// </summary>
    public IReadOnlyList<LibraryEntry> Unlogged { get; }

    public decimal UnloggedPages { get; }

    /// <summary>
    /// The pages read in the year, unrounded: those logged, and the whole of each book finished
    /// without a log. What is said of days (an average, a streak, a kind of reader) is of the log
    /// alone, <see cref="ReadingYear.LoggedPages"/>, which is all that knows them.
    /// </summary>
    public decimal Pages { get; }

    /// <summary>The same by month, a book without a log in the month it was finished.</summary>
    public IReadOnlyList<MonthOfYear> Months { get; }

    /// <summary>Whether the year's known pages come to a whole one: under that there is no figure to show.</summary>
    public bool HasPages => Pages >= 0.5m;

    /// <summary>The same of the pages logged, which are those with a day.</summary>
    public bool HasLoggedPages => Year.LoggedPages >= 0.5m;

    /// <summary>Null when no pages of any book are known.</summary>
    public MostReadBook? MostRead { get; }

    /// <summary>What All in one, and its poster, sum the year up by: each a card whose figure there is.</summary>
    public IReadOnlyList<StoryCard> Sums { get; }

    /// <summary>The year's days for the burst, as <see cref="StoryMarks"/> has them. Made once: it is slow on a phone.</summary>
    public string Marks => _marks ??= StoryMarks.Of(Year, Kind);

    /// <summary>The pages of the burst's longest ray.</summary>
    public int Biggest => (int)Math.Ceiling(Year.BigDay);

    /// <summary>The cover of a book read in the year; null when it has none.</summary>
    public string? CoverOf(Guid entryId) => _shelf.GetValueOrDefault(entryId)?.Book?.CoverUrl;

    /// <summary>What the goal says of the books finished, or null with no goal.</summary>
    public string? GoalSaid => Goal is not { } goal ? null
        : (goal - Finished.Count) switch
        {
            0 => $"That {(Year.IsCurrent ? "is" : "was")} your goal of {goal}, done.",
            < 0 and var past => $"{-past} past your goal of {goal}.",
            var left when Year.IsCurrent => $"{left} to go for your goal of {goal}.",
            _ => $"Your goal was {goal}.",
        };

    private IEnumerable<StoryCard> SumsOf()
    {
        if (HasPages)
        {
            yield return StoryCard.Pages;
        }

        if (Finished.Count > 0)
        {
            yield return StoryCard.Finished;
        }

        if (Favourite is not null)
        {
            yield return StoryCard.Genres;
        }

        if (Year.DaysRead > 0)
        {
            yield return StoryCard.Streak;
        }

        if (MostRead is not null)
        {
            yield return StoryCard.MostRead;
        }

        if (Kind is not null)
        {
            yield return StoryCard.Kind;
        }
    }

    private IEnumerable<StoryCard> CardsOf()
    {
        if (Year.DaysRead == 0 && Finished.Count == 0)
        {
            yield return StoryCard.Nothing;
            yield break;
        }

        // Books can be finished in a year with no session logged in it: an import says so.
        if (Year.DaysRead > 0)
        {
            yield return StoryCard.Streak;
        }

        if (HasPages)
        {
            yield return StoryCard.Pages;
        }

        if (Year.DaysRead > 0)
        {
            yield return StoryCard.EveryDay;

            if (HasLoggedPages)
            {
                yield return StoryCard.When;
            }

            if (MostRead is not null)
            {
                yield return StoryCard.MostRead;
            }
        }

        // One book of each genre is no liking for any.
        if (Genres.Count > 0 && Genres[0].Books.Count > 1)
        {
            yield return StoryCard.Genres;
        }

        if (Finished.Count > 0)
        {
            yield return StoryCard.Finished;
        }

        if (Kind is not null)
        {
            yield return StoryCard.Kind;
        }

        if (Year.DaysRead > 0)
        {
            yield return StoryCard.AllInOne;
        }
    }
}
