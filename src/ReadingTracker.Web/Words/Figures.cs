using System.Globalization;
using System.Text.RegularExpressions;
using ReadingTracker.Web.Services;
using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>How the page writes the numbers Library hands it.</summary>
public static partial class Figures
{
    /// <summary>A whole number as itself, and anything else to one decimal: "12", "12.5" (in Ukrainian "12,5"), never "12.0".</summary>
    public static string Trim(decimal value) =>
        value == decimal.Truncate(value) ? decimal.Truncate(value).ToString("0", Dates.Culture) : value.ToString("0.#", Dates.Culture);

    /// <summary>A number put in a field for the reader to change: "12.25", "12,25", and no thousands apart.</summary>
    public static string InField(decimal value) => value.ToString("0.##", Dates.Culture);

    /// <summary>A number as the reader typed it, with a point or a comma in either language, or null when it is none.</summary>
    public static decimal? Typed(string? text) =>
        decimal.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>
    /// The same for pages, where three digits after a mark are thousands, as nobody counts a page in
    /// thousandths: "1,234", "1.234" and "1 234" are all 1234, and "12,5" is still twelve and a half.
    /// </summary>
    public static decimal? TypedPages(string? text) =>
        Typed(text is not null && Thousands().IsMatch(text) ? NotDigits().Replace(text, "") : text);

    [GeneratedRegex(@"^\s*[1-9]\d{0,2}([.,\s]\d{3})+\s*$")]
    private static partial Regex Thousands();

    [GeneratedRegex(@"\D")]
    private static partial Regex NotDigits();

    /// <summary>
    /// Pages to the nearest whole one — "1 page", "12 pages" — and a sliver of one, a tenth of a
    /// percent of a long book say, as "under a page" rather than "0 pages".
    /// </summary>
    public static string Pages(decimal pages)
    {
        var whole = Math.Round(pages, MidpointRounding.AwayFromZero);
        return whole switch
        {
            0m when pages > 0m => Say("under a page", "менше сторінки"),
            1m => Say("1 page", "1 сторінка"),
            _ => Say($"{Whole(whole)} pages", $"{Whole(whole)} {Noun.Page.For(whole)}"),
        };
    }

    /// <summary>A large figure to the nearest whole one, with its thousands apart: "6,213", in Ukrainian "6 213".</summary>
    public static string Whole(decimal value) => Math.Round(value, MidpointRounding.AwayFromZero).ToString("N0", Dates.Culture);

    /// <summary>An amount as it was logged, in the unit it was logged in: "36 pages", "1 page", "12%".</summary>
    public static string Much(decimal amount, string unit) =>
        unit == "Percentage" ? $"{Trim(amount)}%" : Say($"{Trim(amount)} {(amount == 1 ? "page" : "pages")}", Noun.Page.Count(amount));

    /// <summary>The same after a verb, which Ukrainian has another form for: "Записати [1 сторінку]".</summary>
    public static string MuchAfter(decimal amount, string unit) =>
        unit == "Percentage" ? Much(amount, unit) : Say(Much(amount, unit), Noun.Page.CountAfter(amount));

    public static string Books(int books) => Say(books == 1 ? "1 book" : $"{books} books", Noun.Book.Count(books));

    public static string Days(int days) => Say(days == 1 ? "1 day" : $"{days} days", Noun.Day.Count(days));

    /// <summary>What a book's percentage comes to in pages, or why there is none: "120 of 300 pages", "All 300 pages".</summary>
    public static string PagesOf(LibraryEntry entry) => entry switch
    {
        { Status: "Finished", EffectivePageCount: { } count } => Say($"All {count} pages", $"{count} з {Noun.Page.CountOf(count)}"),
        { Status: "Finished" } => Say("All of it", "Уся книга"),
        { AmountRead: AmountRead.NeedsPageCount } => ProgressWords.SetPageCount,
        { AmountRead.PagesRead: { } read, EffectivePageCount: { } count } => ProgressWords.PagesReadOf(read, count),
        { AmountRead.PagesRead: { } read } => ProgressWords.PagesReadOf(read, null),
        _ => ProgressWords.AmountRead,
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
        var when = day == today ? Say("today", "сьогодні") : Say($"on {Day(day, today)}", Day(day, today));

        return entry.AmountRead.PercentComplete is { } percent && Math.Abs(percent - mark.Percent) <= 1
            ? $"{read ?? ProgressWords.Read}, {Say($"from your e-reader {when}", $"читалка повідомила {when}")}"
            : $"{(read is null ? "" : $"{read} · ")}{Say($"e-reader at {Trim(mark.Percent)}% {when}", $"читалка на {Trim(mark.Percent)}% {when}")}";
    }

    /// <summary>A rate of pages a day: under ten it keeps a decimal, since 3.5 a day is a real difference from 3, and past it rounds.</summary>
    public static string Rate(decimal pagesADay) => Trim(RateWritten(pagesADay));

    /// <summary>The number <see cref="Rate"/> writes, which is the one the word beside it goes by.</summary>
    public static decimal RateWritten(decimal pagesADay) =>
        pagesADay < 10 ? Math.Round(pagesADay, 1, MidpointRounding.AwayFromZero) : Math.Round(pagesADay);

    /// <summary>A day: today by name, this year's without the year, and the year only when it is another one.</summary>
    public static string Day(DateOnly day, DateOnly today) =>
        day == today ? CommonWords.Today : Dates.Brief(day, today);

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
            0 => Say("today", "сьогодні"),
            1 => Say("yesterday", "вчора"),
            < 14 => Say($"{days} days ago", $"{Noun.Day.Count(days)} тому"),
            < 42 => Say($"{days / 7} weeks ago", $"{Noun.Week.Count(days / 7)} тому"),
            < 365 => Months(Math.Min(11, days / 30)),
            _ => Years(days / 365),
        };

        static string Months(int months) => months == 1 ? Say("1 month ago", "місяць тому") : Say($"{months} months ago", $"{Noun.Month.Count(months)} тому");
        static string Years(int years) => years == 1 ? Say("1 year ago", "рік тому") : Say($"{years} years ago", $"{Noun.Year.Count(years)} тому");
    }

    /// <summary>
    /// What a shelf can say about a book not yet begun: its length, where anyone knows it, and
    /// when it went on the shelf — "387 pages · added 3 weeks ago", or "Added 3 weeks ago".
    /// </summary>
    public static string Added(int? pages, DateTimeOffset addedAt, DateTimeOffset now)
    {
        var when = Ago(addedAt, now);

        return pages is > 0 ? Say($"{Pages(pages.Value)} · added {when}", $"{Pages(pages.Value)} · додано {when}") : Say($"Added {when}", $"Додано {when}");
    }

    /// <summary>"45 min", "2 h", "1 h 20 min".</summary>
    public static string Duration(int minutes)
    {
        var (h, min) = Say(("h", "min"), ("год", "хв"));

        return minutes < 60 ? $"{minutes} {min}" : minutes % 60 == 0 ? $"{minutes / 60} {h}" : $"{minutes / 60} {h} {minutes % 60} {min}";
    }
}
