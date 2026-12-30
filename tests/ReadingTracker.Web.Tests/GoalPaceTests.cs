using System.Globalization;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class GoalPaceTests
{
    private static readonly DateOnly Sept20 = new(2026, 9, 20); // day 263 of 365

    [Fact]
    public void Says_how_many_would_be_on_pace_by_today()
    {
        Assert.Equal(18, GoalPace.Of(14, 24, Sept20).OnPaceToday); // 24 × 263/365 = 17.3, rounded up
    }

    [Theory]
    [InlineData(20, "2 ahead of pace")]
    [InlineData(19, "1 ahead of pace")]
    [InlineData(18, "On pace")]
    [InlineData(14, "4 behind pace")]
    [InlineData(17, "1 behind pace")]
    [InlineData(24, "Done for the year")]
    [InlineData(30, "Done for the year")]
    public void Says_where_the_reader_stands(int finished, string label)
    {
        Assert.Equal(label, GoalPace.Of(finished, 24, Sept20).Label);
    }

    [Fact]
    public void Counts_a_leap_year_by_its_own_length()
    {
        Assert.Equal(12, GoalPace.Of(0, 24, new DateOnly(2028, 7, 1)).OnPaceToday); // day 183 of 366
    }

    [Theory]
    [InlineData(17, true)]
    [InlineData(18, false)]
    [InlineData(20, false)]
    [InlineData(24, false)]
    public void Is_behind_only_when_short_of_the_pace(int finished, bool behind)
    {
        Assert.Equal(behind, GoalPace.Of(finished, 24, Sept20).Behind);
    }

    [Theory]
    [InlineData(14, 24, "10 books to go, about 3 a month.")] // 103 days, today included: 3.4 months
    [InlineData(14, 26, "12 books to go, about 3.5 a month.")]
    [InlineData(23, 24, "1 book to go, under one a month.")]
    [InlineData(24, 24, "Every book from here is extra.")]
    [InlineData(30, 24, "Every book from here is extra.")]
    public void Says_what_is_left_and_what_it_asks_of_a_month(int finished, int books, string left)
    {
        var here = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Equal(left, GoalPace.Of(finished, books, Sept20).Left);
        }
        finally
        {
            CultureInfo.CurrentCulture = here;
        }
    }

    [Theory]
    [InlineData(1, "10 books to go, about 10 a month.")]
    [InlineData(2, "10 books to go in 30 days.")]
    [InlineData(31, "10 books to go in 1 day.")]
    public void Counts_the_last_weeks_in_days(int december, string left)
    {
        Assert.Equal(left, GoalPace.Of(14, 24, new DateOnly(2026, 12, december)).Left);
    }

    [Theory]
    [InlineData(0, 12)]
    [InlineData(11, 12)]
    [InlineData(12, 24)]
    [InlineData(14, 24)]
    [InlineData(999, 1000)]
    public void Offers_a_first_goal_the_reader_has_not_passed(int finished, int offered)
    {
        Assert.Equal(offered, GoalPace.FirstGoal(finished));
    }

    [Theory]
    [InlineData(0, 24, 0)]
    [InlineData(14, 24, 58)]
    [InlineData(24, 24, 100)]
    [InlineData(30, 24, 100)]
    public void Fills_up_to_the_whole_goal_and_no_further(int finished, int books, int percent)
    {
        Assert.Equal(percent, GoalPace.Percent(finished, books));
    }
}
