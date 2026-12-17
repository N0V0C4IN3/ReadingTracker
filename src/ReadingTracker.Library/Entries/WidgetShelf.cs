using ReadingTracker.Library.Catalog;

namespace ReadingTracker.Library.Entries;

/// <summary>What of a Reader's shelf a widget shows: the Books being read, those finished last, and all the reading.</summary>
/// <param name="Reading">Most recently read first, so the first is the current one.</param>
/// <param name="Finished">Newest first. One finished on a day nobody knows has no place in the order.</param>
public sealed record WidgetShelf(
    IReadOnlyList<WidgetShelf.BeingRead> Reading,
    IReadOnlyList<LibraryEntry> Finished,
    IReadOnlyList<SessionOnEntry> Sessions)
{
    private const int ReadingShown = 3;
    private const int FinishedShown = 5;

    /// <param name="entries">Newest first, which settles the order of Books not read yet.</param>
    /// <param name="now">
    /// Nothing dated later says what was read last: a mistyped year, or a device with its clock
    /// wrong, would otherwise keep its Book first until that day came.
    /// </param>
    public static WidgetShelf Of(IReadOnlyList<LibraryEntry> entries, IReadOnlyList<SessionOnEntry> sessions, DateTimeOffset now)
    {
        var lastSession = sessions
            .Where(read => read.Session.OccurredAt <= now)
            .GroupBy(read => read.EntryId)
            .ToDictionary(read => read.Key, read => (DateTimeOffset?)read.Max(session => session.Session.OccurredAt));

        // A Bookmark report says the reader was there even when it made no session.
        var reading = entries
            .Where(entry => entry.Status == ReadingStatus.Reading)
            .Select(entry => new BeingRead(entry, Later(
                lastSession.GetValueOrDefault(entry.Id),
                entry.BookmarkReportedAt <= now ? entry.BookmarkReportedAt : null)))
            .OrderByDescending(read => read.LastReadAt ?? DateTimeOffset.MinValue)
            .Take(ReadingShown);

        return new WidgetShelf(
            [.. reading],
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
            .Concat(Reading.Select(read => read.Entry.BookId))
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

    /// <summary>Everything read of one Book on the shelf.</summary>
    public ReadingTotals TotalsOf(Guid entryId) =>
        Sessions
            .Where(read => read.EntryId == entryId)
            .Aggregate(ReadingTotals.Nothing, (totals, read) => totals.Plus(read.Session.Amount, read.Session.Unit));

    private static DateTimeOffset? Later(DateTimeOffset? one, DateTimeOffset? other) =>
        one is null || other > one ? other : one;

    /// <param name="LastReadAt">Null when it has not been read yet.</param>
    public sealed record BeingRead(LibraryEntry Entry, DateTimeOffset? LastReadAt);
}
