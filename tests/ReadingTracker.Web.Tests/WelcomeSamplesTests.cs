using ReadingTracker.Web.Components;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>The welcome page's cards are the app's own, so what they show has to be what the app would say.</summary>
public class WelcomeSamplesTests
{
    [Fact]
    public void The_year_is_231_days_whatever_day_it_is()
    {
        Assert.Equal(231, WelcomeSamples.Year.Year.DaysRead);
    }

    [Fact]
    public void A_finished_book_has_its_day_and_no_other_does()
    {
        var finished = WelcomeSamples.WithStatus(WelcomeSamples.Wanted, "Finished");

        Assert.Equal(DateOnly.FromDateTime(DateTime.Today), finished.FinishedOn);
        Assert.Null(WelcomeSamples.WithStatus(finished, "Reading").FinishedOn);
    }

    [Fact]
    public void The_book_being_logged_is_at_the_percentage_its_pages_come_to()
    {
        Assert.Equal(WelcomeSamples.Logging.Read.PercentComplete, (int)(WelcomeSamples.Logging.Read.PagesRead! * 100 / WelcomeSamples.Logging.Pages));
    }

    [Theory]
    [InlineData("2026-12-28T00:00:00", "2026-12-28T00:00:00")]
    [InlineData("2026-12-28T00:35:29", "2026-12-28T00:00:00")]
    [InlineData("2026-12-28T21:00:00", "2026-12-28T20:20:00")]
    public void The_e_reader_was_used_today(string now, string used) =>
        Assert.Equal(DateTime.Parse(used), WelcomeSamples.LastUsedToday(DateTimeOffset.Parse(now)).LastUsedAt!.Value.DateTime);
}
