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

    private ReaderKind(ReaderType type, string name, string yearTitle, string rays, Func<ReadingDay, bool> shows, IReadOnlyList<KindReason> reasons)
    {
        Type = type;
        Name = name;
        YearTitle = yearTitle;
        Rays = rays;
        Reasons = reasons;
        _shows = shows;
    }

    public ReaderType Type { get; }

    /// <summary>What to call them: "Weekender". Goes after "a".</summary>
    public string Name { get; }

    /// <summary>
    /// What the name means, and the mark that earns it. Of anybody of the kind, not of this reader,
    /// whose own figures are the <see cref="Reasons"/>.
    /// </summary>
    public string Meaning => Type switch
    {
        ReaderType.Weekender => $"Somebody whose reading waits for the weekend: at least {Percent(WeekendPages)} of the pages they log are read on a Saturday or Sunday.",
        ReaderType.DailyReader => $"Somebody who reads nearly every day: on at least {Percent(DaysOfTheYear)} of the days in the year.",
        ReaderType.Juggler => $"Somebody with several books going at once: two or more on at least {Percent(DaysOfManyBooks)} of the days they read.",
        ReaderType.DeepDiver => $"Somebody who sinks into one book: at least {Percent(PagesOfOneBook)} of the pages they log come from it.",
        _ => "Somebody who reads a bit of everything: no one habit, such as weekends or a single book, stands out.",
    };

    /// <summary>The year in a few words: "A year of weekends".</summary>
    public string YearTitle { get; }

    /// <summary>What the picked-out rays of the burst are: "weekends".</summary>
    public string Rays { get; }

    /// <summary>The first is the share that makes them the kind, but for a Steady Hand, whom none does.</summary>
    public IReadOnlyList<KindReason> Reasons { get; }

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
        var perDay = year.PagesPerDayRead > 0 ? PagesReason(year.PagesPerDayRead, "on a day you read") : null;
        var run = new KindReason($"{year.Longest!.Days}", year.Longest.Days == 1 ? "day in a row, your longest" : "days in a row, your longest");
        var books = new KindReason($"{year.Books.Count}", year.Books.Count == 1 ? "book open over the year" : "books open over the year");

        return (past >= 1m ? type : ReaderType.SteadyHand) switch
        {
            ReaderType.Weekender => new(type, "Weekender", "A year of weekends", "weekends", IsWeekend,
            [
                new(Percent(weekend), "of the pages you logged were on a Saturday or Sunday"),
                PagesReason(best.Pages, $"on an average {best.Day}, your best day"),
                PagesReason(biggest!.Pages, $"on your biggest day, {StoryWords.On(biggest.Date, "dddd d MMMM")}"),
            ]),
            ReaderType.DailyReader => new(type, "Daily Reader", "Hardly a day missed", "every day you read", _ => true,
            [
                new(Percent(daily), $"of days with some reading, {year.DaysRead} of {year.DaysSoFar}"),
                run,
                perDay ?? books,
            ]),
            ReaderType.Juggler => new(type, "Juggler", "A year of many books", "days with two books or more", ManyBooks,
            [
                new(Percent(many), "of the days you read had two books or more"),
                books,
                new($"{year.Days.Values.Max(day => day.Books.Count)}", "books on your fullest day"),
            ]),
            ReaderType.DeepDiver => new(type, "Deep Diver", "A year deep in one book", $"days with {year.TitleOf(top.EntryId)}", day => day.Books.Any(book => book.EntryId == top.EntryId),
            [
                new(Percent(one), $"of the pages you logged were from {year.TitleOf(top.EntryId)}"),
                new($"{top.DaysRead}", top.DaysRead == 1 ? "day spent with it" : "days spent with it"),
                PagesReason(top.MostInADay, "of it in one day"),
            ]),
            _ => new(ReaderType.SteadyHand, "Steady Hand", "A steady year", "every day you read", _ => true,
            [
                new($"{year.DaysRead}", "days with some reading"),
                books,
                perDay ?? run,
            ]),
        };
    }

    private static bool IsWeekend(ReadingDay day) => day.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    private static bool ManyBooks(ReadingDay day) => day.Books.Count > 1;

    private static decimal ShareOf(decimal part, decimal whole) => whole == 0m ? 0m : part / whole;

    /// <summary>Rounded down, so a share short of all of it never says 100%.</summary>
    private static string Percent(decimal share) => $"{(int)(share * 100m)}%";

    private static KindReason PagesReason(decimal pages, string of) =>
        pages < 0.5m ? new("<1", $"page {of}") : Figures.Whole(pages) is var figure && figure == "1" ? new(figure, $"page {of}") : new(figure, $"pages {of}");
}
