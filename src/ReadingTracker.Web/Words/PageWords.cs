using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>The menu that goes between the pages, the switch of languages, and the address that is no page.</summary>
public static class PageWords
{
    public static string SignedIn => Say("Signed in", "Ви ввійшли");
    public static string Account(string? name) => Say($"Account: {name}", $"Обліковий запис: {name}");

    /// <summary>What the switch is called. Its halves are each called in their own language (LanguageSwitch).</summary>
    public static string Language => Say("Language", "Мова");

    public static string NotFound => Say("Not Found", "Сторінку не знайдено");
    public static string NotFoundWhy => Say("Sorry, the content you are looking for does not exist.", "На жаль, за цією адресою нічого немає.");
}
