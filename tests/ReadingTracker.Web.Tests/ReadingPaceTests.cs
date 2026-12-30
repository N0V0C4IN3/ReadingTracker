using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class ReadingPaceTests
{
    private static readonly DateOnly Today = new(2026, 9, 21);

    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    private static LibraryEntry Entry(
        string status = "Reading",
        int addedDaysAgo = 30,
        DateOnly? finishedOn = null,
        int? pageCount = 300,
        decimal? amountRead = null,
        string? unit = "Pages",
        int? percent = null) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            status,
            "Pages",
            At(addedDaysAgo),
            finishedOn,
            null,
            pageCount,
            null,
            amountRead is null && percent is null ? null : new Progress(amountRead, amountRead is null ? null : unit, percent),
            null);

    private static ReadingSessionView Session(int daysAgo, decimal amount = 10, string unit = "Pages") =>
        LibrarySays.Session(At(daysAgo), amount, unit);

    /// <summary>Mid-morning on that day, so the day is the same in any nearby zone.</summary>
    private static DateTimeOffset At(int daysAgo) =>
        new(Today.AddDays(-daysAgo).ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero);

    [Fact]
    public void A_book_with_no_sessions_has_no_days_read_and_no_rate()
    {
        var pace = ReadingPace.Of(Entry(addedDaysAgo: 5), [], Today, Utc);

        // The day it was added says nothing about reading: no days read, not five.
        Assert.Null(pace.Started);
        Assert.Null(pace.DaysRead);
        Assert.True(pace.NothingLogged);
        Assert.Null(pace.PagesADay);
        Assert.Null(pace.FinishOn);
    }

    [Fact]
    public void One_session_today_is_one_day_read_and_no_rate_yet()
    {
        var pace = ReadingPace.Of(Entry(amountRead: 40), [Session(0, 40)], Today, Utc);

        Assert.Equal(Today, pace.Started);
        Assert.Equal(1, pace.DaysRead);
        Assert.Null(pace.PagesADay);
        Assert.Null(pace.FinishOn);
    }

    [Fact]
    public void A_normal_run_has_a_rate_over_the_days_since_the_first_session_and_a_forecast()
    {
        // 90 pages over the 10 days since the first session: 9 a day, 210 to go, 24 more days.
        var sessions = new[] { Session(10, 30), Session(6, 30), Session(1, 30) };

        var pace = ReadingPace.Of(Entry(pageCount: 300, amountRead: 90), sessions, Today, Utc);

        Assert.Equal(Today.AddDays(-10), pace.Started);
        Assert.Equal(3, pace.DaysRead);
        Assert.Equal(9m, pace.PagesADay);
        Assert.Equal(Today.AddDays(24), pace.FinishOn);
    }

    [Fact]
    public void Started_is_the_earliest_session_whatever_order_they_came_in()
    {
        var sessions = new[] { Session(2, 10), Session(8, 10), Session(4, 10) };

        var pace = ReadingPace.Of(Entry(amountRead: 30), sessions, Today, Utc);

        Assert.Equal(Today.AddDays(-8), pace.Started);
    }

    [Fact]
    public void A_finished_book_is_measured_to_the_day_it_was_finished_and_has_no_forecast()
    {
        var finishedOn = Today.AddDays(-3);
        var sessions = new[] { Session(13, 100), Session(3, 200) };

        var pace = ReadingPace.Of(
            Entry(status: "Finished", finishedOn: finishedOn, pageCount: 300, amountRead: 300),
            sessions,
            Today,
            Utc);

        // Read on two days; the rate is over the ten from the first session to Finished on, not thirteen to today.
        Assert.Equal(2, pace.DaysRead);
        Assert.Equal(30m, pace.PagesADay);
        Assert.Null(pace.FinishOn);
    }

    /// <summary>
    /// Finished on a day nobody knows: how fast cannot be said. Not measured up to today, which
    /// would stretch a book read years ago over all the time since. The days it was read on are
    /// still known.
    /// </summary>
    [Fact]
    public void A_book_finished_on_an_unknown_day_has_its_days_read_but_no_rate()
    {
        var pace = ReadingPace.Of(
            Entry(status: "Finished", finishedOn: null, pageCount: 300, amountRead: 300),
            [Session(400, 300)],
            Today,
            Utc);

        Assert.False(pace.NothingLogged);
        Assert.Equal(1, pace.DaysRead);
        Assert.Null(pace.PagesADay);
        Assert.Null(pace.FinishOn);
    }

    /// <summary>The usual undated finish: an import, with no reading logged here at all.</summary>
    [Fact]
    public void An_imported_book_finished_on_an_unknown_day_with_nothing_logged_has_no_rate()
    {
        var pace = ReadingPace.Of(Entry(status: "Finished", finishedOn: null, pageCount: 300), [], Today, Utc);

        Assert.Null(pace.DaysRead);
        Assert.Null(pace.PagesADay);
        Assert.Null(pace.FinishOn);
    }

    [Fact]
    public void A_book_finished_the_day_it_was_started_was_read_on_one_day()
    {
        var pace = ReadingPace.Of(
            Entry(status: "Finished", finishedOn: Today, pageCount: 120, amountRead: 120),
            [Session(0, 120)],
            Today,
            Utc);

        Assert.Equal(1, pace.DaysRead);
        Assert.Equal(120m, pace.PagesADay);
    }

    [Fact]
    public void An_unknown_length_gives_no_rate_and_no_forecast()
    {
        var pace = ReadingPace.Of(Entry(pageCount: null, amountRead: 90), [Session(10, 90)], Today, Utc);

        Assert.Equal(90m, pace.PagesRead);
        Assert.Null(pace.PageCount);
        Assert.Null(pace.PagesADay);
        Assert.Null(pace.FinishOn);
    }

    [Fact]
    public void An_amount_read_in_percent_of_a_known_length_has_a_rate_in_pages_and_a_forecast()
    {
        // 30% of 300 pages is 90 pages, over the ten days since: 9 a day, and 210 to go is 24 days.
        var pace = ReadingPace.Of(
            Entry(amountRead: 30, unit: "Percentage", percent: 30),
            [LibrarySays.Session(At(10), 20, "Percentage", pages: 60), LibrarySays.Session(At(4), 10, "Percentage", pages: 30)],
            Today,
            Utc);

        Assert.Equal(9m, pace.PagesADay);
        Assert.Equal(Today.AddDays(24), pace.FinishOn);
        // The figure itself stays a percent: pages are only how the pace is measured.
        Assert.Null(pace.PagesRead);
    }

    [Fact]
    public void Pages_worked_out_from_percent_stop_at_the_whole_book()
    {
        var pace = ReadingPace.Of(
            Entry(amountRead: 100, unit: "Percentage", percent: 100),
            [LibrarySays.Session(At(10), 60, "Percentage", pages: 180), LibrarySays.Session(At(5), 60, "Percentage", pages: 180)],
            Today,
            Utc);

        Assert.Equal(30m, pace.PagesADay);
        Assert.Equal(Today, pace.FinishOn);
    }

    [Fact]
    public void A_percent_book_is_paced_by_its_exact_percent_not_the_whole_one()
    {
        // 13.5% of 200 pages is 27, over nine days: 3 a day. The whole 14% would make it 28.
        var pace = ReadingPace.Of(
            Entry(pageCount: 200, amountRead: 13.5m, unit: "Percentage", percent: 14),
            [Session(9, 13.5m, "Percentage")],
            Today,
            Utc);

        Assert.Equal(3m, pace.PagesADay);
    }

    [Fact]
    public void A_percent_book_has_a_rate_even_when_its_sessions_carry_no_pages()
    {
        // Catalog did not answer when the sessions were asked for, so none says its pages; the
        // entry still knows the length, and that is enough.
        var pace = ReadingPace.Of(
            Entry(amountRead: 30, unit: "Percentage", percent: 30),
            [Session(10, 30, "Percentage")],
            Today,
            Utc);

        Assert.Equal(9m, pace.PagesADay);
    }

    [Fact]
    public void An_amount_read_in_percent_begun_today_has_its_rate_from_tomorrow()
    {
        var pace = ReadingPace.Of(
            Entry(amountRead: 5, unit: "Percentage", percent: 5),
            [LibrarySays.Session(At(0), 5, "Percentage", pages: 15)],
            Today,
            Utc);

        Assert.Null(pace.PagesADay);
    }

    [Fact]
    public void An_amount_read_in_percent_of_an_unknown_length_gives_no_rate_for_want_of_a_page_count()
    {
        var pace = ReadingPace.Of(
            Entry(pageCount: null, amountRead: 30, unit: "Percentage", percent: 30),
            [Session(10, 30, "Percentage")],
            Today,
            Utc);

        Assert.Null(pace.PagesADay);
        Assert.Null(pace.FinishOn);
        Assert.Equal(1, pace.DaysRead);
    }

    [Fact]
    public void The_finish_date_rounds_a_part_day_up_to_the_next_whole_one()
    {
        // 100 pages in 8 days is 12.5 a day; 200 to go is 16 days exactly, 201 is 16.08 — so 17.
        var pace = ReadingPace.Of(Entry(pageCount: 301, amountRead: 100), [Session(8, 100)], Today, Utc);

        Assert.Equal(12.5m, pace.PagesADay);
        Assert.Equal(Today.AddDays(17), pace.FinishOn);
    }

    [Fact]
    public void A_book_read_to_the_end_but_not_marked_finished_is_forecast_for_today()
    {
        var pace = ReadingPace.Of(Entry(pageCount: 300, amountRead: 300), [Session(5, 300)], Today, Utc);

        Assert.Equal(Today, pace.FinishOn);
    }

    [Fact]
    public void Session_days_are_the_readers_days_not_utc()
    {
        // 23:30 UTC yesterday is already today in Kyiv (UTC+3), so the reader started today.
        var lateLastNight = new DateTimeOffset(Today.AddDays(-1).ToDateTime(new TimeOnly(23, 30)), TimeSpan.Zero);
        var kyiv = TimeZoneInfo.CreateCustomTimeZone("kyiv", TimeSpan.FromHours(3), "Kyiv", "Kyiv");
        var session = new ReadingSessionView(Guid.NewGuid(), 10, "Pages", "Reader", lateLastNight, null, null, 10);

        var pace = ReadingPace.Of(Entry(amountRead: 10), [session], Today, kyiv);

        Assert.Equal(Today, pace.Started);
        Assert.Null(pace.PagesADay);
    }

    [Fact]
    public void Two_sessions_on_one_day_count_as_one_day_read()
    {
        var sessions = new[] { Session(4, 10), Session(4, 15), Session(2, 10), Session(2, 5), Session(1, 10) };

        var pace = ReadingPace.Of(Entry(amountRead: 50), sessions, Today, Utc);

        Assert.Equal(3, pace.DaysRead);
    }

    [Fact]
    public void Days_read_are_the_readers_days_not_utc()
    {
        // 20:00 and 21:30 UTC are one day in UTC, but in Kyiv (UTC+3) they are 23:00 and 00:30
        // the next day: two days read there, not one.
        var day = Today.AddDays(-3).ToDateTime(TimeOnly.MinValue);
        var kyiv = TimeZoneInfo.CreateCustomTimeZone("kyiv", TimeSpan.FromHours(3), "Kyiv", "Kyiv");
        var sessions = new[]
        {
            LibrarySays.Session(new DateTimeOffset(day.AddHours(20), TimeSpan.Zero), 10, "Pages"),
            LibrarySays.Session(new DateTimeOffset(day.AddHours(21.5), TimeSpan.Zero), 10, "Pages"),
        };

        Assert.Equal(1, ReadingPace.Of(Entry(amountRead: 20), sessions, Today, Utc).DaysRead);
        Assert.Equal(2, ReadingPace.Of(Entry(amountRead: 20), sessions, Today, kyiv).DaysRead);
    }

    [Fact]
    public void A_session_late_in_the_evening_counts_for_that_day_not_the_next_in_utc()
    {
        // 23:30 in New York (UTC-5) is 04:30 UTC the next day, the same UTC day as the next
        // morning's 08:00 there: one day in UTC, but an evening and the next morning to the reader.
        var newYork = TimeZoneInfo.CreateCustomTimeZone("new-york", TimeSpan.FromHours(-5), "New York", "New York");
        var evening = new DateTimeOffset(Today.AddDays(-2).ToDateTime(new TimeOnly(23, 30)), TimeSpan.FromHours(-5));
        var sessions = new[]
        {
            LibrarySays.Session(evening, 10, "Pages"),
            LibrarySays.Session(evening.AddHours(8.5), 10, "Pages"),
        };

        Assert.Equal(1, ReadingPace.Of(Entry(amountRead: 20), sessions, Today, Utc).DaysRead);
        Assert.Equal(2, ReadingPace.Of(Entry(amountRead: 20), sessions, Today, newYork).DaysRead);
    }

    [Fact]
    public void The_day_a_book_was_added_has_no_effect_on_days_read()
    {
        var sessions = new[] { Session(6, 10), Session(3, 10) };

        var addedLongAgo = ReadingPace.Of(Entry(addedDaysAgo: 500, amountRead: 20), sessions, Today, Utc);
        var addedJustBefore = ReadingPace.Of(Entry(addedDaysAgo: 6, amountRead: 20), sessions, Today, Utc);

        Assert.Equal(2, addedLongAgo.DaysRead);
        Assert.Equal(2, addedJustBefore.DaysRead);
    }

    [Theory]
    [InlineData("WantToRead")]
    [InlineData("Reading")]
    [InlineData("OnHold")]
    [InlineData("Dropped")]
    [InlineData("Finished")]
    public void A_book_with_no_sessions_has_no_days_read_in_any_status(string status)
    {
        var finishedOn = status == "Finished" ? Today.AddDays(-2) : (DateOnly?)null;

        var pace = ReadingPace.Of(Entry(status: status, addedDaysAgo: 400, finishedOn: finishedOn), [], Today, Utc);

        Assert.Null(pace.DaysRead);
        Assert.True(pace.NothingLogged);
    }

    [Theory]
    [InlineData("OnHold")]
    [InlineData("Dropped")]
    public void A_paused_book_keeps_the_days_it_was_read_on_and_does_not_grow(string status)
    {
        var sessions = new[] { Session(400, 20), Session(398, 20) };
        var entry = Entry(status: status, addedDaysAgo: 410, amountRead: 40);

        var now = ReadingPace.Of(entry, sessions, Today, Utc);
        var aMonthOn = ReadingPace.Of(entry, sessions, Today.AddDays(30), Utc);

        Assert.Equal(2, now.DaysRead);
        Assert.False(now.NothingLogged);
        Assert.Equal(2, aMonthOn.DaysRead);
    }

    [Fact]
    public void The_rate_still_divides_by_the_calendar_days_not_the_days_read()
    {
        // 300 pages on three days spread over thirty: 10 a day, not 100.
        var sessions = new[] { Session(30, 100), Session(15, 100), Session(1, 100) };

        var pace = ReadingPace.Of(Entry(pageCount: 600, amountRead: 300), sessions, Today, Utc);

        Assert.Equal(3, pace.DaysRead);
        Assert.Equal(10m, pace.PagesADay);
        Assert.Equal(Today.AddDays(30), pace.FinishOn);
    }

    [Theory]
    [InlineData(100_000)]
    [InlineData(int.MaxValue)]
    public void A_forecast_past_the_end_of_the_calendar_is_not_given(int pageCount)
    {
        var pace = ReadingPace.Of(Entry(pageCount: pageCount, amountRead: 1), [Session(40, 1)], Today, Utc);

        Assert.Null(pace.FinishOn);
        Assert.Equal(1 / 40m, pace.PagesADay);
    }

    [Fact]
    public void A_forecast_can_be_the_calendars_last_day_and_not_the_day_after()
    {
        // A page a day, so the days left are the pages left.
        var daysLeft = DateOnly.MaxValue.DayNumber - Today.DayNumber;

        Assert.Equal(DateOnly.MaxValue, ReadingPace.Of(Entry(pageCount: daysLeft + 1, amountRead: 1), [Session(1, 1)], Today, Utc).FinishOn);
        Assert.Null(ReadingPace.Of(Entry(pageCount: daysLeft + 2, amountRead: 1), [Session(1, 1)], Today, Utc).FinishOn);
    }
}
