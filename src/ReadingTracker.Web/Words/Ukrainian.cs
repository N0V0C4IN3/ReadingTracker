namespace ReadingTracker.Web.Words;

/// <summary>
/// A Ukrainian noun in the forms a number asks for: "1 книга", "2 книги", "5 книг", "2,5 книги".
/// </summary>
/// <param name="One">Beside 1, 21, 101: "книга".</param>
/// <param name="Few">Beside 2 to 4, 22 to 24: "книги".</param>
/// <param name="Many">Beside everything else that is whole: "книг".</param>
/// <param name="PartOf">Beside a number that is not whole, and after "з" and 1: "книги".</param>
/// <param name="Object">After a verb and beside 1: "книгу".</param>
public sealed record Noun(string One, string Few, string Many, string PartOf, string Object)
{
    public static readonly Noun Book = new("книга", "книги", "книг", "книги", "книгу");
    public static readonly Noun Page = new("сторінка", "сторінки", "сторінок", "сторінки", "сторінку");
    public static readonly Noun Day = new("день", "дні", "днів", "дня", "день");
    public static readonly Noun Minute = new("хвилина", "хвилини", "хвилин", "хвилини", "хвилину");
    public static readonly Noun Session = new("сеанс", "сеанси", "сеансів", "сеансу", "сеанс");
    public static readonly Noun Quote = new("цитата", "цитати", "цитат", "цитати", "цитату");
    public static readonly Noun Week = new("тиждень", "тижні", "тижнів", "тижня", "тиждень");
    public static readonly Noun Month = new("місяць", "місяці", "місяців", "місяця", "місяць");
    public static readonly Noun Year = new("рік", "роки", "років", "року", "рік");

    /// <summary>The word beside a number: "сторінка" beside 21, "сторінки" beside 12,5.</summary>
    public string For(decimal number) => Ukrainian.By(number, One, Few, Many, PartOf);

    /// <summary>The same after a verb, or after "за" and "на": "Записати 1 сторінку", "за 1 хвилину".</summary>
    public string After(decimal number) => Ukrainian.By(number, Object, Few, Many, PartOf);

    /// <summary>The same after "з": "з 351 сторінки", "з 352 сторінок".</summary>
    public string Of(decimal number) => Ukrainian.By(number, PartOf, Many, Many, PartOf);

    /// <summary>The number and the word: "21 сторінка", "12,5 сторінки", "10 886 сторінок".</summary>
    public string Count(decimal number) => $"{Figures.Trim(number)} {For(number)}";

    /// <summary>The number and the word after a verb: "21 сторінку".</summary>
    public string CountAfter(decimal number) => $"{Figures.Trim(number)} {After(number)}";

    /// <summary>The number and the word after "з": "351 сторінки".</summary>
    public string CountOf(decimal number) => $"{Figures.Trim(number)} {Of(number)}";
}

/// <summary>The rules of Ukrainian the texts share.</summary>
public static class Ukrainian
{
    /// <summary>One of the forms, by the number beside it. With no form of its own, a part of one goes with the few.</summary>
    public static string By(decimal number, string one, string few, string many, string? part = null)
    {
        // As it is written, to one decimal: 12.04 is "12 сторінок".
        number = Math.Round(number, 1, MidpointRounding.AwayFromZero);

        if (number != decimal.Truncate(number))
        {
            return part ?? few;
        }

        var tens = Math.Abs(number) % 100;

        return (tens % 10) switch
        {
            1 when tens != 11 => one,
            >= 2 and <= 4 when tens is < 12 or > 14 => few,
            _ => many,
        };
    }

    /// <summary>The time on a clock, with the "at" it takes: "о 12:44", but "об 11:20".</summary>
    public static string At(DateTime time) => $"{(time.Hour == 11 ? "об" : "о")} {Dates.Clock(time)}";

    /// <summary>On a day of the week: "у вівторок", "в неділю".</summary>
    public static string On(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "в понеділок",
        DayOfWeek.Tuesday => "у вівторок",
        DayOfWeek.Wednesday => "в середу",
        DayOfWeek.Thursday => "в четвер",
        DayOfWeek.Friday => "в п’ятницю",
        DayOfWeek.Saturday => "в суботу",
        _ => "в неділю",
    };

    /// <summary>On that day of every week: "Щонеділі".</summary>
    public static string Every(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Щопонеділка",
        DayOfWeek.Tuesday => "Щовівторка",
        DayOfWeek.Wednesday => "Щосереди",
        DayOfWeek.Thursday => "Щочетверга",
        DayOfWeek.Friday => "Щоп’ятниці",
        DayOfWeek.Saturday => "Щосуботи",
        _ => "Щонеділі",
    };
}
