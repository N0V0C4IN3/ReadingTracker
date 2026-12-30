using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>The shelf, its statuses, and what is done to a book on it.</summary>
public static class ShelfWords
{
    public static string YourShelf => Say("Your shelf", "Ваша полиця");
    public static string All => Say("All", "Усі");
    public static string FilterByStatus => Say("Filter by reading status", "Фільтр за статусом");
    public static string ReadingStatus => Say("Reading status", "Статус книги");
    public static string ReadingStatusIs => Say("Reading status:", "Статус книги:");
    public static string AlsoReading => Say("Also reading", "Також читаю");
    public static string Remove => Say("Remove", "Прибрати");

    /// <summary>A ReadingStatus as Library has it, in the reader's words.</summary>
    public static string Status(string status) => status switch
    {
        "WantToRead" => Say("Want to read", "Хочу читати"),
        "Reading" => Say("Reading", "Читаю"),
        "Finished" => Say("Finished", "Прочитано"),
        "OnHold" => Say("On hold", "На паузі"),
        "Dropped" => Say("Dropped", "Закинуто"),
        _ => status,
    };

    public static string Loading => Say("Loading your shelf", "Завантажуємо вашу полицю");
    public static string Behind => Say(
        "Your shelf could not be brought up to date just now, so it may be behind.",
        "Зараз не вдалося оновити вашу полицю, тож вона може відставати.");
    public static string Empty => Say("Your shelf is empty. Search for your first book.", "Ваша полиця порожня. Знайдіть свою першу книгу.");
    public static string EmptySideways => Say(
        "Your shelf is empty. Turn your phone upright to search for your first book.",
        "Ваша полиця порожня. Поверніть телефон вертикально, щоб знайти першу книгу.");
    public static string NothingWithStatus => Say("Nothing here with that status.", "Книг із таким статусом немає.");
    public static Phrase SessionEnded => Say<Phrase>(
        new("Your session has ended. ", "Sign in again", " to see your shelf."),
        new("Сеанс завершено. ", "Увійдіть знову", ", щоб побачити свою полицю."));

    // What happened to a change.
    public static string ChangeRefused => Say("That change was refused.", "Цю зміну відхилено.");
    public static string NoLongerThere => Say(
        "That is no longer on your shelf. Reload to see where things stand.",
        "Цього вже немає на вашій полиці. Оновіть сторінку, щоб побачити, як усе зараз.");
    public static string NotPutOn(string status) => Say(
        $"Added as Want to read: it could not be put on {Status(status)} just now.",
        $"Додано як «Хочу читати»: змінити статус на «{Status(status)}» зараз не вдалося.");

    // Finishing.
    public static string FinishedQuestion => Say("Finished?", "Дочитали?");
    public static string MarkFinishedQuestion => Say("Mark it as finished?", "Позначити як прочитану?");
    public static Phrase ThatIsAllOf(string? title) => Say<Phrase>(
        new("That is all of ", title ?? "this book", "."),
        new("Ви дійшли до кінця книги", title is null ? "" : $" «{title}»", "."));
    public static string MarkFinished => Say("Mark it finished", "Позначити прочитаною");
    public static string NotYet => Say("Not yet", "Ще ні");

    // Removing.
    public static string RemoveFromShelf => Say("Remove from shelf", "Прибрати з полиці");
    public static Phrase TakeOffShelf(string? title) => Say<Phrase>(
        new("Take ", title ?? "this book", " off your shelf?"),
        new("Прибрати ", title is null ? "цю книгу" : $"«{title}»", " з полиці?"));
    public static string HistoryGoesToo => Say("Its reading history goes with it.", "Разом із нею зникне й історія читання.");
    public static string RemoveIt => Say("Remove it", "Прибрати");
    public static string Removing => Say("Removing…", "Прибираємо…");
}
