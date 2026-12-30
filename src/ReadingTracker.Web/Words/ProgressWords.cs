using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>
/// How far a book is read: its bar, the figures beside it and the pages a day under them. A word that
/// stands beside a figure is given it, since Ukrainian has several; null is one that is not known yet.
/// </summary>
public static class ProgressWords
{
    public static string HowMuchRead => Say("How much of this book you have read", "Скільки цієї книги ви прочитали");
    public static string Read => Say("Read", "Прочитано");
    public static string Finished => Say("Finished", "Прочитано");
    public static string NotStarted => Say("Not started", "Ще не почато");
    public static string SetPageCount => Say("Set a page count to total this up", "Вкажіть кількість сторінок, щоб бачити підсумок");

    /// <summary>After the number.</summary>
    public static string PagesRead(decimal read) => Say("pages read", $"{Noun.Page.After(read)} прочитано");
    public static string PagesReadOf(decimal read, int? of) => of is { } total
        ? Say($"{Figures.Trim(read)} of {total} pages", $"{Figures.Trim(read)} з {Noun.Page.CountOf(total)}")
        : Say($"{Figures.Trim(read)} pages read", $"{Noun.Page.CountAfter(read)} прочитано");

    /// <summary>The place an e-reader last gave: "On your device: [52%]".</summary>
    public static Phrase OnYourDevice(decimal percent) => new(Say("On your device: ", "На вашому пристрої: "), $"{Figures.Trim(percent)}%");

    // Under or over a figure.
    public static string PagesLeft(decimal left) => Say(
        "pages left",
        Ukrainian.By(left, "сторінка залишилася", "сторінки залишилися", "сторінок залишилося"));
    public static string PagesADay(decimal? rate) => Say("pages a day", $"{Noun.Page.For(rate is { } pages ? Figures.RateWritten(pages) : 0)} на день");
    public static string DaysRead(int? days) => Say(days == 1 ? "day read" : "days read", $"{Noun.Day.For(days ?? 0)} читання");
    public static string DoneAtThisPace => Say("done at this pace", "дочитаєте");
    public static string FinishAtThisPace => Say("finish at this pace", "дочитаєте");
    public static string FinishDate => Say("finish date", "дата завершення");
    public static string FinishedOn => Say("finished", "прочитано");
    public static string AmountRead => Say("read", "прочитано");
    public static string AllPages(int pages) => Say($"all {pages} pages", $"{pages} з {Noun.Page.CountOf(pages)}");
    public static string NothingLoggedYet => Say("nothing logged yet", "записів ще немає");
    public static string NeedsPageCount => Say("set a page count", "вкажіть кількість сторінок");
    public static string NoPageCount => Say("no page count", "кількість сторінок невідома");

    // Pages a day.
    public static string PagesADayChart => Say("Pages a day", "Сторінок за день");
    public static string LastThreeWeeks => Say("last three weeks", "останні три тижні");
    public static string DayInChart(string day, decimal pages) => pages > 0 ? $"{day} · {Figures.Much(pages, "Pages")}" : $"{day} · {Say("nothing", "нічого")}";
    public static string NothingInThreeWeeks => Say("Nothing logged in the last three weeks.", "За останні три тижні записів немає.");
    public static string LeftOut(int sessions) => Say(
        sessions == 1
            ? "One session logged in percent is left out: set a page count to include it."
            : $"{sessions} sessions logged in percent are left out: set a page count to include them.",
        $"Без урахування записів у відсотках ({sessions}): вкажіть кількість сторінок, щоб їх додати.");

    /// <summary>The chart, for a reader who cannot see it.</summary>
    public static string ChartInWords(decimal total, int days, decimal most) => days == 0
        ? Say("No pages read in the last three weeks.", "За останні три тижні не прочитано жодної сторінки.")
        : Say(
            $"About {Math.Round(total)} pages read over {Figures.Days(days)} in the last three weeks, at most {Math.Round(most)} in a day.",
            $"Близько {Noun.Page.CountOf(Math.Round(total))} за {Noun.Day.CountAfter(days)} протягом останніх трьох тижнів, щонайбільше {Math.Round(most)} за день.");
}
