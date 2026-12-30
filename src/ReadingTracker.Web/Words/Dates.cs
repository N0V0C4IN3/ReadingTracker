using System.Globalization;

namespace ReadingTracker.Web.Words;

/// <summary>
/// How the page writes days, months and times, in the language it is in and never the browser's.
///
/// The cultures are built here: Blazor leaves Ukrainian out of the date data it downloads, the file
/// that has it is twice the size, and changing to it would reload the page. Neither is ever made the
/// current culture, which Program.cs keeps invariant: "12,5" in a style or a path breaks it.
/// </summary>
public static class Dates
{
    /// <summary>What a number and a date are written by: a comma and a space here, a point and a comma in English.</summary>
    public static IFormatProvider Culture => Spoken.Say(CultureInfo.InvariantCulture, InUkrainian);

    private static readonly CultureInfo InUkrainian = MakeUkrainian();

    /// <summary>"25 Dec", "25 груд."</summary>
    public static string Short(DateOnly day) => day.ToString("d MMM", Culture);

    /// <summary>"17 Dec 2026", "17 груд. 2026"</summary>
    public static string WithYear(DateOnly day) => day.ToString("d MMM yyyy", Culture);

    public static string WithYear(DateTime day) => WithYear(DateOnly.FromDateTime(day));

    /// <summary>The year only when it is not this one.</summary>
    public static string Brief(DateOnly day, DateOnly today) => day.Year == today.Year ? Short(day) : WithYear(day);

    /// <summary>In a sentence or a title: "25 December", "25 грудня".</summary>
    public static string Long(DateOnly day) => day.ToString("d MMMM", Culture);

    /// <summary>"12:44"</summary>
    public static string Clock(DateTime time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>"3 May, 20:51"</summary>
    public static string WithTime(DateTime time) => $"{Short(DateOnly.FromDateTime(time))}, {Clock(time)}";

    /// <summary>On its own: "Sunday", "Неділя".</summary>
    public static string Weekday(DayOfWeek day) => Capital(Format.GetDayName(day));

    /// <summary>In a sentence, where only English has a capital: "Sunday", "неділя".</summary>
    public static string WeekdayWithin(DayOfWeek day) => Format.GetDayName(day);

    /// <summary>"Sun", "Нд"</summary>
    public static string ShortWeekday(DayOfWeek day) => Format.GetAbbreviatedDayName(day);

    /// <summary>On its own: "December", "Грудень".</summary>
    public static string Month(int month) => Capital(Format.GetMonthName(month));

    private static DateTimeFormatInfo Format => DateTimeFormatInfo.GetInstance(Culture);

    private static string Capital(string word) => $"{char.ToUpperInvariant(word[0])}{word[1..]}";

    private static CultureInfo MakeUkrainian()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        var dates = culture.DateTimeFormat;

        dates.DayNames = ["неділя", "понеділок", "вівторок", "середа", "четвер", "п’ятниця", "субота"];
        dates.AbbreviatedDayNames = ["Нд", "Пн", "Вт", "Ср", "Чт", "Пт", "Сб"];
        dates.MonthNames = ["січень", "лютий", "березень", "квітень", "травень", "червень", "липень", "серпень", "вересень", "жовтень", "листопад", "грудень", ""];

        // After a day's number: "25 грудня".
        dates.MonthGenitiveNames = ["січня", "лютого", "березня", "квітня", "травня", "червня", "липня", "серпня", "вересня", "жовтня", "листопада", "грудня", ""];
        dates.AbbreviatedMonthNames = ["січ.", "лют.", "бер.", "квіт.", "трав.", "черв.", "лип.", "серп.", "вер.", "жовт.", "лист.", "груд.", ""];
        dates.AbbreviatedMonthGenitiveNames = dates.AbbreviatedMonthNames;

        culture.NumberFormat.NumberDecimalSeparator = ",";
        culture.NumberFormat.NumberGroupSeparator = "\u00a0";

        return CultureInfo.ReadOnly(culture);
    }
}
