using System.Globalization;

namespace ReadingTracker.Web.Services;

/// <summary>How the page writes the numbers Library hands it.</summary>
public static class Figures
{
    /// <summary>A whole number as itself, and anything else to one decimal: "12", "12.5", never "12.0".</summary>
    public static string Trim(decimal value) =>
        value == decimal.Truncate(value) ? decimal.Truncate(value).ToString() : value.ToString("0.#");

    /// <summary>
    /// Pages to the nearest whole one — "1 page", "12 pages" — and a sliver of one, a tenth of a
    /// percent of a long book say, as "under a page" rather than "0 pages".
    /// </summary>
    public static string Pages(decimal pages)
    {
        var whole = Math.Round(pages, MidpointRounding.AwayFromZero);
        return whole switch
        {
            0m when pages > 0m => "under a page",
            1m => "1 page",
            _ => $"{Whole(whole)} pages",
        };
    }

    /// <summary>A large figure to the nearest whole one, with its thousands apart as English has them: "6,213".</summary>
    public static string Whole(decimal value) => Math.Round(value, MidpointRounding.AwayFromZero).ToString("N0", CultureInfo.InvariantCulture);

    public static string Days(int days) => days == 1 ? "1 day" : $"{days} days";

    /// <summary>What a book's percentage comes to in pages, or why there is none: "120 of 300 pages", "All 300 pages".</summary>
    public static string PagesOf(LibraryEntry entry) => entry switch
    {
        { Status: "Finished", EffectivePageCount: { } count } => $"All {count} pages",
        { Status: "Finished" } => "All of it",
        { AmountRead: AmountRead.NeedsPageCount } => "Set a page count to total this up",
        { AmountRead.PagesRead: { } read, EffectivePageCount: { } count } => $"{Trim(read)} of {count} pages",
        { AmountRead.PagesRead: { } read } => $"{Trim(read)} pages read",
        _ => "read",
    };

    /// <summary>
    /// The big card's one line for the pages read and the place the e-reader last gave (Bookmark):
    /// "186 of 490 pages, from your e-reader today" where the two agree, and both of them where they do
    /// not, "186 of 490 pages · e-reader at 52% on 3 May". Null with neither to say.
    /// </summary>
    public static string? ReadSoFar(LibraryEntry entry, DateTimeOffset now)
    {
        var read = entry.AmountRead.PagesRead is null ? null : PagesOf(entry);

        if (entry.Bookmark is not { } mark)
        {
            return read;
        }

        var today = DateOnly.FromDateTime(now.DateTime);
        var day = DateOnly.FromDateTime(mark.ReportedAt.ToOffset(now.Offset).DateTime);
        var when = day == today ? "today" : $"on {Day(day, today)}";

        return entry.AmountRead.PercentComplete is { } percent && Math.Abs(percent - mark.Percent) <= 1
            ? $"{read ?? "Read"}, from your e-reader {when}"
            : $"{(read is null ? "" : $"{read} · ")}e-reader at {Trim(mark.Percent)}% {when}";
    }

    /// <summary>A rate of pages a day: under ten it keeps a decimal, since 3.5 a day is a real difference from 3, and past it rounds.</summary>
    public static string Rate(decimal pagesADay) =>
        pagesADay < 10 ? pagesADay.ToString("0.#") : Math.Round(pagesADay).ToString("0");

    /// <summary>A day: today by name, this year's without the year, and the year only when it is another one.</summary>
    public static string Day(DateOnly day, DateOnly today) =>
        day == today ? "Today" : day.Year == today.Year ? day.ToString("d MMM") : day.ToString("d MMM yyyy");

    /// <summary>
    /// How long ago, in the coarse terms a shelf needs — "today", "yesterday", "5 days ago",
    /// "3 weeks ago", "1 month ago", "11 months ago", "1 year ago". Whole elapsed days rather
    /// than calendar days, and never negative: a browser clock a little behind the server's says
    /// "today", not "in 2 days". Weeks stop at six, where months begin, and months stop at eleven,
    /// so no span reads as more than the unit above it would call it.
    /// </summary>
    public static string Ago(DateTimeOffset since, DateTimeOffset now)
    {
        var days = Math.Max(0, (int)(now - since).TotalDays);

        return days switch
        {
            0 => "today",
            1 => "yesterday",
            < 14 => $"{days} days ago",
            < 42 => $"{days / 7} weeks ago",
            < 365 => Months(Math.Min(11, days / 30)),
            _ => days / 365 == 1 ? "1 year ago" : $"{days / 365} years ago",
        };

        static string Months(int months) => months == 1 ? "1 month ago" : $"{months} months ago";
    }

    /// <summary>
    /// What a shelf can say about a book not yet begun: its length, where anyone knows it, and
    /// when it went on the shelf — "387 pages · added 3 weeks ago", or "Added 3 weeks ago".
    /// </summary>
    public static string Added(int? pages, DateTimeOffset addedAt, DateTimeOffset now)
    {
        var when = Ago(addedAt, now);

        return pages is > 0 ? $"{Pages(pages.Value)} · added {when}" : $"Added {when}";
    }

    /// <summary>"45 min", "2 h", "1 h 20 min".</summary>
    public static string Duration(int minutes) =>
        minutes < 60 ? $"{minutes} min" : minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60} min";
}
