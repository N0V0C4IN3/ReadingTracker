using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class StatedDayTests
{
    private static readonly DateTimeOffset At = new(2026, 9, 21, 10, 0, 0, TimeSpan.Zero);

    private static SessionDay Day(params ReadingSessionView[] sessions) => Assert.Single(SessionDays.Of(sessions, TimeZoneInfo.Utc));

    [Fact]
    public void Starts_from_what_the_day_came_to()
    {
        var day = Day(LibrarySays.Session(At, 10, minutes: 20), LibrarySays.Session(At.AddHours(1), 5));
        var stated = new StatedDay(day, "Pages");

        Assert.Equal((15m, new DateOnly(2026, 9, 21), 20), (stated.Amount, stated.On, stated.Minutes));
        Assert.Equal(2, stated.Replaces.Count);
    }

    [Fact]
    public void Starts_from_nothing_when_the_day_cannot_be_said_in_the_books_unit()
    {
        var stated = new StatedDay(Day(LibrarySays.Session(At, 10)), "Percentage");

        Assert.Null(stated.Amount);
        Assert.False(stated.CanSave);
        Assert.Equal("Save", stated.Asks);
    }

    [Fact]
    public void Is_not_saved_on_a_day_to_come()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var stated = new StatedDay(Day(LibrarySays.Session(At, 10)), "Pages");

        Assert.True(stated.CanSave);
        stated.On = today;
        Assert.True(stated.CanSave);
        stated.On = today.AddDays(2);
        Assert.False(stated.CanSave);
    }

    [Theory]
    [InlineData(1, "Save 1 page")]
    [InlineData(5, "Save 5 pages")]
    public void Its_button_says_what_it_will_save(int amount, string asks) =>
        Assert.Equal(asks, new StatedDay(Day(LibrarySays.Session(At, 10)), "Pages") { Amount = amount }.Asks);

    [Fact]
    public void Is_sent_at_the_readers_own_midnight_and_without_minutes_nobody_gave()
    {
        var stated = new StatedDay(Day(LibrarySays.Session(At, 10)), "Pages") { On = new DateOnly(2026, 9, 20), Minutes = 0 };

        var session = stated.ToSession();

        Assert.Equal(new DateTime(2026, 9, 20), session.OccurredAt!.Value.DateTime);
        Assert.Null(session.DurationMinutes);
    }
}
