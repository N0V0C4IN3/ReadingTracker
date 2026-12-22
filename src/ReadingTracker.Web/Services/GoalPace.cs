namespace ReadingTracker.Web.Services;

/// <summary>
/// Where a reader stands against the year's goal today: the number that would be on pace by
/// now, and it in words. Pace is the goal spread evenly over the year's days and rounded
/// up — "on pace" on a given day means the book that day's share belongs to is done.
/// </summary>
/// <param name="Label">"4 behind pace".</param>
/// <param name="Behind">Short of the pace, which is said in amber.</param>
/// <param name="Left">What is still to read and what that asks: "10 books to go, about 3 a month."</param>
public sealed record GoalPace(int OnPaceToday, string Label, bool Behind, string Left)
{
    /// <summary>The most a goal can be, as Library holds it.</summary>
    public const int MostBooks = 1000;

    public static GoalPace Of(int finished, int books, DateOnly today)
    {
        var daysInYear = DateTime.IsLeapYear(today.Year) ? 366 : 365;
        var onPace = (int)Math.Ceiling(books * (double)today.DayOfYear / daysInYear);
        var done = finished >= books;

        var label = done ? "Done for the year"
            : finished > onPace ? $"{finished - onPace} ahead of pace"
            : finished == onPace ? "On pace"
            : $"{onPace - finished} behind pace";

        return new(
            onPace,
            label,
            Behind: !done && finished < onPace,
            done ? "Every book from here is extra." : LeftOf(books - finished, daysInYear - today.DayOfYear + 1));
    }

    /// <summary>How much of the goal is read, up to all of it.</summary>
    public static int Percent(int finished, int books) => Math.Min(100, finished * 100 / books);

    /// <summary>What to start from with no goal set: the next dozen the reader has not reached.</summary>
    public static int FirstGoal(int finished) => Math.Min(MostBooks, (finished / 12 + 1) * 12);

    /// <summary>Today is one of the days left. Under a month of them, a monthly rate says nothing.</summary>
    private static string LeftOf(int books, int days)
    {
        var toGo = books == 1 ? "1 book to go" : $"{books} books to go";

        if (days <= 30)
        {
            return $"{toGo} in {Figures.Days(days)}.";
        }

        var aMonth = books * 30.4m / days;

        return aMonth < 1
            ? $"{toGo}, under one a month."
            : $"{toGo}, about {Figures.Trim(Math.Round(aMonth * 2, MidpointRounding.AwayFromZero) / 2)} a month.";
    }
}
