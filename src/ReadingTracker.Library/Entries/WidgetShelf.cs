using ReadingTracker.Library.Catalog;

namespace ReadingTracker.Library.Entries;

/// <summary>What of a Reader's shelf a widget shows: the Book being read, those finished last, and all the reading.</summary>
/// <param name="Current">The Book being read most recently; null when none is.</param>
/// <param name="LastReadAt">When <paramref name="Current"/> was last read, if it has been.</param>
/// <param name="Finished">Newest first. One finished on a day nobody knows has no place in the order.</param>
public sealed record WidgetShelf(
    LibraryEntry? Current,
    DateTimeOffset? LastReadAt,
    IReadOnlyList<LibraryEntry> Finished,
    IReadOnlyList<SessionOnEntry> Sessions)
{
    private const int FinishedShown = 5;

    /// <param name="entries">Newest first, which settles what is current on a shelf where nothing has been read yet.</param>
    /// <param name="now">
    /// Nothing dated later says what was read last: a mistyped year, or a device with its clock
    /// wrong, would otherwise keep its Book current until that day came.
    /// </param>
    public static WidgetShelf Of(IReadOnlyList<LibraryEntry> entries, IReadOnlyList<SessionOnEntry> sessions, DateTimeOffset now)
    {
        var lastSession = sessions
            .Where(read => read.Session.OccurredAt <= now)
            .GroupBy(read => read.EntryId)
            .ToDictionary(read => read.Key, read => (DateTimeOffset?)read.Max(session => session.Session.OccurredAt));

        // A Bookmark report says the reader was there even when it made no session.
        var (current, lastReadAt) = entries
            .Where(entry => entry.Status == ReadingStatus.Reading)
            .Select(entry => (Entry: entry, LastReadAt: Later(
                lastSession.GetValueOrDefault(entry.Id),
                entry.BookmarkReportedAt <= now ? entry.BookmarkReportedAt : null)))
            .OrderByDescending(reading => reading.LastReadAt ?? DateTimeOffset.MinValue)
            .FirstOrDefault();

        return new WidgetShelf(
            current,
            lastReadAt,
            [.. entries
                .Where(entry => entry is { Status: ReadingStatus.Finished, FinishedOn: not null })
                .OrderByDescending(entry => entry.FinishedOn)
                .Take(FinishedShown)],
            sessions);
    }

    /// <summary>
    /// The Books something is said about: the ones named, and the ones read lately enough for their
    /// length to turn percent into the pages shown. Two days over, for the timezone and a session
    /// that began before the first day shown.
    /// </summary>
    public IReadOnlyCollection<Guid> BooksNeeded(DateTimeOffset now) =>
        [.. Sessions
            .Where(read => read.Session.OccurredAt > now.AddDays(-WidgetFigures.DaysShown - 2))
            .Select(read => read.BookId)
            .Concat(Finished.Select(entry => entry.BookId))
            .Concat(Current is null ? [] : [Current.BookId])
            .Distinct()];

    public ReadingByDay Days(IReadOnlyDictionary<Guid, CatalogBook> books, DateTimeOffset now, TimeZoneInfo zone) =>
        new(
            Sessions.Select(read => new Stretch(
                read.Session.OccurredAt,
                read.Session.DurationMinutes ?? 0,
                read.PagesRead(books.GetValueOrDefault(read.BookId)?.TotalPages) ?? 0m,
                read.Session.Source == SessionSource.Device)),
            now,
            zone);

    /// <summary>Everything read of the current Book.</summary>
    public ReadingTotals CurrentTotals =>
        Sessions
            .Where(read => read.EntryId == Current?.Id)
            .Aggregate(ReadingTotals.Nothing, (totals, read) => totals.Plus(read.Session.Amount, read.Session.Unit));

    private static DateTimeOffset? Later(DateTimeOffset? one, DateTimeOffset? other) =>
        one is null || other > one ? other : one;
}
