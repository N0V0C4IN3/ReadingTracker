using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>Bringing a shelf in from another site, and taking this one out.</summary>
public static class ImportWords
{
    public static string ImportAndExport => Say("Import and export", "Імпорт і експорт");
    public static Phrase SignInFirst => Say<Phrase>(
        new("", "Sign in", " to import or export your books."),
        new("", "Увійдіть", ", щоб імпортувати або експортувати свої книги."));
    public static string From => Say("From", "Звідки");

    /// <summary>How to get the file out of a site (LibraryExport.Name). The names of its own buttons are in English.</summary>
    public static IReadOnlyList<string> StepsFor(string site) => site switch
    {
        "Hardcover" => Say<IReadOnlyList<string>>(
            ["In Hardcover, open Settings.", "Choose Export and download the CSV."],
            ["У Hardcover відкрийте Settings.", "Виберіть Export і завантажте CSV."]),
        "Goodreads" => Say<IReadOnlyList<string>>(
        [
            "In Goodreads, open My Books.",
            "Under Tools, choose Import and export.",
            "Choose Export Library, wait for the link, then download it.",
        ],
        [
            "У Goodreads відкрийте My Books.",
            "У розділі Tools виберіть Import and export.",
            "Виберіть Export Library, дочекайтеся посилання й завантажте файл.",
        ]),
        "StoryGraph" => Say<IReadOnlyList<string>>(
        [
            "On the StoryGraph website — the app cannot — open your picture, then Manage Account.",
            "Under Manage Your Data, choose Export StoryGraph Library.",
            "Download the CSV when it is ready.",
        ],
        [
            "На сайті StoryGraph (у застосунку цього немає) натисніть своє фото, потім Manage Account.",
            "У розділі Manage Your Data виберіть Export StoryGraph Library.",
            "Завантажте CSV, коли він буде готовий.",
        ]),
        _ => throw new ArgumentOutOfRangeException(nameof(site), site, null),
    };

    public static string ChooseExport => Say("Choose the export", "Виберіть файл експорту");
    public static string CsvFrom(string site) => Say($"the CSV from {site}", $"CSV із {site}");
    public static string Change => Say("Change", "Змінити");
    public static string All => Say("All", "Усі");
    public static string Import(int books) => Say($"Import {Figures.Books(books)}", $"Імпортувати {Noun.Book.CountAfter(books)}");

    /// <summary>The library takes ten lookups a minute.</summary>
    public static string About(int minutes) => Say(
        $"About {(minutes <= 1 ? "a minute" : $"{minutes} minutes")} · you can leave this page",
        $"Близько {(minutes <= 1 ? "хвилини" : Noun.Minute.CountOf(minutes))} · цю сторінку можна залишити");

    public static string WhatShowsHere => Say(
        "The books in your file show up here, grouped by how they go on your shelf. Books already on it are left alone; ratings and reviews have no home here and stay behind.",
        "Тут з’являться книги з вашого файлу, згруповані за статусом. Книги, які вже на полиці, залишаться без змін, а оцінки й відгуки не переносяться.");

    // Under way.
    public static string Importing => Say("Importing — see the list", "Триває імпорт, дивіться список");
    public static string ImportingCount(int done, int of, int? waitingSeconds) => waitingSeconds is { } seconds
        ? Say($"Importing {done} / {of} · {seconds} s", $"Імпорт {done} / {of} · {seconds} с")
        : Say($"Importing {done} / {of}", $"Імпорт {done} / {of}");
    public static string DoneOf(int done, int of) => Say($"{done} of {of}", $"{done} з {of}");
    public static string Waiting(int seconds) => Say(
        $"· the library takes ten lookups a minute — carrying on in {seconds} s",
        $"· бібліотека приймає десять запитів на хвилину, продовжимо за {seconds} с");
    public static string YouCanLeave => Say(
        "You can leave this page; the import carries on and the header shows how it is going.",
        "Цю сторінку можна залишити: імпорт триватиме, а його хід видно вгорі.");

    // Over.
    public static string Done => Say("Done.", "Готово.");
    public static string Outcome(int added, int alreadyHere, int failed) => Say(
        $"{added} added, {alreadyHere} already here{(failed > 0 ? $", {failed} could not be" : "")}.",
        $"Додано: {added}, уже були: {alreadyHere}{(failed > 0 ? $", не вдалося: {failed}" : "")}.");
    public static string SeeYourShelf => Say("See your shelf", "До полиці");
    public static string AnotherFile => Say("Import another file", "Імпортувати інший файл");
    public static string Added => Say("Added", "Додано");
    public static string AlreadyHere => Say("Already here", "Уже були");
    public static string CouldNot => Say("Could not", "Не вдалося");

    // Why a file was not read.
    public static string NoBooks => Say("There are no books in that file.", "У цьому файлі немає книг.");
    public static string TooLarge => Say("That file is too large to be an export.", "Цей файл завеликий для експорту.");
    public static string EmptyFile => Say("The file is empty.", "Файл порожній.");
    public static string NotAnExport(IReadOnlyList<string> sites) => Say(
        $"This does not look like an export from {string.Join(", ", sites.SkipLast(1))} or {sites[^1]}.",
        $"Це не схоже на експорт із {string.Join(", ", sites.SkipLast(1))} або {sites[^1]}.");

    // Why a book did not go on whole. In lower case: it follows the book.
    public static string NotFoundOrAdded => Say("could not be found or added to the library", "не вдалося знайти або додати до бібліотеки");
    public static string SessionEnded => Say("your session ended", "сеанс завершено");
    public static string Unreachable => Say("ReadingTracker could not be reached", "немає зв’язку з ReadingTracker");
    public static string NoProvider => Say("no book provider could be reached", "немає зв’язку з жодним джерелом книг");
    public static string LibraryTooSlow => Say("the library did not answer in time", "бібліотека не відповіла вчасно");
    public static string LibraryRefused(IEnumerable<string> reasons) => $"{Say("the library would not take it:", "бібліотека не прийняла:")} {string.Join(" ", reasons)}";
    public static string IsbnNotFound => Say("the library has its ISBN but could not find it", "у бібліотеці є її ISBN, але знайти книгу не вдалося");
    public static string StatusNotSet => Say("added, but its status could not be set", "додано, але статус установити не вдалося");
    public static string PageCountNotSet => Say("its page count could not be set", "кількість сторінок установити не вдалося");

    // Export.
    public static string ExportYourShelf => Say("Export your shelf", "Експорт полиці");
    public static string WhatIsInIt => Say(
        "Your whole shelf as one CSV in Goodreads' layout. StoryGraph, Hardcover and Goodreads all import it, and so does this page.",
        "Уся ваша полиця в одному CSV у форматі Goodreads. Його приймають StoryGraph, Hardcover і Goodreads, а також ця сторінка.");
    public static string WhatIsNotInIt => Say(
        "It leaves out your reading sessions, bookmarks, reading goals, how you track each book, and page counts you set yourself (the count you read by goes in as the book's).",
        "У файл не потрапляють сеанси читання, закладки, цілі, спосіб обліку кожної книги та позначка, що кількість сторінок ви вказали самі (сама кількість записується як сторінки книги).");
    public static string Download => Say("Download the CSV", "Завантажити CSV");
    public static string MakingFile => Say("Making the file…", "Створюємо файл…");
    public static string ShelfNotLoaded => Say(
        "Your shelf could not be loaded, so nothing was downloaded. Try again in a moment.",
        "Не вдалося завантажити вашу полицю, тож файл не створено. Спробуйте за мить.");
    public static string NothingToExport => Say("There is nothing on your shelf to export yet.", "На вашій полиці ще немає чого експортувати.");
    public static string SignedOut => Say("You have been signed out. Sign in again to export your shelf.", "Сеанс завершено. Увійдіть знову, щоб експортувати полицю.");
    public static string NotSaved => Say("The browser would not save the file. Try again in a moment.", "Браузер не зміг зберегти файл. Спробуйте за мить.");
}
