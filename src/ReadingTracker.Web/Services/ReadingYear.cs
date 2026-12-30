namespace ReadingTracker.Web.Services;

/// <summary>What was read of one book on one day, all its sittings added up.</summary>
/// <param name="Pages">The pages that are known; null when none are, all of it logged in percent of a book of unknown length.</param>
/// <param name="SomeUnknown">Some of it was logged so, or all of it.</param>
public sealed record BookOnDay(Guid EntryId, decimal? Pages, int Minutes, bool SomeUnknown);

/// <summary>One day the reader read on, and what.</summary>
public sealed record ReadingDay(DateOnly Date, IReadOnlyList<BookOnDay> Books)
{
    /// <summary>The pages that are known. A day with some unknown is at least this.</summary>
    public decimal Pages { get; } = Books.Sum(book => book.Pages ?? 0m);

    public int Minutes { get; } = Books.Sum(book => book.Minutes);

    /// <summary>Some of the day was logged in percent of a book nobody knows the length of.</summary>
    public bool SomePagesUnknown { get; } = Books.Any(book => book.SomeUnknown);
}

/// <summary>A run of days read one after another.</summary>
public sealed record Streak(DateOnly From, DateOnly To)
{
    public int Days => To.DayNumber - From.DayNumber + 1;
}

/// <summary>Pages a day, on average, on one day of the week. Not rounded, or two days close together would tie.</summary>
public sealed record WeekdayPages(DayOfWeek Day, decimal Pages);

/// <summary>One month of the year: its known pages, and whether it is still wholly to come.</summary>
public sealed record MonthOfYear(int Month, decimal Pages, bool Ahead);

/// <summary>One book over the year: its known pages, and the days it was read on.</summary>
public sealed record BookOverYear(Guid EntryId, decimal Pages, int DaysRead, decimal MostInADay);

/// <summary>
/// A reader's year of reading, day by day, and what is worth saying about it: streaks, the busiest day, the day of the week they read most on, the months,
/// the book read most. All of it worked out once, when the year is made.
///
/// Days are the reader's own, midnight to midnight where they are (see <see cref="ReaderDays"/>):
/// a session at 00:30 counts to the day it was read on, not to the day before in UTC. Worked out
/// here, in the browser, which is the only place that knows where the reader is. .NET is
/// interpreted there, and slow, which is why the passes over a year's sessions and days are plain
/// loops: as queries they held a phone's screen for over a second.
/// </summary>
public sealed class ReadingYear
{
    public static readonly IReadOnlyList<DayOfWeek> MondayFirst =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    private readonly IReadOnlyDictionary<Guid, string> _titles;

    private ReadingYear(int year, DateOnly today, IReadOnlyDictionary<DateOnly, ReadingDay> days, IReadOnlyDictionary<Guid, string> titles)
    {
        Year = year;
        IsCurrent = today.Year == year;
        LastDay = IsCurrent ? today : new DateOnly(year, 12, 31);
        Days = days;
        _titles = titles;
        Longest = StreaksIn(days.Keys).MaxBy(streak => streak.Days);
        Current = IsCurrent ? CurrentStreak(days, today) : null;
        BiggestDay = days.Values
            .OrderByDescending(day => day.Pages)
            .ThenBy(day => day.Date)
            .FirstOrDefault(day => day.Pages > 0);
        BigDay = BigDayOf([.. days.Values.Select(day => day.Pages).Where(pages => pages > 0).Order()]);
        ByWeekday = WeekdaysOf(year, LastDay, days.Values);
        LoggedPages = days.Values.Sum(day => day.Pages);
        LoggedMonths = MonthsOf(year, LastDay, days.Values);
        Books = BooksOf(days.Values);
        FirstPicked = days.ContainsKey(LastDay) || days.Count == 0 ? LastDay : days.Keys.Max();
    }

    private static decimal BigDayOf(IReadOnlyList<decimal> smallestFirst) =>
        smallestFirst.Count == 0 ? 0m : Math.Min(smallestFirst[^1], smallestFirst[(smallestFirst.Count - 1) * 95 / 100] * 1.5m);

    public int Year { get; }

    /// <summary>The days with something read, up to <see cref="LastDay"/>.</summary>
    public IReadOnlyDictionary<DateOnly, ReadingDay> Days { get; }

    /// <summary>Today in the year under way; the last of December in a year gone by.</summary>
    public DateOnly LastDay { get; }

    public bool IsCurrent { get; }

    /// <summary>The run going now — read today, or yesterday and not yet today. Null when there is none, or in a year gone by.</summary>
    public Streak? Current { get; }

    public Streak? Longest { get; }

    public int DaysRead => Days.Count;

    /// <summary>The days that have come so far: to today in this year, all of them in a year gone by.</summary>
    public int DaysSoFar => LastDay.DayOfYear;

    /// <summary>The day with the most pages, the earliest of any tie.</summary>
    public ReadingDay? BiggestDay { get; }

    /// <summary>
    /// The pages the largest dot or ray of a day stands for. The biggest day's, unless it is far
    /// past the rest (a whole book logged in one go): then half as much again as all but one day
    /// in twenty reach, or every other day would be drawn as small as the next. 0 with no page known.
    /// </summary>
    public decimal BigDay { get; }

    /// <summary>
    /// Pages a day on each day of the week, Monday first, over the weeks so far: every Sunday of
    /// the year counts, the ones with nothing read as nothing.
    /// </summary>
    public IReadOnlyList<WeekdayPages> ByWeekday { get; }

    /// <summary>The known pages logged in the year, unrounded. All those read are <see cref="YearStory.Pages"/>.</summary>
    public decimal LoggedPages { get; }

    /// <summary>January to December, of the pages logged.</summary>
    public IReadOnlyList<MonthOfYear> LoggedMonths { get; }

    /// <summary>Every book read in the year, the one with the most pages first.</summary>
    public IReadOnlyList<BookOverYear> Books { get; }

    /// <summary>
    /// The day of the week with the most pages, the earliest in the week of any tie. Its pages are 0 when no page of the year is known.
    /// </summary>
    public WeekdayPages BestWeekday => ByWeekday.MaxBy(day => day.Pages)!;

    /// <summary>Pages on a day read, on average, over the days whose pages are known.</summary>
    public decimal PagesPerDayRead => Days.Values.Count(day => day.Pages > 0) is > 0 and var read ? LoggedPages / read : 0m;

    /// <summary>The day the page opens on: today when it has been read on, else the last day that was.</summary>
    public DateOnly FirstPicked { get; }

    /// <summary>The book's title, or just "A book" when Catalog could not say.</summary>
    public string TitleOf(Guid entryId) => NameOf(entryId) ?? BookWords.ABook;

    /// <summary>The same as it was recorded; null when no title is known.</summary>
    public string? NameOf(Guid entryId) => _titles.GetValueOrDefault(entryId);

    /// <summary>
    /// The year's reading from the stretch Library sent. Each session is placed on the day it
    /// happened in <paramref name="zone"/>; one that falls outside the year there, or after
    /// <paramref name="today"/>, is left out.
    /// </summary>
    public static ReadingYear From(int year, ReadingSpan span, DateOnly today, TimeZoneInfo zone)
    {
        var lastDay = today.Year == year ? today : new DateOnly(year, 12, 31);
        var read = new Dictionary<DateOnly, List<BookOnDay>>();
        foreach (var session in span.Sessions)
        {
            var date = ReaderDays.Of(session.OccurredAt, zone);
            if (date.Year != year || date > lastDay)
            {
                continue;
            }

            if (!read.TryGetValue(date, out var books))
            {
                read[date] = books = [];
            }

            var at = books.FindIndex(book => book.EntryId == session.EntryId);
            var sitting = new BookOnDay(session.EntryId, session.Pages, session.DurationMinutes ?? 0, session.Pages is null);
            if (at < 0)
            {
                books.Add(sitting);
            }
            else
            {
                var so = books[at];
                books[at] = new BookOnDay(
                    so.EntryId,
                    so.Pages is null ? sitting.Pages : so.Pages + (sitting.Pages ?? 0m),
                    so.Minutes + sitting.Minutes,
                    so.SomeUnknown || sitting.SomeUnknown);
            }
        }

        var days = new Dictionary<DateOnly, ReadingDay>(read.Count);
        foreach (var (date, books) in read)
        {
            days[date] = new ReadingDay(date, books.Count == 1 ? books : [.. books.OrderByDescending(book => book.Pages ?? 0m)]);
        }

        var titles = span.Books
            .Where(book => book.Title is not null)
            .ToDictionary(book => book.EntryId, book => book.Title!);

        return new ReadingYear(year, today, days, titles);
    }

    /// <summary>The range of instants a year covers where the reader is, to ask Library for.</summary>
    public static (DateTimeOffset From, DateTimeOffset To) Span(int year, TimeZoneInfo zone)
    {
        DateTimeOffset At(DateTime local) => new(local, zone.GetUtcOffset(local));
        return (At(new DateTime(year, 1, 1)), At(new DateTime(year + 1, 1, 1)));
    }

    private static IReadOnlyList<WeekdayPages> WeekdaysOf(int year, DateOnly lastDay, IEnumerable<ReadingDay> days)
    {
        // By DayOfWeek, Sunday first, as .NET numbers them.
        var pages = new decimal[7];
        foreach (var day in days)
        {
            pages[(int)day.Date.DayOfWeek] += day.Pages;
        }

        // The weekdays the year has begun with come once more than the rest.
        var first = (int)new DateOnly(year, 1, 1).DayOfWeek;
        return [.. MondayFirst.Select(weekday =>
        {
            var dates = (lastDay.DayOfYear + 6 - ((int)weekday - first + 7) % 7) / 7;
            return new WeekdayPages(weekday, dates == 0 ? 0m : pages[(int)weekday] / dates);
        })];
    }

    private static IReadOnlyList<MonthOfYear> MonthsOf(int year, DateOnly lastDay, IEnumerable<ReadingDay> days)
    {
        var pages = new decimal[12];
        foreach (var day in days)
        {
            pages[day.Date.Month - 1] += day.Pages;
        }

        return [.. pages.Select((sum, n) => new MonthOfYear(n + 1, sum, new DateOnly(year, n + 1, 1) > lastDay))];
    }

    private static IReadOnlyList<BookOverYear> BooksOf(IEnumerable<ReadingDay> days)
    {
        var books = new Dictionary<Guid, BookOverYear>();
        foreach (var day in days)
        {
            foreach (var book in day.Books)
            {
                var pages = book.Pages ?? 0m;
                var so = books.GetValueOrDefault(book.EntryId) ?? new BookOverYear(book.EntryId, 0m, 0, 0m);
                books[book.EntryId] = new BookOverYear(book.EntryId, so.Pages + pages, so.DaysRead + 1, Math.Max(so.MostInADay, pages));
            }
        }

        return [.. books.Values.OrderByDescending(book => book.Pages).ThenByDescending(book => book.DaysRead)];
    }

    private static IEnumerable<Streak> StreaksIn(IEnumerable<DateOnly> read)
    {
        Streak? run = null;
        foreach (var day in read.Order())
        {
            if (run is not null && day == run.To.AddDays(1))
            {
                run = run with { To = day };
                continue;
            }

            if (run is not null)
            {
                yield return run;
            }

            run = new Streak(day, day);
        }

        if (run is not null)
        {
            yield return run;
        }
    }

    private static Streak? CurrentStreak(IReadOnlyDictionary<DateOnly, ReadingDay> days, DateOnly today)
    {
        var end = days.ContainsKey(today) ? today : today.AddDays(-1);
        if (!days.ContainsKey(end))
        {
            return null;
        }

        var start = end;
        while (days.ContainsKey(start.AddDays(-1)))
        {
            start = start.AddDays(-1);
        }

        return new Streak(start, end);
    }
}
