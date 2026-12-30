using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class LogPlaceTests
{
    private static LogPlace InPages(int? pageCount, decimal read, Said? said = null) =>
        new("Pages", pageCount, AmountRead.Of(LibrarySays.Pages(read, pageCount is { } pages ? (int)(read / pages * 100) : null)), said);

    private static LogPlace InPercent(decimal read, int? pageCount = 223, Said? said = null) =>
        new("Percentage", pageCount, AmountRead.Of(LibrarySays.Percent(read, (int)read)), said);

    /// <summary>The same reader's place once Track by is changed under the open form: what they said stays.</summary>
    private static LogPlace Switched(LogPlace from, LogPlace to) => to with { Said = from.Said };

    [Fact]
    public void Starts_where_the_reader_is_with_nothing_to_log()
    {
        var place = InPages(223, 12);

        Assert.Equal((12, 0m), (place.Stop, place.Amount));
    }

    [Fact]
    public void Slid_to_a_page_it_logs_the_pages_since()
    {
        var place = InPages(223, 12);
        place = place with { Said = place.SlidTo(48) };

        Assert.Equal((48, 36m, 36m), (place.Stop, place.Amount, place.ToLog));
    }

    [Fact]
    public void Is_never_behind_what_was_read_already()
    {
        var place = InPages(223, 40);

        Assert.Equal(40, (place with { Said = place.SlidTo(3) }).Stop);
    }

    [Fact]
    public void To_percent_and_back_comes_to_the_very_same_page()
    {
        var pages = InPages(223, 12);
        pages = pages with { Said = pages.SlidTo(48) };

        var percent = Switched(pages, InPercent(5.38m));

        Assert.Equal(22, percent.Stop);
        Assert.Equal(48, Switched(percent, InPages(223, 12)).Stop);
    }

    [Fact]
    public void A_page_said_before_the_switch_is_logged_to_a_tenth_of_a_percent()
    {
        var pages = InPages(223, 12);
        pages = pages with { Said = pages.SlidTo(48) };

        // 36 of 223 pages is 16.14%.
        Assert.Equal(16.1m, Switched(pages, InPercent(5.38m)).ToLog);
    }

    [Fact]
    public void A_single_page_is_still_something_to_log_in_percent()
    {
        var pages = InPages(1000, 120);
        pages = pages with { Said = pages.SlidTo(121) };

        var percent = Switched(pages, InPercent(12, 1000));

        Assert.Equal((13, 0.1m), (percent.Stop, percent.ToLog));
    }

    [Fact]
    public void A_page_short_of_the_end_is_not_the_end()
    {
        var pages = InPages(223, 12);
        pages = pages with { Said = pages.SlidTo(222) };

        Assert.Equal(99, Switched(pages, InPercent(5.38m)).Stop);
    }

    [Fact]
    public void The_end_in_percent_is_the_whole_of_what_was_left()
    {
        var place = InPercent(5.38m);

        Assert.Equal(94.62m, (place with { Said = place.SlidTo(100) }).ToLog);
    }

    [Fact]
    public void With_no_page_count_a_book_in_pages_is_a_number()
    {
        var place = InPages(null, 40, new Said(12, "Pages"));

        Assert.Null(place.Range);
        Assert.Equal((12m, 12m), (place.Typed!.Value, place.ToLog));
    }

    [Fact]
    public void What_cannot_be_put_in_the_other_unit_is_not_guessed()
    {
        var place = InPercent(0, null, new Said(12, "Pages"));

        Assert.Equal(0, place.Amount);
    }

    [Theory]
    [InlineData(1, "Pages", "1 page")]
    [InlineData(36, "Pages", "36 pages")]
    [InlineData(0, "Pages", "0 pages")]
    [InlineData(12, "Percentage", "12%")]
    public void Says_an_amount_with_its_unit(int amount, string unit, string said) =>
        Assert.Equal(said, LogPlace.Much(amount, unit));

    [Fact]
    public void The_button_says_what_it_will_log()
    {
        var place = InPages(223, 12);

        Assert.Equal("Log 1 page", (place with { Said = place.SlidTo(13) }).Asks(phone: true));
        Assert.Equal("Log 36 pages", (place with { Said = place.SlidTo(48) }).Asks(phone: false));
    }

    [Fact]
    public void With_nothing_to_log_a_phones_button_says_what_to_do_first()
    {
        Assert.Equal("Slide to where you stopped", InPages(223, 12).Asks(phone: true));
        Assert.Equal("Say how much you read", InPages(null, 12).Asks(phone: true));
        Assert.Equal("Log 0 pages", InPages(223, 12).Asks(phone: false));
    }
}
