using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>Logging reading, and the History it makes.</summary>
public static class LogWords
{
    public static string LogReading => Say("Log reading", "Записати читання");
    public static string StartReading => Say("Start reading", "Почати читати");

    public static string TrackBy => Say("Track by", "Рахувати");
    public static string Pages => Say("Pages", "Сторінки");
    public static string Percentage => Say("Percentage", "Відсотки");

    // Where the reader stopped.
    public static string StoppedAt => Say("Stopped at", "Зупинилися на");
    public static string OnePageBack => Say("One page back", "На сторінку назад");
    public static string OnePageOn => Say("One page on", "На сторінку вперед");
    public static string OnePercentBack => Say("One percent back", "На відсоток назад");
    public static string OnePercentOn => Say("One percent on", "На відсоток вперед");
    public static string Place(int stop, bool pages) => pages ? Say($"Page {stop}", $"Сторінка {stop}") : $"{stop}%";
    public static string Gain(int amount, bool pages) => $"+{Figures.Much(amount, pages ? "Pages" : "Percentage")}";
    public static string OfPages(int? total) => Say($"of {total} pages", $"з {Noun.Page.CountOf(total ?? 0)}");
    public static string OfTheBook => Say("of the book", "книги");

    // How much, as a number.
    public static string PagesRead => Say("Pages read", "Прочитано сторінок");
    public static string PercentRead => Say("Percent read", "Прочитано відсотків");
    public static string AmountRead => Say("Amount read", "Скільки прочитано");

    /// <summary>After the field, on a wide screen: null while it is empty.</summary>
    public static string PagesReadAfter(decimal? read) => Say("pages read", $"{Noun.Page.After(read ?? 0)} прочитано");
    public static string PercentReadAfter => Say("% read", "% прочитано");
    public static string PagesAfter(decimal? pages) => Say("pages", Noun.Page.For(pages ?? 0));
    public static string OneFewer(bool percent) => percent ? Say("One percent fewer", "На відсоток менше") : Say("One page fewer", "На сторінку менше");
    public static string OneMore(bool percent) => percent ? Say("One percent more", "На відсоток більше") : Say("One page more", "На сторінку більше");

    // The buttons.
    public static string Log(decimal amount, string unit) => $"{Say("Log", "Записати")} {Figures.MuchAfter(amount, unit)}";
    public static string SaveMuch(decimal amount, string unit) => $"{CommonWords.Save} {Figures.MuchAfter(amount, unit)}";
    public static string SayHowMuch => Say("Say how much you read", "Вкажіть, скільки прочитали");
    public static string SlideToStop => Say("Slide to where you stopped", "Посуньте туди, де зупинилися");

    // When.
    public static string DayAndTime => Say("Day and time", "День і час");
    public static string DayYouRead => Say("The day you read", "День читання");
    public static string AnotherDay => Say("Another day", "Інший день");
    public static string Day => Say("Day", "День");
    public static string UseThisDay => Say("Use this day", "Вибрати цей день");
    public static string DayAndMinutes(string day, int? minutes) => minutes is { } spent ? $"{day}, {Say($"{spent} min", $"{spent} хв")}" : day;

    // How long.
    public static string HowLong => Say("How long it took", "Скільки часу читали");
    public static string MinutesField => Say("Minutes", "Хвилини");

    /// <summary>In the empty field, with the word for minutes after it.</summary>
    public static string MinutesHint => Say("Optional", "Скільки");
    public static string MinutesAfter(int? minutes) => Say("minutes", Noun.Minute.For(minutes ?? 0));
    public static string FiveMinutesLess => Say("Five minutes less", "На п’ять хвилин менше");
    public static string FiveMinutesMore => Say("Five minutes more", "На п’ять хвилин більше");
    public static Phrase Minutes(int minutes) => new($"{minutes} ", MinutesAfter(minutes));
    public static string TimeCanBeLeftOut => Say("You can leave the time out.", "Час можна не вказувати.");

    // History.
    public static string History => Say("History", "Історія");
    public static string Sessions(int sessions) => Say(sessions == 1 ? "1 session" : $"{sessions} sessions", Noun.Session.Count(sessions));
    public static string Correct => Say("Correct", "Виправити");
    public static string Deleting => Say("Deleting…", "Видаляємо…");
    public static string LeaveAsItWas => Say("Leave it as it was", "Залишити як було");
    public static string DayRow(string name, string date, string total) => Say(
        $"{name}, {date}, {total}. Correct or delete",
        $"{name}, {date}, {total}. Виправити або видалити");
    public static string DayNamed(string name, string date) => $"{name}, {date}";
}
