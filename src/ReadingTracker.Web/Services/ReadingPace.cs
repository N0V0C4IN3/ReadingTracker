namespace ReadingTracker.Web.Services;

/// <summary>
/// How a reader's reading of one book adds up over time: when it started, on how many days it
/// was read, how fast it goes, and when it will be done at that speed. A pure calculation from
/// the LibraryEntry and its ReadingSessions, for the stripe on the Book page.
///
/// Every figure is given only when it means something: pages a day needs a known length and at
/// least one calendar day gone; the forecast needs that, a book not yet finished, and a day the
/// calendar has (it ends with the year 9999). A finished
/// book's rate is frozen at Finished on. A book tracked in percent is measured in pages too,
/// as its share of the page count, so its pace reads like any other book's.
///
/// Days read and the rate count days differently on purpose. Days read is what was logged, so it
/// never grows on its own. The rate is the reader's pace through the calendar, so it divides by
/// every day since the first session: 300 pages on three days of a month is 10 a day, not 100.
/// </summary>
/// <param name="Started">The day of the earliest session; null when there is none.</param>
/// <param name="DaysRead">The distinct days, in the reader's zone, with at least one session; null when nothing is logged.</param>
/// <param name="PagesRead">The amount read, when it is said in pages; null when it is said in percent, or cannot be said, or nothing is logged.</param>
/// <param name="PageCount">The effective page count, when there is one.</param>
/// <param name="PagesADay">The rate; null while it cannot be given.</param>
/// <param name="FinishOn">The forecast; null while it cannot be given, and for a finished book.</param>
public sealed record ReadingPace(
    DateOnly? Started,
    int? DaysRead,
    decimal? PagesRead,
    int? PageCount,
    decimal? PagesADay,
    DateOnly? FinishOn)
{
    /// <summary>
    /// No session at all: no days read and no rate, nor a forecast for a book still open, and none
    /// of them comes back until something is logged.
    /// </summary>
    public bool NothingLogged => Started is null;

    /// <summary>
    /// Works the pace out as of <paramref name="today"/>, with session days taken in
    /// <paramref name="zone"/> — the reader's, since a session logged at 23:30 is that day's
    /// reading to them, whatever UTC says.
    /// </summary>
    public static ReadingPace Of(
        LibraryEntry entry,
        IReadOnlyList<ReadingSessionView> sessions,
        DateOnly today,
        TimeZoneInfo zone)
    {
        var finished = entry.Status == "Finished";
        var pagesRead = entry.AmountRead.PagesRead;
        var pageCount = entry.EffectivePageCount;

        // Nothing logged: nothing to count or measure, whatever the status, and the day the book
        // was added is not a day it was read.
        if (sessions.Count == 0)
        {
            return new ReadingPace(null, null, pagesRead, pageCount, null, null);
        }

        var started = sessions.Min(session => ReaderDays.Of(session.OccurredAt, zone));
        var daysRead = SessionDays.Count(sessions, zone);

        // A book finished on a day nobody knows is measured to no day: not to today, which would
        // stretch a book read years ago over all the time since. No span, so no rate.
        if (finished && entry.FinishedOn is null)
        {
            return new ReadingPace(started, daysRead, pagesRead, pageCount, null, null);
        }

        var measuredTo = finished && entry.FinishedOn is { } finishedOn ? finishedOn : today;
        var daysGone = Math.Max(0, measuredTo.DayNumber - started.DayNumber);
        var calendarDays = Math.Max(1, daysGone);

        var pagesSoFar = entry.AmountRead.PagesOf(pageCount);

        // A rate needs something read and a page count to measure it in pages. A finished book's
        // rate is frozen over the days it took, one at the least; an open book started today has
        // no rate yet, because "everything so far in no time" is not one.
        if (entry.AmountRead is AmountRead.NotStarted
            || pagesSoFar is not { } soFar
            || pageCount is not { } count
            || (daysGone == 0 && !finished))
        {
            return new ReadingPace(started, daysRead, pagesRead, pageCount, null, null);
        }

        var pagesADay = soFar / calendarDays;
        var finishOn = finished ? null : Forecast(today, soFar, count, pagesADay);

        return new ReadingPace(started, daysRead, pagesRead, pageCount, pagesADay, finishOn);
    }

    /// <summary>
    /// Today plus the days the rest will take at this rate, rounded up: a book that needs two
    /// and a bit more days is done on the third. A book already read to the end is done today. Null
    /// past the last day a date can be, which a mistyped page count reaches.
    /// </summary>
    private static DateOnly? Forecast(DateOnly today, decimal pagesRead, int pageCount, decimal pagesADay)
    {
        var remaining = Math.Max(0, pageCount - pagesRead);
        var days = Math.Ceiling(remaining / pagesADay);

        return days > DateOnly.MaxValue.DayNumber - today.DayNumber ? null : today.AddDays((int)days);
    }
}
