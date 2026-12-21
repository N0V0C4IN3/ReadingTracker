namespace ReadingTracker.Library.Entries;

/// <summary>
/// Expresses a position recorded in one TrackingMethod in terms of the other. This is what
/// lets a reader change how they track a book without anything they logged being rewritten:
/// past ReadingSessions keep their own unit and are converted only on the way out.
/// </summary>
public static class UnitConversion
{
    /// <summary>
    /// Converts <paramref name="position"/> from <paramref name="from"/> to <paramref name="to"/>.
    /// Null when the two differ and nobody knows how long the book is: there is no honest
    /// answer, and a made-up one would tell the reader they are somewhere they are not.
    /// </summary>
    public static decimal? Convert(decimal position, TrackingMethod from, TrackingMethod to, int? totalPages)
    {
        if (from == to)
        {
            return position;
        }

        if (totalPages is not > 0)
        {
            return null;
        }

        // Both directions round: a conversion is an approximation of where the reader is, and
        // handing back 49.645390070921985% is noise rather than precision. A percentage the
        // reader typed themselves is never converted, so their own precision survives.
        return to switch
        {
            TrackingMethod.Percentage => Math.Round(position * 100m / totalPages.Value, 1, MidpointRounding.AwayFromZero),

            // A reader is on a page, rather than four fifths of the way into one.
            _ => Math.Round(position * totalPages.Value / 100m, MidpointRounding.AwayFromZero),
        };
    }

    /// <summary>
    /// How many pages a stretch of reading came to, unrounded: these are added up — a day's
    /// sittings, a year's days — and rounding each one first would lose the small ones a device
    /// reports, a tenth of a percent at a time, to nothing. Null for percent of a book whose
    /// length nobody knows.
    /// </summary>
    public static decimal? PagesRead(decimal amount, TrackingMethod unit, int? totalPages) =>
        unit switch
        {
            TrackingMethod.Pages => amount,
            _ when totalPages is > 0 => amount * totalPages.Value / 100m,
            _ => null,
        };

    /// <summary>Pages as a whole number. An amount has no upper limit, so one past what an int holds stops there.</summary>
    public static int WholePages(decimal pages) =>
        (int)Math.Min(Math.Round(pages, MidpointRounding.AwayFromZero), int.MaxValue);
}
