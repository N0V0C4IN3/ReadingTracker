using ReadingTracker.Web.Services;
using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>What is said of each kind of reader (ReaderKind), and why a reader is one.</summary>
public static class KindWords
{
    /// <summary>Goes after "a", and in Ukrainian after "ви".</summary>
    public static string Name(ReaderType kind) => kind switch
    {
        ReaderType.Weekender => Say("Weekender", "Читач вихідного дня"),
        ReaderType.DailyReader => Say("Daily Reader", "Щоденний читач"),
        ReaderType.Juggler => Say("Juggler", "Жонглер"),
        ReaderType.DeepDiver => Say("Deep Diver", "Нирець"),
        _ => Say("Steady Hand", "Рівний хід"),
    };

    /// <param name="least">The share that earns the name: "40%". None earns a Steady Hand's.</param>
    public static string Meaning(ReaderType kind, string? least) => kind switch
    {
        ReaderType.Weekender => Say(
            $"Somebody whose reading waits for the weekend: at least {least} of the pages they log are read on a Saturday or Sunday.",
            $"Той, чиє читання чекає на вихідні: щонайменше {least} записаних сторінок припадає на суботу й неділю."),
        ReaderType.DailyReader => Say(
            $"Somebody who reads nearly every day: on at least {least} of the days in the year.",
            $"Той, хто читає майже щодня: щонайменше {least} днів року."),
        ReaderType.Juggler => Say(
            $"Somebody with several books going at once: two or more on at least {least} of the days they read.",
            $"Той, хто читає кілька книг водночас: дві чи більше щонайменше в {least} днів читання."),
        ReaderType.DeepDiver => Say(
            $"Somebody who sinks into one book: at least {least} of the pages they log come from it.",
            $"Той, хто занурюється в одну книгу: з неї щонайменше {least} записаних сторінок."),
        _ => Say(
            "Somebody who reads a bit of everything: no one habit, such as weekends or a single book, stands out.",
            "Той, хто читає потроху все: жодна звичка, як-от вихідні чи одна книга, не переважає."),
    };

    public static string Year(ReaderType kind) => kind switch
    {
        ReaderType.Weekender => Say("A year of weekends", "Рік вихідних"),
        ReaderType.DailyReader => Say("Hardly a day missed", "Майже без пропусків"),
        ReaderType.Juggler => Say("A year of many books", "Рік багатьох книг"),
        ReaderType.DeepDiver => Say("A year deep in one book", "Рік в одній книзі"),
        _ => Say("A steady year", "Рівний рік"),
    };

    /// <summary>What the picked-out rays of the burst are.</summary>
    /// <param name="book">The one book of a Deep Diver.</param>
    public static string Rays(ReaderType kind, string book) => kind switch
    {
        ReaderType.Weekender => Say("weekends", "вихідні"),
        ReaderType.Juggler => Say("days with two books or more", "дні з двома книгами чи більше"),
        ReaderType.DeepDiver => Say($"days with {book}", $"дні з книгою «{book}»"),
        _ => Say("every day you read", "усі дні читання"),
    };

    // Why, each a figure and what it is a figure of.
    public static KindReason OnWeekends(string share) => new(share, Say(
        "of the pages you logged were on a Saturday or Sunday",
        "записаних сторінок припали на суботу й неділю"));
    public static KindReason OnBestDay(decimal pages, DayOfWeek day) => Pages(
        pages,
        Say($"on an average {Dates.Weekday(day)}, your best day", $"у середньому {Ukrainian.On(day)}, ваш найкращий день"));
    public static KindReason OnBiggestDay(decimal pages, DateOnly day) => Pages(
        pages,
        Say(
            $"on your biggest day, {Dates.Weekday(day.DayOfWeek)} {Dates.Long(day)}",
            $"у ваш найбільший день, {Dates.WeekdayWithin(day.DayOfWeek)}, {Dates.Long(day)}"));
    public static KindReason OfDays(string share, int read, int of) => new(share, Say(
        $"of days with some reading, {read} of {of}",
        $"днів із читанням, {read} з {of}"));
    public static KindReason LongestRun(int days) => new($"{days}", Say(
        days == 1 ? "day in a row, your longest" : "days in a row, your longest",
        $"{Noun.Day.For(days)} поспіль, ваш рекорд"));
    public static KindReason OnADayRead(decimal pages) => Pages(pages, Say("on a day you read", "за день читання"));
    public static KindReason BooksOpen(int books) => new($"{books}", Say(
        books == 1 ? "book open over the year" : "books open over the year",
        $"{Noun.Book.After(books)} відкрито за рік"));
    public static KindReason OfManyBooks(string share) => new(share, Say(
        "of the days you read had two books or more",
        "днів читання були з двома книгами чи більше"));
    public static KindReason OnFullestDay(int books) => new($"{books}", Say(
        "books on your fullest day",
        $"{Noun.Book.For(books)} у ваш найповніший день"));
    public static KindReason OfOneBook(string share, string book) => new(share, Say(
        $"of the pages you logged were from {book}",
        $"записаних сторінок — із книги «{book}»"));
    public static KindReason DaysWithIt(int days) => new($"{days}", Say(
        days == 1 ? "day spent with it" : "days spent with it",
        $"{Noun.Day.For(days)} із нею"));
    public static KindReason MostInADay(decimal pages) => Pages(pages, Say("of it in one day", "з неї за один день"));
    public static KindReason DaysRead(int days) => new($"{days}", Say("days with some reading", $"{Noun.Day.For(days)} із читанням"));

    /// <param name="when">What the pages are of, after the word for them.</param>
    private static KindReason Pages(decimal pages, string when)
    {
        var whole = Math.Round(pages, MidpointRounding.AwayFromZero);

        return pages < 0.5m
            ? new("<1", $"{Say("page", "сторінки")} {when}")
            : new(Figures.Whole(whole), $"{Say(whole == 1 ? "page" : "pages", Noun.Page.For(whole))} {when}");
    }
}
