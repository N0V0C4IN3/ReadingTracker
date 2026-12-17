using ReadingTracker.Library.Catalog;

namespace ReadingTracker.Library.Entries;

/// <summary>
/// Everything a phone's home screen widget draws, in one answer. The Gateway asks for it on behalf
/// of whoever holds a Reader's WidgetToken (ADR-0018) and passes it on as it is, to a caller nobody
/// signed in as: so nothing goes in here that the widget does not show, ids least of all.
///
/// Unlike <see cref="ReadingHistoryEndpoints"/>, the days are worked out here, in the timezone the
/// caller names: a widget has no code of its own worth trusting with it.
/// </summary>
public static class WidgetEndpoints
{
    private const int DaysShown = 30;

    private const int FinishedShown = 5;

    public static void MapWidgetEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/library/widget", async (
            string? timeZone,
            HttpRequest request,
            ReadingLibrary library,
            CatalogClient catalog,
            TimeProvider clock,
            CancellationToken cancellationToken) =>
        {
            if (Reader.From(request) is not { } readerId)
            {
                return LibraryProblems.NotSaidWhoIsAsking();
            }

            if (timeZone is null || !TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["timeZone"] = ["Give the reader's timezone, such as Europe/Kyiv."],
                });
            }

            var now = clock.GetUtcNow();
            var entries = await library.ListAsync(readerId, withStatus: null, cancellationToken);
            var sessions = await library.ReadingBetweenAsync(readerId, DateTimeOffset.MinValue, DateTimeOffset.MaxValue, cancellationToken);

            var lastSession = sessions
                .GroupBy(read => read.EntryId)
                .ToDictionary(read => read.Key, read => (DateTimeOffset?)read.Max(session => session.Session.OccurredAt));

            // A Bookmark report says the reader was there even when it made no session. The entries
            // come newest first, which settles a shelf where nothing has been read yet.
            var (current, lastReadAt) = entries
                .Where(entry => entry.Status == ReadingStatus.Reading)
                .Select(entry => (Entry: entry, LastReadAt: Later(lastSession.GetValueOrDefault(entry.Id), entry.BookmarkReportedAt)))
                .OrderByDescending(reading => reading.LastReadAt ?? DateTimeOffset.MinValue)
                .FirstOrDefault();

            var finished = entries
                .Where(entry => entry is { Status: ReadingStatus.Finished, FinishedOn: not null })
                .OrderByDescending(entry => entry.FinishedOn)
                .Take(FinishedShown)
                .ToList();

            IReadOnlyDictionary<Guid, CatalogBook> books;

            try
            {
                // Only the Books something is said about: the ones named, and the ones read lately
                // enough for their length to turn percent into the pages shown. Two days over,
                // for the timezone and a session that began before the first day shown.
                books = await catalog.FindBooksAsync(
                    [.. sessions
                        .Where(read => read.Session.OccurredAt > now.AddDays(-DaysShown - 2))
                        .Select(read => read.BookId)
                        .Concat(finished.Select(entry => entry.BookId))
                        .Concat(current is null ? [] : [current.BookId])
                        .Distinct()],
                    cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // The shelf makes do without Catalog; a widget would show pages that are wrong
                // rather than missing, and keep them for half an hour.
                return Results.Problem(
                    title: "Catalog could not be reached",
                    detail: "The widget's figures need the lengths of the Books read. Try again shortly.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            var days = new ReadingByDay(
                sessions.Select(read => new Stretch(
                    read.Session.OccurredAt,
                    read.Session.DurationMinutes ?? 0,
                    UnitConversion.PagesRead(
                        read.Session.Amount,
                        read.Session.Unit,
                        LibraryEntry.EffectivePageCount(read.PageCountOverride, books.GetValueOrDefault(read.BookId)?.TotalPages)) ?? 0m,
                    read.Session.Source == SessionSource.Device)),
                now,
                zone);

            var (goal, finishedThisYear) = await library.GoalAsync(readerId, days.Today.Year, cancellationToken);

            return Results.Ok(new WidgetResponse(
                WholeSeconds(now),
                timeZone,
                current is null
                    ? null
                    : CurrentBookResponse.Of(
                        current,
                        books.GetValueOrDefault(current.BookId),
                        sessions
                            .Where(read => read.EntryId == current.Id)
                            .Aggregate(ReadingTotals.Nothing, (totals, read) => totals.Plus(read.Session.Amount, read.Session.Unit)),
                        lastReadAt),
                DayResponse.Of(days, days.Today),
                new GoalResponse(DailyMinutes: null, DailyPages: null, goal),
                new StreakResponse(days.CurrentStreak, days.BestStreak),
                [.. Enumerable.Range(1 - DaysShown, DaysShown).Select(offset => DayResponse.Of(days, days.Today.AddDays(offset)))],
                new YearResponse(finishedThisYear),
                [.. finished.Select(entry => FinishedResponse.Of(entry, books.GetValueOrDefault(entry.BookId)))]));
        })
        .WithName("GetWidget");
    }

    private static DateTimeOffset? Later(DateTimeOffset? one, DateTimeOffset? other) =>
        one is null || other > one ? other : one;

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

    private sealed record WidgetResponse(
        DateTime GeneratedAt,
        string Timezone,
        CurrentBookResponse? CurrentBook,
        DayResponse Today,
        GoalResponse Goal,
        StreakResponse Streak,
        IReadOnlyList<DayResponse> Last30Days,
        YearResponse Year,
        IReadOnlyList<FinishedResponse> RecentFinished);

    private sealed record CurrentBookResponse(
        string? Title,
        string? Author,
        decimal? Percent,
        int? PagesRead,
        int? TotalPages,
        DateTime? LastReadAt,
        string? CoverUrl,
        string? Url)
    {
        public static CurrentBookResponse Of(LibraryEntry entry, CatalogBook? book, ReadingTotals totals, DateTimeOffset? lastReadAt)
        {
            var length = entry.EffectivePageCount(book?.TotalPages);

            // Amount read stops at the end of the Book, as it does on the shelf.
            var pages = totals.In(TrackingMethod.Pages, length) is { } read
                ? (int)Math.Round(Math.Min(read, length ?? read), MidpointRounding.AwayFromZero)
                : (int?)null;

            return new CurrentBookResponse(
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

    private sealed record DayResponse(DateOnly Date, int Minutes, int Pages)
    {
        public static DayResponse Of(ReadingByDay days, DateOnly day) => new(day, days.MinutesOn(day), days.PagesOn(day));
    }

    /// <summary>Only the year's is something a Reader can set; the daily ones are there for when they can be.</summary>
    private sealed record GoalResponse(int? DailyMinutes, int? DailyPages, int? YearlyBooks);

    private sealed record StreakResponse(int Current, int Best);

    private sealed record YearResponse(int BooksFinished);

    private sealed record FinishedResponse(string? Title, string? Author, DateOnly FinishedAt)
    {
        public static FinishedResponse Of(LibraryEntry entry, CatalogBook? book) =>
            new(book?.Title, AuthorOf(book), entry.FinishedOn!.Value);
    }
}
