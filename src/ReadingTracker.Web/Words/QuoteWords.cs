using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>The passages a reader kept from a book.</summary>
public static class QuoteWords
{
    public static string Quotes => Say("Quotes", "Цитати");

    /// <summary>The button that opens them all.</summary>
    public static string OpenAll(int quotes) => quotes switch
    {
        1 => Say("Open the quote", "Відкрити цитату"),
        2 => Say("Open both quotes", "Відкрити обидві цитати"),
        // "Усі" is of many, which 21 is not in Ukrainian.
        _ => Say($"All {quotes} quotes", Ukrainian.By(quotes, $"Усі цитати ({quotes})", $"Усі {quotes} цитати", $"Усі {quotes} цитат")),
    };

    public static string WhereTheyFall(string? title) => Say(
        $"Where they fall in {title ?? "the book"}",
        title is null ? "Де вони в книзі" : $"Де вони в книзі «{title}»");
    public static string QuoteAt(decimal percent) => Say($"Quote at {Figures.Trim(percent)}%", $"Цитата на {Figures.Trim(percent)}%");
    public static string Start => Say("Start", "Початок");
    public static string End => Say("End", "Кінець");
    public static string YouAreAt(decimal percent) => Say($"You are at {Figures.Trim(percent)}%", $"Ви на {Figures.Trim(percent)}%");

    public static string YourNote => Say("Your note", "Ваша нотатка");
    public static string AddNote => Say("Add note", "Додати нотатку");
    public static string EditNote => Say("Edit note", "Змінити нотатку");

    /// <summary>Under a quote: its chapter, as the e-reader named it, and the day it was kept.</summary>
    public static string Kept(string? chapter, string day) => chapter is null
        ? Say($"Saved {day}", $"Збережено {day}")
        : Say($"{chapter} · saved {day}", $"{chapter} · збережено {day}");

    /// <summary>The passage as it is copied to paste elsewhere.</summary>
    public static string Quoted(string passage) => Say($"“{passage}”", $"«{passage}»");

    public static string NotCopied => Say("This browser would not let the quote be copied.", "Браузер не дозволив скопіювати цитату.");
    public static string NoLongerThere => Say("That quote is no longer there.", "Цієї цитати вже немає.");
    public static string DidNotWork => Say("That did not work. Try again.", "Не вдалося. Спробуйте ще раз.");
}
