using ReadingTracker.Library.Catalog;

namespace ReadingTracker.Library.Entries;

/// <summary>
/// What a widget is told, as it is sent: to a caller nobody signed in as, so nothing goes in here
/// that the widget does not show, ids least of all.
/// </summary>
/// <param name="CurrentBook">
/// The first of <paramref name="Reading"/>; null when nothing is being read. Kept for widgets made
/// before <paramref name="Reading"/> was there: it can go once none reads it.
/// </param>
public sealed record WidgetFigures(
    DateTime GeneratedAt,
    string Timezone,
    WidgetFigures.BeingReadResponse? CurrentBook,
    IReadOnlyList<WidgetFigures.BeingReadResponse> Reading,
    WidgetFigures.DayResponse Today,
    WidgetFigures.GoalResponse Goal,
    WidgetFigures.StreakResponse Streak,
    IReadOnlyList<WidgetFigures.DayResponse> Last30Days,
    WidgetFigures.YearResponse Year,
    IReadOnlyList<WidgetFigures.FinishedResponse> RecentFinished)
{
    public const int DaysShown = 30;

    public static WidgetFigures Of(
        WidgetShelf shelf,
        IReadOnlyDictionary<Guid, CatalogBook> books,
        ReadingByDay days,
        int? yearlyGoal,
        int finishedThisYear,
        DateTimeOffset now,
        string timeZone)
    {
        BeingReadResponse[] reading =
        [
            .. shelf.Reading.Select(read => BeingReadResponse.Of(
                read.Entry,
                books.GetValueOrDefault(read.Entry.BookId),
                shelf.TotalsOf(read.Entry.Id),
                read.LastReadAt)),
        ];

        return new(
            WholeSeconds(now),
            timeZone,
            reading.FirstOrDefault(),
            reading,
            DayResponse.Of(days, days.Today),
            new GoalResponse(DailyMinutes: null, DailyPages: null, yearlyGoal),
            new StreakResponse(days.CurrentStreak, days.BestStreak),
            [.. Enumerable.Range(1 - DaysShown, DaysShown).Select(offset => DayResponse.Of(days, days.Today.AddDays(offset)))],
            new YearResponse(finishedThisYear),
            [.. shelf.Finished.Select(entry => FinishedResponse.Of(entry, books.GetValueOrDefault(entry.BookId)))]);
    }

    /// <summary>A UTC DateTime rather than an offset, which is written with the Z the widget expects.</summary>
    private static DateTime WholeSeconds(DateTimeOffset instant) =>
        new(instant.UtcTicks - (instant.UtcTicks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);

    private static string? AuthorOf(CatalogBook? book) =>
        book is { Authors.Count: > 0 } ? string.Join(", ", book.Authors) : null;

    /// <summary>
    /// An address a phone may open: absolute and https, or nothing. Google Books hands out its
    /// covers as http and serves the same ones over https.
    /// </summary>
    private static string? Https(string? address)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (uri.Scheme == Uri.UriSchemeHttp && uri.IsDefaultPort && uri.Host.Equals("books.google.com", StringComparison.OrdinalIgnoreCase))
        {
            uri = new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri;
        }

        return uri.Scheme == Uri.UriSchemeHttps ? uri.AbsoluteUri : null;
    }

    public sealed record BeingReadResponse(
        string? Title,
        string? Author,
        decimal? Percent,
        int? PagesRead,
        int? TotalPages,
        DateTime? LastReadAt,
        string? CoverUrl,
        string? Url)
    {
        public static BeingReadResponse Of(LibraryEntry entry, CatalogBook? book, ReadingTotals totals, DateTimeOffset? lastReadAt)
        {
            var length = entry.EffectivePageCount(book?.TotalPages);

            // Amount read stops at the end of the Book, as it does on the shelf.
            var pages = totals.In(TrackingMethod.Pages, length) is { } read
                ? UnitConversion.WholePages(Math.Min(read, length ?? read))
                : (int?)null;

            return new BeingReadResponse(
                book?.Title,
                AuthorOf(book),
                Progress.ToOneDecimal(totals, length),
                pages,
                length,
                lastReadAt is { } at ? WholeSeconds(at) : null,
                Https(book?.CoverUrl),
                Https(book?.ProviderUrl));
        }
    }

    public sealed record DayResponse(DateOnly Date, int Minutes, int Pages)
    {
        public static DayResponse Of(ReadingByDay days, DateOnly day) => new(day, days.MinutesOn(day), days.PagesOn(day));
    }

    /// <summary>Only the year's is something a Reader can set; the daily ones are there for when they can be.</summary>
    public sealed record GoalResponse(int? DailyMinutes, int? DailyPages, int? YearlyBooks);

    public sealed record StreakResponse(int Current, int Best);

    public sealed record YearResponse(int BooksFinished);

    public sealed record FinishedResponse(string? Title, string? Author, DateOnly FinishedAt)
    {
        public static FinishedResponse Of(LibraryEntry entry, CatalogBook? book) =>
            new(book?.Title, AuthorOf(book), entry.FinishedOn!.Value);
    }
}
