namespace ReadingTracker.Library.Entries;

public static class Progress
{
    /// <summary>
    /// Works out how much of a book a reader has read by adding up their sessions. Returns null
    /// when they have not read anything yet — no sessions means no total, which is different
    /// from having read none of it.
    /// </summary>
    public static ReadingProgress? Of(ReadingTotals totals, TrackingMethod method, int? totalPages)
    {
        if (!totals.Any)
        {
            return null;
        }

        // Shown in the method the reader now tracks by where that can be worked out...
        if (totals.In(method, totalPages) is { } inTheirMethod)
        {
            return Reached(inTheirMethod, method, totalPages);
        }

        // ...and otherwise in the unit they actually logged, never in one we had to guess at. Only
        // one unit can be in play here: a total in both is what needed the page count in the first
        // place.
        var logged = totals.Pages > 0m ? TrackingMethod.Pages : TrackingMethod.Percentage;

        if (totals.In(logged, totalPages) is { } asLogged)
        {
            return Reached(asLogged, logged, totalPages);
        }

        // Pages and percentages both logged, and no page count to add them up with. Saying "you
        // have read 40" of a total that is really 40 pages *and* 20% would be a smaller number
        // than the reader's own reading, which is worse than admitting we cannot say.
        return new ReadingProgress(null, null, null);
    }

    /// <summary>
    /// How much of the book a reader has read, as a percentage. Never past the whole book, which
    /// is where the total shown stops too. Null when it cannot be said as a percentage: pages
    /// logged and no page count known.
    /// </summary>
    public static decimal? AsPercent(ReadingTotals totals, int? totalPages) =>
        totals.In(TrackingMethod.Percentage, totalPages) is { } read
            ? Capped(read, TrackingMethod.Percentage, totalPages)
            : null;

    /// <summary>
    /// The same to one decimal, for a display with room for it. Rounding is held off the two ends
    /// as the whole percent's is (<see cref="WholePercent"/>): 100 means the whole book.
    /// </summary>
    public static decimal? ToOneDecimal(ReadingTotals totals, int? totalPages)
    {
        if (totals.Pages > 0m && totalPages is not > 0)
        {
            return null;
        }

        var exact = totals.Percent + (totalPages is > 0 ? Math.Min(totals.Pages, totalPages.Value) * 100m / totalPages.Value : 0m);

        return HeldOffTheEnds(exact, step: 0.1m);
    }

    /// <summary>
    /// What a device's report is measured against: the furthest point already counted, as a
    /// percent (ADR-0015). A book tracked in percent is measured against Amount read, so after a
    /// report Amount read is what the device said and paging back then reading on counts nothing
    /// twice; a re-read on the device records nothing until it passes it. A book tracked in pages
    /// is measured against the last Bookmark, or Amount read before there is one, so hand-logged
    /// reading is neither counted twice nor thrown away.
    ///
    /// Where Amount read cannot be put as a percent (pages logged against a book nobody knows the
    /// length of) the Bookmark stands in, then zero. For a book tracked in percent that is the old
    /// rule, which can count paging back twice; with no length anywhere, it is the best there is.
    /// </summary>
    public static decimal BookmarkBaseline(TrackingMethod method, decimal? previousBookmark, decimal? amountReadAsPercent) =>
        method is TrackingMethod.Percentage
            ? amountReadAsPercent ?? previousBookmark ?? 0m
            : previousBookmark ?? amountReadAsPercent ?? 0m;

    /// <summary>
    /// Whether <see cref="BookmarkBaseline"/> needs the book's length to come out right: when it
    /// is measured against Amount read (tracked in percent, or no Bookmark yet) and some of that
    /// was logged in pages, which only the length turns into a percent.
    /// </summary>
    public static bool BaselineNeedsLength(TrackingMethod method, decimal? previousBookmark, ReadingTotals totals) =>
        totals.Pages > 0m && (method is TrackingMethod.Percentage || previousBookmark is null);

    private static ReadingProgress Reached(decimal amountRead, TrackingMethod unit, int? totalPages)
    {
        var read = Capped(amountRead, unit, totalPages);

        return new ReadingProgress(read, unit, PercentComplete(read, unit, totalPages));
    }

    /// <summary>
    /// A total never further than the end of the book. A reader twenty pages from the end who
    /// logs forty has not read 320 pages of a 300-page book; they have read all of it, and
    /// probably want to be asked whether they have finished. What they typed stays on the record
    /// either way — only this derived total stops.
    ///
    /// Nothing stops when nobody knows how long the book is, because there is no end to stop at.
    /// </summary>
    private static decimal Capped(decimal amountRead, TrackingMethod unit, int? totalPages)
    {
        decimal? wholeBook = unit switch
        {
            TrackingMethod.Percentage => 100m,
            _ when totalPages is > 0 => totalPages,
            _ => null,
        };

        return wholeBook is { } whole && amountRead > whole ? whole : amountRead;
    }

    /// <summary>
    /// Null rather than zero when the book's length is unknown: "we don't know how far along
    /// you are" and "you are at the beginning" are different answers, and a progress bar
    /// should be able to tell them apart.
    /// </summary>
    private static int? PercentComplete(decimal amountRead, TrackingMethod unit, int? totalPages) =>
        unit switch
        {
            TrackingMethod.Percentage => WholePercent(amountRead),
            _ when totalPages is > 0 => WholePercent(amountRead * 100m / totalPages.Value),
            _ => null,
        };

    /// <summary>
    /// A whole percent, because nobody reads a book to two decimal places. Rounding is held
    /// off the two ends it would misreport: a reader with a page still to go is never shown
    /// 100%, and one who has read a little of a long book is never shown 0%.
    ///
    /// So 100 means the whole book and nothing less, which is what lets a client ask "have you
    /// finished?" on the strength of it without ever asking someone who has a chapter to go.
    /// </summary>
    private static int WholePercent(decimal exact) => (int)HeldOffTheEnds(exact, step: 1m);

    private static decimal HeldOffTheEnds(decimal exact, decimal step) => exact switch
    {
        <= 0m => 0m,
        >= 100m => 100m,
        _ => Math.Clamp(Math.Round(exact / step, MidpointRounding.AwayFromZero) * step, step, 100m - step),
    };
}
