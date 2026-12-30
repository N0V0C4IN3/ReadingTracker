using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>A book: what it is called when something about it is not known, its facts, and its page.</summary>
public static class BookWords
{
    /// <summary>A book Library has and Catalog could not be asked about.</summary>
    public static string Unreachable => Say("(catalog unreachable)", "(каталог недоступний)");

    public static string NoTitle => Say("No title given", "Без назви");
    public static string NoAuthor => Say("Author not known", "Автор невідомий");
    public static string NoLength => Say("Length not known", "Обсяг невідомий");
    public static string ABook => Say("A book", "Книга");

    public static string Length(int pages) => Say(pages == 1 ? "1 page" : $"{pages} pages", Noun.Page.Count(pages));

    /// <summary>The length of an edition, and whether it is the reader's own count.</summary>
    public static string EditionLength(int pages, bool readersOwnCount) => readersOwnCount
        ? Say($"{pages} pages (your count)", $"{Noun.Page.Count(pages)} (ваше число)")
        : Say($"{pages} pages", Noun.Page.Count(pages));

    public static string Isbn(string isbn) => $"ISBN {isbn}";

    /// <summary>A length whose number is set apart: "[231] pages".</summary>
    public static Phrase LengthInBold(int pages) => new("", $"{pages}", Say(pages == 1 ? " page" : " pages", $" {Noun.Page.For(pages)}"));

    public static string SetLengthLater => Say(
        "Page count not known — you can set it once the book is on your shelf",
        "Кількість сторінок невідома, її можна вказати, коли книга буде на вашій полиці");

    public static string About => Say("About", "Про книгу");
    public static string Categories => Say("Categories", "Категорії");
    public static string ReadMore => Say("Read more", "Читати далі");
    public static string DetailsMissing => Say(
        "The book's details could not be fetched just now. They will be here next time.",
        "Зараз не вдалося отримати відомості про книгу. Наступного разу вони тут будуть.");
    public static string ResizeDetails => Say("Resize the book's details", "Змінити розмір відомостей про книгу");

    public static string Settings => Say("Settings", "Параметри");

    /// <summary>Under a wide window's jacket only the first word shows.</summary>
    public static Phrase RemoveFromShelf => Say<Phrase>(new("Remove", " from shelf"), new("Прибрати", " з полиці"));

    public static string SignInToSee => Say(
        "Sign in to see this book. You will be brought back here.",
        "Увійдіть, щоб побачити цю книгу. Потім ви повернетеся сюди.");
    public static Phrase SessionEnded => Say<Phrase>(
        new("Your session has ended. ", "Sign in again", " to see this book."),
        new("Сеанс завершено. ", "Увійдіть знову", ", щоб побачити цю книгу."));
    public static string NotOnShelf => Say("Not on your shelf", "Немає на вашій полиці");
    public static string NotOnShelfWhy => Say(
        "There is no book at this address on your shelf — it may have been removed, or the link was never yours.",
        "За цією адресою на вашій полиці немає книги: можливо, її прибрали або це посилання не ваше.");
    public static string BackToShelf => Say("Back to your shelf", "Назад до полиці");

    // A flow of jackets.
    public static string Open(string title) => Say($"Open {title}", $"Відкрити «{title}»");
    public static string Show(string title, string author) => Say($"Show {title} by {author}", $"Показати: {title}, {author}");

    // Settings.
    public static string PagesInEdition => Say("Pages in your edition", "Сторінок у вашому виданні");
    public static string Edition => Say("Edition", "Видання");
    public static string StatusAndHistoryStay => Say("Your status and reading history stay.", "Статус та історія читання залишаться.");
    public static string OnlyCountChanges => Say("Only the page count changes", "Зміниться лише кількість сторінок");
    public static string OnlyCountChangesInFull => Say(
        "Only the page count changes. Your status and reading history stay.",
        "Зміниться лише кількість сторінок. Статус та історія читання залишаться.");
    public static string CatalogSays(int pages) => Say($"The catalog says {Figures.Much(pages, "Pages")}.", $"У каталозі {Figures.Much(pages, "Pages")}.");
    public static string NobodyHasCount => Say(
        "Nobody has a page count for this book yet. Set one to see percentages.",
        "Кількість сторінок цієї книги ще невідома. Вкажіть її, щоб бачити відсотки.");
    public static string UseCatalogsCount => Say("Use the catalog’s count", "Узяти з каталогу");
    public static string FindDifferentEdition => Say("Find a different edition", "Знайти інше видання");
    public static string FindEdition => Say("Find your edition", "Знайдіть своє видання");
    public static string BackToSettings => Say("Close, back to Settings", "Закрити й повернутися до параметрів");
    public static string EditionField => Say("Title, author or ISBN", "Назва, автор або ISBN");
    public static string YourEdition => Say("This is your edition", "Це ваше видання");
    public static string Switching => Say("Switching…", "Змінюємо…");
    public static string LengthUnknown => Say("Length unknown", "Обсяг невідомий");
    public static string MoreResults => Say("More results", "Ще результати");
}
