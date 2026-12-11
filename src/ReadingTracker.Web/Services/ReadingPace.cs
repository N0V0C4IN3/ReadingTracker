namespace ReadingTracker.Web.Services;

/// <summary>Why a pace figure is withheld. Each is a short reason the stripe says in place of the figure.</summary>
public enum PaceGap
{
    /// <summary>Nothing logged, so there is no reading to measure.</summary>
    NotStarted,

    /// <summary>Reading began today: a rate needs a day to have passed.</summary>
    StartedToday,

    /// <summary>No page count anywhere, so nothing to measure against or count down to.</summary>
    NoPageCount,

    /// <summary>The book is finished; there is nothing left to forecast.</summary>
    Finished,

    /// <summary>The book was finished on a day nobody knows, so its pace cannot be said.</summary>
    DayUnknown,
}

/// <summary>
/// How a reader's reading of one book adds up over time: when it started, on how many days it
/// was read, how fast it goes, and when it will be done at that speed. A pure calculation from
/// the LibraryEntry and its ReadingSessions, for the stripe on the Book page.
///
/// Every figure is given only when it means something: pages a day needs a known length and at
/// least one calendar day gone; the forecast needs that and a book not yet finished. A finished
/// book's rate is frozen at Finished on. A book tracked in percent is measured in pages too,
/// from what each session came to in pages, so its pace reads like any other book's.
///
/// Days read and the rate count days differently on purpose. Days read is what was logged, so it
/// never grows on its own. The rate is the reader's pace through the calendar, so it divides by
/// every day since the first session: 300 pages on three days of a month is 10 a day, not 100.
/// </summary>
/// <param name="Started">The day of the earliest session; null when there is none.</param>
/// <param name="DaysRead">The distinct days, in the reader's zone, with at least one session; null when nothing is logged.</param>
/// <param name="PagesRead">The amount read, when it is said in pages; null for a book tracked in percent, whose figure is its percent.</param>
/// <param name="PageCount">The effective page count, when there is one.</param>
/// <param name="PagesADay">The rate, or null with <paramref name="NoRateBecause"/> saying why.</param>
/// <param name="FinishOn">The forecast, or null with <paramref name="NoForecastBecause"/> saying why.</param>
public sealed record ReadingPace(
    DateOnly? Started,
    int? DaysRead,
    decimal? PagesRead,
    int? PageCount,
    decimal? PagesADay,
    PaceGap? NoRateBecause,
    DateOnly? FinishOn,
    PaceGap? NoForecastBecause)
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
            return new ReadingPace(
                null, null, pagesRead, pageCount,
                null, PaceGap.NotStarted, null, finished ? PaceGap.Finished : PaceGap.NotStarted);
        }

        var started = sessions.Min(session => ReaderDays.Of(session.OccurredAt, zone));
        var daysRead = SessionDays.Count(sessions, zone);

        // A book finished on a day nobody knows is measured to no day: not to today, which would
        // stretch a book read years ago over all the time since. No span, so no rate.
        if (finished && entry.FinishedOn is null)
        {
            var why = entry.AmountRead is AmountRead.NotStarted ? PaceGap.NotStarted : PaceGap.DayUnknown;
            return new ReadingPace(started, daysRead, pagesRead, pageCount, null, why, null, PaceGap.Finished);
        }

        var measuredTo = finished && entry.FinishedOn is { } finishedOn ? finishedOn : today;
        var daysGone = Math.Max(0, measuredTo.DayNumber - started.DayNumber);
        var calendarDays = Math.Max(1, daysGone);

        var pagesSoFar = pagesRead ?? PagesOf(sessions, pageCount);
        var noRate = NoRate(entry, pagesSoFar, pageCount, daysGone, finished);
        var pagesADay = noRate is null ? pagesSoFar!.Value / calendarDays : (decimal?)null;

        var noForecast = finished ? PaceGap.Finished : noRate;
        var finishOn = noForecast is null ? Forecast(today, pagesSoFar!.Value, pageCount!.Value, pagesADay!.Value) : (DateOnly?)null;

        return new ReadingPace(started, daysRead, pagesRead, pageCount, pagesADay, noRate, finishOn, noForecast);
    }

    private static PaceGap? NoRate(LibraryEntry entry, decimal? pagesRead, int? pageCount, int daysGone, bool finished)
    {
        if (entry.AmountRead is AmountRead.NotStarted)
        {
            return PaceGap.NotStarted;
        }

        if (pagesRead is null || pageCount is null)
        {
            return PaceGap.NoPageCount;
        }

        // A finished book's rate is frozen over the days it took, one at the least; an open
        // book started today has no rate yet, because "everything so far in no time" is not one.
        return daysGone == 0 && !finished ? PaceGap.StartedToday : null;
    }

    /// <summary>
    /// What the sessions come to in pages, for a book whose amount read is said in percent:
    /// Library has already worked each one out from the page count. Stopped at the whole book, as
    /// the amount read is. Null without a length, when no session has pages to say.
    /// </summary>
    private static decimal? PagesOf(IReadOnlyList<ReadingSessionView> sessions, int? pageCount) =>
        pageCount is { } whole && sessions.All(session => session.Pages is not null)
            ? Math.Min(sessions.Sum(session => session.Pages!.Value), whole)
            : null;

    /// <summary>
    /// Today plus the days the rest will take at this rate, rounded up: a book that needs two
    /// and a bit more days is done on the third. A book already read to the end is done today.
    /// </summary>
    private static DateOnly Forecast(DateOnly today, decimal pagesRead, int pageCount, decimal pagesADay)
    {
        var remaining = Math.Max(0, pageCount - pagesRead);
        var days = (int)Math.Ceiling(remaining / pagesADay);

        return today.AddDays(days);
    }
}
