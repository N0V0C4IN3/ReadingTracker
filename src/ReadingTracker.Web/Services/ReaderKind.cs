namespace ReadingTracker.Web.Services;

/// <summary>The kinds of reader a year can show. Which one is <see cref="ReaderKind.Of"/>'s to say.</summary>
public enum ReaderType
{
    Weekender,
    DailyReader,
    Juggler,
    DeepDiver,
    SteadyHand,
}

/// <summary>A figure and what it is a figure of: "45%", "of the pages you logged were on a Saturday or Sunday".</summary>
public sealed record KindReason(string Figure, string Of);

/// <summary>
/// What kind of reader a year of reading shows, why, and which of its days show it.
///
/// Each type is a share of the year's days or pages against a mark of its own. When several reach
/// their marks, the one furthest past its mark (the share divided by the mark) wins; when none
/// does, the reader is a <see cref="ReaderType.SteadyHand"/>. The marks are all here, to be tuned
/// in one place.
/// </summary>
public sealed class ReaderKind
{
    /// <summary>Fewer days read than this say nothing about a reader yet.</summary>
    public const int FewestDays = 10;

    private const decimal WeekendPages = 0.40m;
    private const decimal DaysOfTheYear = 0.80m;
    private const decimal DaysOfManyBooks = 0.35m;
    private const decimal PagesOfOneBook = 0.75m;

    private readonly Func<ReadingDay, bool> _shows;
    private readonly Func<string> _book;
    private readonly Func<IReadOnlyList<KindReason>> _reasons;

    private ReaderKind(ReaderType type, Func<ReadingDay, bool> shows, Func<string> book, Func<IReadOnlyList<KindReason>> reasons)
    {
        Type = type;
        _shows = shows;
        _book = book;
        _reasons = reasons;
    }

    public ReaderType Type { get; }

    /// <summary>What to call them: "Weekender". Goes after "a".</summary>
    public string Name => KindWords.Name(Type);

    /// <summary>
    /// What the name means, and the mark that earns it. Of anybody of the kind, not of this reader,
    /// whose own figures are the <see cref="Reasons"/>.
    /// </summary>
    public string Meaning => KindWords.Meaning(Type, Type switch
    {
        ReaderType.Weekender => Percent(WeekendPages),
        ReaderType.DailyReader => Percent(DaysOfTheYear),
        ReaderType.Juggler => Percent(DaysOfManyBooks),
        ReaderType.DeepDiver => Percent(PagesOfOneBook),
        _ => null,
    });

    /// <summary>The year in a few words: "A year of weekends".</summary>
    public string YearTitle => KindWords.Year(Type);

    /// <summary>What the picked-out rays of the burst are: "weekends".</summary>
    public string Rays => KindWords.Rays(Type, _book());

    /// <summary>The first is the share that makes them the kind, but for a Steady Hand, whom none does.</summary>
    public IReadOnlyList<KindReason> Reasons => _reasons();

    /// <summary>That share: "45%".</summary>
    public string Share => Reasons[0].Figure;

    /// <summary>Whether a day is one of those that make the reader this kind.</summary>
    public bool ShowsIn(ReadingDay day) => _shows(day);

    /// <summary>The kind of reader the year shows, or null when too little was read to say.</summary>
    public static ReaderKind? Of(ReadingYear year)
    {
        if (year.DaysRead < FewestDays)
        {
            return null;
        }

        var weekend = ShareOf(year.Days.Values.Where(IsWeekend).Sum(day => day.Pages), year.LoggedPages);
        var daily = ShareOf(year.DaysRead, year.DaysSoFar);
        var many = ShareOf(year.Days.Values.Count(ManyBooks), year.DaysRead);
        var top = year.Books[0];
        var one = ShareOf(top.Pages, year.LoggedPages);

        var (type, past) = new[]
        {
            (Type: ReaderType.Weekender, Past: weekend / WeekendPages),
            (Type: ReaderType.DailyReader, Past: daily / DaysOfTheYear),
            (Type: ReaderType.Juggler, Past: many / DaysOfManyBooks),
            (Type: ReaderType.DeepDiver, Past: one / PagesOfOneBook),
        }.MaxBy(kind => kind.Past);

        var best = year.BestWeekday;
        var biggest = year.BiggestDay;
        // What there is to say instead in a year of pages nobody knows.
        KindReason? PerDay() => year.PagesPerDayRead > 0 ? KindWords.OnADayRead(year.PagesPerDayRead) : null;
        KindReason Run() => KindWords.LongestRun(year.Longest!.Days);
        KindReason Books() => KindWords.BooksOpen(year.Books.Count);
        string Book() => year.TitleOf(top.EntryId);

        // Said each time they are asked for, since the language can change under a year already told.
        return (past >= 1m ? type : ReaderType.SteadyHand) switch
        {
            ReaderType.Weekender => new(type, IsWeekend, Book, () =>
            [
                KindWords.OnWeekends(Percent(weekend)),
                KindWords.OnBestDay(best.Pages, best.Day),
                KindWords.OnBiggestDay(biggest!.Pages, biggest.Date),
            ]),
            ReaderType.DailyReader => new(type, _ => true, Book, () =>
            [
                KindWords.OfDays(Percent(daily), year.DaysRead, year.DaysSoFar),
                Run(),
                PerDay() ?? Books(),
            ]),
            ReaderType.Juggler => new(type, ManyBooks, Book, () =>
            [
                KindWords.OfManyBooks(Percent(many)),
                Books(),
                KindWords.OnFullestDay(year.Days.Values.Max(day => day.Books.Count)),
            ]),
            ReaderType.DeepDiver => new(type, day => day.Books.Any(book => book.EntryId == top.EntryId), Book, () =>
            [
                KindWords.OfOneBook(Percent(one), Book()),
                KindWords.DaysWithIt(top.DaysRead),
                KindWords.MostInADay(top.MostInADay),
            ]),
            _ => new(ReaderType.SteadyHand, _ => true, Book, () =>
            [
                KindWords.DaysRead(year.DaysRead),
                Books(),
                PerDay() ?? Run(),
            ]),
        };
    }

    private static bool IsWeekend(ReadingDay day) => day.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    private static bool ManyBooks(ReadingDay day) => day.Books.Count > 1;

    private static decimal ShareOf(decimal part, decimal whole) => whole == 0m ? 0m : part / whole;

    /// <summary>Rounded down, so a share short of all of it never says 100%.</summary>
    private static string Percent(decimal share) => $"{(int)(share * 100m)}%";
}
