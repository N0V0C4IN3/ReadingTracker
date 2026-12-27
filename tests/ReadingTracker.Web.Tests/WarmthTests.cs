using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class WarmthTests
{
    [Fact]
    public void A_book_goes_from_the_shelfs_green_to_the_finished_amber()
    {
        Assert.Equal(["#8ec5a4", "#a6cb92", "#b7cc86", "#c8cc7a", "#e4c65f"], new decimal?[] { 0, 31, 46, 73, 85 }.Select(Warmth.Of));
        Assert.Equal(Warmth.Of(80), Warmth.Of(100));
    }

    [Fact]
    public void An_amount_with_no_percent_is_the_shelfs_green() => Assert.Equal(Warmth.Of(0), Warmth.Of(null));
}
