using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>
/// A year of reading, day by day: sessions placed on the reader's own days, the
/// streaks, the busiest day and the day of the week read most on.
/// </summary>
public class ReadingYearTests
{
    private static readonly Guid Dune = Guid.NewGuid();
    private static readonly Guid Piranesi = Guid.NewGuid();
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;
    private static readonly TimeZoneInfo PlusThree = TimeZoneInfo.CreateCustomTimeZone("plus-three", TimeSpan.FromHours(3), "+3", "+3");

    private static SessionInPages Read(Guid entry, string when, decimal? pages, int? minutes = null, bool fromDevice = false) =>
        new(entry, DateTimeOffset.Parse(when), pages, minutes, fromDevice);

    private static ReadingSpan Span(params SessionInPages[] sessions) => new([], sessions);

    private static ReadingYear Year(DateOnly today, params SessionInPages[] sessions) =>
        ReadingYear.From(2026, Span(sessions), today, Utc);

    [Fact]
    public void Adds_up_a_days_sittings_book_by_book()
    {
        var year = Year(new DateOnly(2026, 9, 28),
            Read(Dune, "2026-09-16T08:00:00Z", 20, 30),
            Read(Dune, "2026-09-16T21:00:00Z", 21, 25, fromDevice: true),
            Read(Piranesi, "2026-09-16T22:00:00Z", 23));

        var day = year.Days[new DateOnly(2026, 9, 16)];

        Assert.Equal(64m, day.Pages);
        Assert.Equal(55, day.Minutes);
        Assert.Equal([Dune, Piranesi], day.Books.Select(book => book.EntryId));
        Assert.True(day.Books[0].FromDevice);
    }

    [Fact]
    public void Puts_a_session_on_the_day_it_was_read_where_the_reader_is()
    {
        var year = ReadingYear.From(2026, Span(Read(Dune, "2026-03-01T22:30:00Z", 10)), new DateOnly(2026, 9, 28), PlusThree);

        Assert.Equal([new DateOnly(2026, 3, 2)], year.Days.Keys);
    }

    [Fact]
    public void A_day_read_in_unknown_pages_is_still_a_day_read()
    {
        var day = Year(new DateOnly(2026, 9, 28), Read(Dune, "2026-04-04T10:00:00Z", null)).Days.Values.Single();

        Assert.Equal(0m, day.Pages);
        Assert.Null(day.Books.Single().Pages);
        Assert.True(day.SomePagesUnknown);
    }

    [Fact]
    public void Counts_the_run_going_now_from_yesterday_until_today_is_read()
    {
        var today = new DateOnly(2026, 9, 28);
        var read = new[] { 24, 25, 26, 27 }.Select(day => Read(Dune, $"2026-09-{day}T10:00:00Z", 10)).ToArray();

        var streak = Year(today, read).Current!;

        Assert.Equal(new DateOnly(2026, 9, 24), streak.From);
        Assert.Equal(4, streak.Days);
    }

    [Fact]
    public void A_day_missed_ends_the_run()
    {
        var year = Year(new DateOnly(2026, 9, 28), Read(Dune, "2026-09-25T10:00:00Z", 10), Read(Dune, "2026-09-26T10:00:00Z", 10));

        Assert.Null(year.Current);
    }

    [Fact]
    public void Finds_the_longest_run_and_the_biggest_day()
    {
        var year = Year(new DateOnly(2026, 9, 28),
            Read(Dune, "2026-05-04T10:00:00Z", 10),
            Read(Dune, "2026-05-05T10:00:00Z", 148),
            Read(Dune, "2026-05-06T10:00:00Z", 10),
            Read(Dune, "2026-06-01T10:00:00Z", 10),
            Read(Dune, "2026-06-02T10:00:00Z", 10));

        Assert.Equal(new Streak(new DateOnly(2026, 5, 4), new DateOnly(2026, 5, 6)), year.Longest);
        Assert.Equal(new DateOnly(2026, 5, 5), year.BiggestDay!.Date);
        Assert.Equal(5, year.DaysRead);
    }

    [Fact]
    public void A_year_gone_by_runs_to_its_last_day_and_has_no_run_going()
    {
        var year = ReadingYear.From(2025, Span(Read(Dune, "2025-12-31T10:00:00Z", 10)), new DateOnly(2026, 1, 1), Utc);

        Assert.Equal(365, year.DaysSoFar);
        Assert.False(year.IsCurrent);
        Assert.Null(year.Current);
    }

    [Fact]
    public void Adds_up_the_year_and_each_month()
    {
        var year = Year(new DateOnly(2026, 9, 28),
            Read(Dune, "2026-01-05T10:00:00Z", 10.5m),
            Read(Dune, "2026-01-06T10:00:00Z", 9.5m),
            Read(Piranesi, "2026-03-01T10:00:00Z", 40),
            Read(Piranesi, "2026-03-02T10:00:00Z", null));

        Assert.Equal(60m, year.Pages);
        Assert.Equal([20m, 0m, 40m], year.Months.Take(3).Select(month => month.Pages));
        Assert.False(year.Months[8].Ahead);
        Assert.True(year.Months[9].Ahead);
        // The day of unknown pages does not water the average down.
        Assert.Equal(20m, year.PagesPerDayRead);
    }

    [Fact]
    public void Known_pages_are_kept_beside_a_sitting_of_unknown_ones()
    {
        var day = Year(new DateOnly(2026, 9, 28),
            Read(Dune, "2026-05-05T10:00:00Z", null),
            Read(Dune, "2026-05-05T12:00:00Z", 30),
            Read(Dune, "2026-05-05T14:00:00Z", null)).Days.Values.Single();

        Assert.Equal((30m, true), (day.Pages, day.SomePagesUnknown));
        Assert.Equal("30 pages and some unknown", StoryWords.PagesOn(day));
    }

    [Fact]
    public void Two_weekdays_close_together_are_told_apart()
    {
        // The first Monday and the first Saturday of a week: 17.6 and 18.4 are both 18 when rounded.
        var year = Year(new DateOnly(2026, 1, 11), Read(Dune, "2026-01-05T12:00:00Z", 17.6m), Read(Dune, "2026-01-10T12:00:00Z", 36.8m));

        Assert.Equal(DayOfWeek.Saturday, year.BestWeekday.Day);
    }

    [Fact]
    public void Puts_the_book_with_the_most_pages_first()
    {
        var books = Year(new DateOnly(2026, 9, 28),
            Read(Dune, "2026-01-05T10:00:00Z", 30),
            Read(Piranesi, "2026-01-05T20:00:00Z", 25),
            Read(Piranesi, "2026-01-06T10:00:00Z", 15)).Books;

        Assert.Equal([new BookOverYear(Piranesi, 40, 2, 25), new BookOverYear(Dune, 30, 1, 30)], books);
    }

    [Fact]
    public void One_day_far_past_the_rest_does_not_set_the_scale()
    {
        var days = Enumerable.Range(1, 28).Select(day => Read(Dune, $"2026-02-{day:00}T10:00:00Z", 20)).ToArray();

        Assert.Equal(20m, Year(new DateOnly(2026, 9, 28), days).BigDay);
        Assert.Equal(30m, Year(new DateOnly(2026, 9, 28), [.. days, Read(Dune, "2026-03-01T10:00:00Z", 900)]).BigDay);
        Assert.Equal(0m, Year(new DateOnly(2026, 9, 28)).BigDay);
    }

    [Fact]
    public void Leaves_out_a_day_that_has_not_come_yet()
    {
        // A device with its clock ahead, say.
        var year = Year(new DateOnly(2026, 9, 28), Read(Dune, "2026-09-30T10:00:00Z", 40));

        Assert.Empty(year.Days);
        Assert.Null(year.BiggestDay);
    }

    [Fact]
    public void Opens_on_today_when_read_on_else_the_last_day_read()
    {
        var today = new DateOnly(2026, 9, 28);

        Assert.Equal(today, Year(today, Read(Dune, "2026-09-28T08:00:00Z", 10)).FirstPicked);
        Assert.Equal(new DateOnly(2026, 9, 20), Year(today, Read(Dune, "2026-09-20T08:00:00Z", 10)).FirstPicked);
        Assert.Equal(today, Year(today).FirstPicked);
    }

    [Fact]
    public void Names_a_book_by_its_title_and_one_catalog_could_not_name_as_a_book()
    {
        var year = ReadingYear.From(2026, new ReadingSpan([new(Dune, "Dune"), new(Piranesi, null)], []), new DateOnly(2026, 9, 28), Utc);

        Assert.Equal("Dune", year.TitleOf(Dune));
        Assert.Equal("A book", year.TitleOf(Piranesi));
    }

    [Fact]
    public void Averages_each_weekday_over_every_one_of_it_so_far()
    {
        // Sundays so far to 11 January: the 4th and the 11th. 60 pages on one of them is 30 a Sunday.
        var year = Year(new DateOnly(2026, 1, 11), Read(Dune, "2026-01-04T10:00:00Z", 60));

        Assert.Equal(30m, year.ByWeekday.Single(day => day.Day == DayOfWeek.Sunday).Pages);
        Assert.Equal(0m, year.ByWeekday.Single(day => day.Day == DayOfWeek.Monday).Pages);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(100)]
    [InlineData(365)]
    public void Counts_every_weekday_there_has_been(int days)
    {
        // Seven pages every day so far: whatever the day of the week, seven on average, or none of it yet.
        var first = new DateOnly(2026, 1, 1);
        var year = Year(first.AddDays(days - 1), [.. Enumerable.Range(0, days).Select(n => Read(Dune, $"{first.AddDays(n):yyyy-MM-dd}T10:00:00Z", 7))]);

        Assert.All(year.ByWeekday, day => Assert.True(day.Pages == 7 || (day.Pages == 0 && days < 7)));
        Assert.Equal(Math.Min(7, days), year.ByWeekday.Count(day => day.Pages == 7));
    }

    [Fact]
    public void Asks_for_the_year_from_midnight_to_midnight_where_the_reader_is()
    {
        var (from, to) = ReadingYear.Span(2026, PlusThree);

        Assert.Equal(DateTimeOffset.Parse("2025-12-31T21:00:00Z"), from);
        Assert.Equal(DateTimeOffset.Parse("2026-12-31T21:00:00Z"), to);
    }
}
