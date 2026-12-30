using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>The Devices page: the e-readers' tokens, and the home screen widget's address.</summary>
public static class DeviceWords
{
    public static string Devices => Say("Devices", "Пристрої");
    public static string YourDevices => Say("Your devices", "Ваші пристрої");
    public static string WhatATokenIs => Say(
        "A token lets an e-reader sync as you, without a Google sign-in. Paste it into the ReadingTracker plugin.",
        "З токеном читалка синхронізується від вашого імені, без входу через Google. Вставте його в плагін ReadingTracker.");
    public static Phrase SignInFirst => Say<Phrase>(new("", "Sign in", " to manage your devices."), new("", "Увійдіть", ", щоб керувати своїми пристроями."));
    public static string Loading => Say("Loading your devices…", "Завантажуємо ваші пристрої…");
    public static string None => Say("No devices yet. Create a token to connect one.", "Пристроїв ще немає. Створіть токен, щоб підключити перший.");

    // How one is doing.
    public static string NeverUsed => Say("Never used", "Ще не використано");
    public static string Syncing => Say("Syncing", "На зв’язку");
    public static string Quiet(int days) => Say($"Quiet {Figures.Days(days)}", $"Мовчить {Noun.Day.CountAfter(days)}");
    public static string SyncingCount(int devices) => Say($"{devices} syncing", $"{devices} на зв’язку");
    public static string QuietCount(int devices) => Say($"{devices} quiet", $"{devices} {Ukrainian.By(devices, "мовчить", "мовчать", "мовчать")}");

    public static string LastUsedToday(DateTime at) => Say($"Last used today at {Dates.Clock(at)}", $"Востаннє сьогодні {Ukrainian.At(at)}");
    public static string LastUsed(string day) => Say($"Last used {day}", $"Востаннє {day}");
    public static string Added(string day) => Say($"Added {day}", $"Додано {day}");
    public static string AddedAfter(string day) => Say($"added {day}", $"додано {day}");

    // Taking one away.
    public static string Revoke => Say("Revoke", "Відкликати");
    public static string RevokeIt => Say("Revoke it", "Відкликати");
    public static string RevokeQuestion(string device) => Say($"Revoke {device}?", $"Відкликати «{device}»?");
    public static Phrase RevokeInFull(string device) => Say<Phrase>(
        new("Revoke ", device, "? Anything holding its token stops working at once."),
        new("Відкликати ", $"«{device}»", "? Усе, що має цей токен, одразу перестане працювати."));
    public static string WhatToDoWith(string device) => Say($"What to do with {device}", $"Дії: {device}");
    public static string StopsSyncing(string device) => Say($"{device} stops syncing at once", $"«{device}» одразу перестане синхронізуватися");

    // Making one.
    public static string Name => Say("Name", "Назва");
    public static string NameExample => Say("Name, e.g. my e-reader", "Назва");

    /// <summary>A phone shows only the first word.</summary>
    public static Phrase CreateToken => Say<Phrase>(new("Create", " a token"), new("Створити", " токен"));
    public static string CopyToken => Say("Copy token", "Копіювати токен");
    public static Phrase TokenReady(string device) => Say<Phrase>(
        new("", device, " is ready. Copy this token now — it will not be shown again."),
        new("Токен для «", device, "» готовий. Скопіюйте його зараз: більше його не буде показано."));
    public static string NameRefused => Say("That name could not be used.", "Ця назва не підходить.");
    public static string TooManyTokens => Say("You are creating tokens faster than is sensible. Give it a minute.", "Забагато нових токенів поспіль. Зачекайте хвилину.");

    // The widget.
    public static string Widget => Say("Home screen widget", "Віджет на головному екрані");
    public static string WhatTheWidgetIs => Say(
        "An address your phone's widget reads your progress from. Anyone who has it can see your books, streak and goal, and nothing else.",
        "Адреса, з якої віджет на телефоні бере ваш прогрес. Хто її має, той бачить ваші книги, серію днів і ціль, і більше нічого.");
    public static string WidgetUrl => Say("Widget URL", "Адреса віджета");
    public static Phrase WidgetUrlReady => Say<Phrase>(
        new("Your ", "widget URL", " is ready. Copy it now — it will not be shown again."),
        new("Ваша ", "адреса віджета", " готова. Скопіюйте її зараз: більше її не буде показано."));
    public static string CopyUrl => Say("Copy URL", "Копіювати адресу");
    public static string GetWidgetUrl => Say("Get widget URL", "Отримати адресу");
    public static string LoadingWidgetUrl => Say("Loading your widget URL…", "Завантажуємо адресу віджета…");
    public static string Made(string day) => Say($"Made {day}", $"Створено {day}");
    public static string DaysIn(string? zone) => Say($"Days in {zone}", $"Дні за часом {zone}");
    public static string DaysInAfter(string? zone) => Say($"days in {zone}", $"дні за часом {zone}");
    public static string NewUrl => Say("New URL", "Нова адреса");
    public static string MakeNewUrl => Say("Make a new URL", "Створити нову адресу");
    public static string MakeNewUrlQuestion => Say("Make a new URL?", "Створити нову адресу?");
    public static string MakeNewUrlInFull(string zone) => Say(
        $"Make a new URL? The one your widget has now stops working at once. Days will follow this browser's timezone, {zone}.",
        $"Створити нову адресу? Та, що зараз у вашому віджеті, одразу перестане працювати. Дні рахуватимуться за часовим поясом цього браузера, {zone}.");
    public static string MakeNewOne => Say("Make a new one", "Створити нову");
    public static string OldUrlStops => Say("The one your widget has now stops working", "Та, що зараз у віджеті, перестане працювати");
    public static string RevokeUrlQuestion => Say("Revoke the widget's URL?", "Відкликати адресу віджета?");
    public static string RevokeUrlInFull => Say("Revoke the widget's URL? It stops working at once.", "Відкликати адресу віджета? Вона одразу перестане працювати.");
    public static string WidgetGoesBlank => Say("The widget goes blank", "Віджет стане порожнім");
    public static string WhatToDoWithUrl => Say("What to do with the widget URL", "Дії з адресою віджета");

    /// <summary>The goal in the drawn widget, under the books finished.</summary>
    public static string InWidget(int? goal) => goal is { } books ? Say($"of {books}", $"з {books}") : ProgressWords.AmountRead;

    // What went wrong.
    public static string SessionEnded => Say("Your session has ended. Sign in again to manage your devices.", "Сеанс завершено. Увійдіть знову, щоб керувати своїми пристроями.");
    public static string NotInPerson => Say(
        "Devices can only be managed from a signed-in browser, not from a device.",
        "Керувати пристроями можна лише в браузері, де ви ввійшли, а не з пристрою.");
    public static string TooMany => Say("Too many requests just now. Give it a minute.", "Забагато запитів поспіль. Зачекайте хвилину.");
    public static string AlreadyGone => Say("That device is already gone.", "Цього пристрою вже немає.");
    public static string Refused => Say("That could not be done.", "Це не вдалося зробити.");
    public static string WentWrong => Say("Something went wrong.", "Щось пішло не так.");
}
