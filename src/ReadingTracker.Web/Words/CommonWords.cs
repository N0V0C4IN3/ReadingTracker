using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>What more than one part of the site says.</summary>
public static class CommonWords
{
    public static string Close => Say("Close", "Закрити");
    public static string Back => Say("Back", "Назад");
    public static string Cancel => Say("Cancel", "Скасувати");
    public static string Done => Say("Done", "Готово");
    public static string Save => Say("Save", "Зберегти");
    public static string Saving => Say("Saving…", "Зберігаємо…");
    public static string Delete => Say("Delete", "Видалити");
    public static string Copy => Say("Copy", "Копіювати");
    public static string Copied => Say("Copied", "Скопійовано");
    public static string KeepIt => Say("Keep it", "Залишити");
    public static string ShowMore => Say("Show more", "Показати більше");
    public static string ShowLess => Say("Show less", "Згорнути");
    public static string Loading => Say("Loading", "Завантаження");
    public static string Optional => Say("Optional", "Необов’язково");
    public static string NotSet => Say("Not set", "Не вказано");

    /// <summary>Read out where a figure's place has only a dash.</summary>
    public static string NotKnownYet => Say("not known yet", "ще невідомо");

    public static string Today => Say("Today", "Сьогодні");
    public static string Yesterday => Say("Yesterday", "Учора");

    public static string Unreachable => Say(
        "ReadingTracker could not be reached just now. Try again shortly.",
        "Зараз немає зв’язку з ReadingTracker. Спробуйте трохи згодом.");

    /// <summary>A page's title in the browser's tab. The same in either language.</summary>
    public static string Tab(string page) => $"{page} · ReadingTracker";
}
