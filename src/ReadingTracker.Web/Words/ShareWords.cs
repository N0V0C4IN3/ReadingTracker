using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>Sharing a book, and the public page its link opens.</summary>
public static class ShareWords
{
    public static string Share => Say("Share", "Поділитися");
    public static string ShareThisBook => Say("Share this book", "Поділитися книгою");

    /// <summary>The name is set apart from the rest: it may be written right to left.</summary>
    public static Phrase Recommends(string name) => new("", name, Say(" recommends this book", " рекомендує цю книгу"));
    public static string WithoutName => Say("Shared without a name", "Без імені");
    public static string YourName => Say("Your name", "Ваше ім’я");
    public static string YourNameInFull => Say("Your name, as they will see it", "Ваше ім’я, яким його побачать");
    public static string WhoSeesWhat(bool named) => named
        ? Say(
            "Anyone with the link sees the book and this name, and nothing else of your shelf.",
            "Кожен, хто має посилання, побачить книгу і це ім’я, і більше нічого з вашої полиці.")
        : Say(
            "Anyone with the link sees the book, and nothing else of your shelf.",
            "Кожен, хто має посилання, побачить книгу, і більше нічого з вашої полиці.");

    public static string ShareLink => Say("Share link", "Поділитися посиланням");
    public static string MakingLink => Say("Making the link…", "Створюємо посилання…");
    public static string CopyLink => Say("Copy link", "Копіювати посилання");
    public static string TheLink => Say("The link", "Посилання");
    public static string LinkReady => Say("The link is ready.", "Посилання готове.");

    /// <summary>The title a phone's share menu is given with the link.</summary>
    public static string LinkTitle(string? name, string? title) => name is null
        ? title ?? BookWords.ABook
        : Say($"{name} recommends {title ?? "a book"}", $"{name} рекомендує {(title is null ? "книгу" : $"«{title}»")}");

    // What came of it.
    public static string SharedAndCopied => Say("Shared, and copied too.", "Надіслано й скопійовано.");
    public static string Shared => Say("Shared.", "Надіслано.");
    public static string LinkCopied => Say("Link copied. Paste it anywhere.", "Посилання скопійовано. Вставте його де завгодно.");
    public static string NotCopied => Say(
        "Your browser would not copy it. Select the link and copy it yourself.",
        "Браузер не дозволив копіювати. Виділіть посилання й скопіюйте його самі.");
    public static string ReadyToCopy => Say("The link is ready. Copy it below.", "Посилання готове. Скопіюйте його нижче.");
    public static string SessionEnded => Say("Your session has ended. Sign in again to share it.", "Сеанс завершено. Увійдіть знову, щоб поділитися книгою.");
    public static string NotOnShelf => Say("This book is no longer on your shelf.", "Цієї книги вже немає на вашій полиці.");
    public static string NameRefused => Say("That name cannot be used.", "Це ім’я не підходить.");

    // The page the link opens.
    public static string KeepTrack => Say("Keep track of it with ReadingTracker.", "Стежте за своїм читанням у ReadingTracker.");
    public static string SignInToAdd => Say("Sign in to add it to your shelf", "Увійти й додати на полицю");
    public static string SessionEndedAdding => Say(
        "Your session has ended. Sign in again to add it to your shelf.",
        "Сеанс завершено. Увійдіть знову, щоб додати книгу на полицю.");
    public static string ShelfUnreachable => Say("Your shelf could not be reached just now. Try again shortly.", "Зараз немає зв’язку з вашою полицею. Спробуйте трохи згодом.");
    public static string OnShelfAs(string status) => Say($"On your shelf as {ShelfWords.Status(status)}.", $"На вашій полиці, статус «{ShelfWords.Status(status)}».");
    public static string OpenOnShelf => Say("Open it on your shelf", "Відкрити на своїй полиці");
    public static string NoSuchBook => Say("No such book", "Такої книги немає");
    public static string NoSuchBookWhy => Say(
        "There is no book at this address. The link may be mistyped, or cut short.",
        "За цією адресою немає книги. Можливо, у посиланні помилка або його обрізано.");
    public static string GoToSite => Say("Go to ReadingTracker", "Перейти до ReadingTracker");
}
