using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>The year's reading goal, and the header it shows in.</summary>
public static class GoalWords
{
    public static string ReadingGoal => Say("Reading goal", "Ціль на рік");
    public static Phrase FinishedOf(int finished, int books) => new("", $"{finished}", Say($" of {books}", $" з {books}"));
    public static string OneFewer => Say("One book fewer", "На одну книгу менше");
    public static string OneMore => Say("One book more", "На одну книгу більше");
    public static string Goal => Say("Goal:", "Ціль:");
    public static string BooksAfter(int books) => Say(books == 1 ? "book" : "books", Noun.Book.For(books));
    public static Phrase FinishedSoFar(int books) => Say<Phrase>(
        new("", Figures.Books(books), " finished so far. Set a goal to see your pace."),
        new("", Noun.Book.CountAfter(books), " прочитано цього року. Поставте ціль, щоб бачити свій темп."));
    public static string SetAGoal => Say("Set a goal", "Поставити ціль");
    public static string NoGoal => Say("No goal this year", "Цього року без цілі");

    // On the badge and the ring.
    public static string ReadIn(int year) => Say($"read in {year}", $"прочитано у {year}");
    public static string OfBooks(int books) => Say($"of {books} books", $"з {Noun.Book.CountOf(books)}");
    public static string DoneFor(int year) => Say($"Done for {year}", "Ціль виконано");
    public static string ToGoIn(int books, int year) => Say($"{books} to go in {year}", $"ще {books} у {year} році");
    public static string BooksRead(int books) => Say(books == 1 ? "book read" : "books read", $"{Noun.Book.After(books)} прочитано");
    public static string SetAGoalFor(int year) => Say($"Set a goal for {year}", $"Поставте ціль на {year}");
    public static string Badge(int finished, int? goal, int year, string? pace) => goal is { } books
        ? Say(
            $"{finished} of {books} books finished in {year} — {pace}. Change the goal.",
            $"Прочитано {finished} з {Noun.Book.CountOf(books)} у {year} році. {pace}. Змінити ціль.")
        : Say(
            $"{finished} books finished in {year}. Set a goal.",
            $"Прочитано {Noun.Book.CountAfter(finished)} у {year} році. Поставити ціль.");

    // The pace.
    public static string DoneForTheYear => Say("Done for the year", "Ціль року виконано");
    public static string OnPace => Say("On pace", "Ідете за планом");
    public static string Ahead(int books) => Say($"{books} ahead of pace", $"Випереджаєте на {Noun.Book.CountAfter(books)}");
    public static string Behind(int books) => Say($"{books} behind pace", $"Відстаєте на {Noun.Book.CountAfter(books)}");
    public static string EveryBookIsExtra => Say("Every book from here is extra.", "Кожна наступна книга вже понад план.");
    public static string LeftInDays(int books, int days) => Say(
        $"{Figures.Books(books)} to go in {Figures.Days(days)}.",
        $"Ще {Noun.Book.Count(books)} за {Noun.Day.CountAfter(days)}.");
    public static string LeftUnderOneAMonth(int books) => Say(
        $"{Figures.Books(books)} to go, under one a month.",
        $"Ще {Noun.Book.Count(books)}, менше однієї на місяць.");
    public static string LeftAMonth(int books, decimal aMonth) => Say(
        $"{Figures.Books(books)} to go, about {Figures.Trim(aMonth)} a month.",
        $"Ще {Noun.Book.Count(books)}, приблизно {Figures.Trim(aMonth)} на місяць.");

    // Why it was not saved.
    public static string Between(int least, int most) => Say($"A goal is between {least} and {most} books.", $"Ціль може бути від {least} до {Noun.Book.CountOf(most)}.");
    public static string Unreachable => Say("ReadingTracker could not be reached just now.", "Зараз немає зв’язку з ReadingTracker.");
}
