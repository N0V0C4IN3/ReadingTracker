using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>Finding a book, on the shelf and in the library, and putting it on the shelf.</summary>
public static class SearchWords
{
    public static string FindABook => Say("Find a book", "Знайти книгу");
    public static string FindABookInFull => Say("Find a book — on your shelf, or in the library", "Знайдіть книгу на полиці або в бібліотеці");
    public static string Search => Say("Search", "Шукати");

    /// <summary>The way back from a book to the results it was opened from.</summary>
    public static string TheSearch => Say("Search", "Пошук");
    public static string Searching => Say("Searching…", "Шукаємо…");
    public static string Clear => Say("Clear", "Очистити");
    public static string ClearSearch => Say("Clear search", "Очистити пошук");
    public static string CloseSearch => Say("Close search", "Закрити пошук");
    public static string BackToSearch => Say("Back to the search", "Назад до пошуку");
    public static string Quoted(string query) => Say($"“{query}”", $"«{query}»");

    public static string OnYourShelf => Say("On your shelf", "На вашій полиці");
    public static string InTheLibrary => Say("In the library", "У бібліотеці");
    public static string NotOnShelfYet => Say("Not on your shelf yet.", "Цієї книги ще немає на вашій полиці.");
    public static string ShelfNotLoaded => Say(
        "Your shelf hasn’t loaded. You can still search the library.",
        "Ваша полиця не завантажилася. Шукати в бібліотеці все одно можна.");
    public static string NoBookOnShelf(string query) => Say($"No book on your shelf matches “{query}”.", $"На вашій полиці нічого немає за запитом «{query}».");
    public static string NothingOnShelf(string query) => Say($"Nothing on your shelf matches “{query}”.", $"На вашій полиці нічого немає за запитом «{query}».");

    public static string SearchLibraryFor(string query) => Say($"Search the library for “{query}”", $"Шукати в бібліотеці «{query}»");
    public static string OrPressEnter => Say("or press Enter", "або натисніть Enter");
    public static string SearchingLibrary => Say("Searching the library", "Шукаємо в бібліотеці");
    public static string SearchingLibraryNow => Say("Searching the library…", "Шукаємо в бібліотеці…");

    /// <summary>The line under the field: how many on the shelf, and how many in the library or how to ask it.</summary>
    public static string Found(int onShelf, string? inLibrary) => inLibrary is null
        ? Say($"{onShelf} on your shelf · press Enter to search the library", $"{onShelf} на вашій полиці · натисніть Enter, щоб шукати в бібліотеці")
        : Say($"{onShelf} on your shelf · {inLibrary} in the library", $"{onShelf} на вашій полиці · {inLibrary} у бібліотеці");

    public static string NothingInLibrary => Say("No books in the library matched your search.", "У бібліотеці немає книг за вашим запитом.");
    public static string NothingInLibraryEither => Say("Nothing in the library either", "У бібліотеці теж нічого");
    public static string NothingInLibraryAdvice => Say(
        "Check the spelling, try the ISBN, or add the book yourself.",
        "Перевірте написання, спробуйте ISBN або додайте книгу самі.");
    public static string NothingMatches => Say("Nothing in the library matches that.", "У бібліотеці нічого немає за цим запитом.");
    public static string NothingMoreOnPage => Say("Nothing more on this page.", "На цій сторінці більше нічого немає.");

    public static string Pages => Say("Search result pages", "Сторінки результатів");
    public static string Previous => Say("Previous", "Назад");
    public static string Page(int page) => Say($"Page {page}", $"Сторінка {page}");
    public static string Next => Say("Next", "Далі");

    // Why the library could not be searched.
    public static string ProvidersUnavailable => Say("Book search is temporarily unavailable. Try again shortly.", "Пошук книг тимчасово недоступний. Спробуйте трохи згодом.");
    public static Phrase SessionEnded => Say<Phrase>(
        new("Your session has ended. ", "Sign in again", " to search."),
        new("Сеанс завершено. ", "Увійдіть знову", ", щоб шукати."));
    public static string Refused => Say(
        "That search could not be run. Try fewer words, or an earlier page.",
        "Не вдалося виконати пошук. Спробуйте менше слів або попередню сторінку.");
    public static string TooMany => Say(
        "You are searching faster than the library can keep up with. Give it a minute.",
        "Ви шукаєте швидше, ніж бібліотека встигає відповідати. Зачекайте хвилину.");
    public static string TooManyEditions => Say("That is a lot of searching — give the library a minute.", "Забагато пошуків поспіль. Дайте бібліотеці хвилину.");
    public static string NoEditions => Say("The library could not be searched just now. Try again shortly.", "Зараз не вдалося пошукати в бібліотеці. Спробуйте трохи згодом.");

    // A book found, and adding it.
    public static string OpenItsPage => Say("Open its page", "Відкрити сторінку книги");
    public static string AddItAs => Say("Add it as", "Додати як");
    public static string AddToShelf => Say("Add to shelf", "Додати на полицю");
    public static string Adding => Say("Adding…", "Додаємо…");
    public static string Added => Say("Added to your shelf", "Додано на вашу полицю");
    public static string IsOnShelf(string title) => Say($"{title} is on your shelf", $"«{title}» є на вашій полиці");
    public static string AddToYourShelf(string title) => Say($"Add {title} to your shelf", $"Додати «{title}» на вашу полицю");
    public static string AlreadyInLibrary => Say("You already have that book in your library.", "Ця книга вже є у вас.");
    public static Phrase SessionEndedAdding => Say<Phrase>(
        new("Your session has ended. ", "Sign in again", " to add books."),
        new("Сеанс завершено. ", "Увійдіть знову", ", щоб додавати книги."));

    // A book added by hand.
    public static string AddByHand => Say("Add it by hand", "Додати вручну");
    public static string AddABookByHand => Say("Add a book by hand", "Додати книгу вручну");
    public static string WhatIsNeeded => Say(
        "Only the title and author are needed. The rest is whatever you know.",
        "Потрібні лише назва й автор. Решту вкажіть, якщо знаєте.");
    public static string Title => Say("Title", "Назва");
    public static string Authors => Say("Author(s)", "Автор(и)");
    public static string AuthorsHint => Say("Separate more than one with a comma.", "Кількох авторів розділіть комами.");
    public static string Isbn => "ISBN";
    public static string CoverUrl => Say("Cover URL", "Адреса обкладинки");
    public static string PageCount => Say("Pages", "Сторінок");
    public static string IsbnInCatalog => Say(
        "That ISBN is already in the catalog. Search for it by ISBN and add it from the results.",
        "Книга з цим ISBN уже є в каталозі. Знайдіть її за ISBN і додайте з результатів.");
    public static string TooManyByHand => Say(
        "That is a lot of books in a short time. Give it a minute, then add the next.",
        "Забагато книг за короткий час. Зачекайте хвилину й додайте наступну.");
}
