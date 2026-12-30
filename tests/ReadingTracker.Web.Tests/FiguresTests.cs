using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>How the page writes pages, days and time spent.</summary>
public class FiguresTests
{
    [Theory]
    [InlineData(0.3, "under a page")]
    [InlineData(0, "0 pages")]
    [InlineData(1, "1 page")]
    [InlineData(1.4, "1 page")]
    [InlineData(12.5, "13 pages")]
    public void Writes_pages_to_the_nearest_whole_one(double pages, string said)
    {
        Assert.Equal(said, Figures.Pages((decimal)pages));
    }

    /// <summary>The same in either language: a keyboard has one of the two, whatever the page is in.</summary>
    [Theory]
    [InlineData("12.5", 12.5)]
    [InlineData("12,5", 12.5)]
    [InlineData(" 12, ", 12.0)]
    [InlineData("186", 186.0)]
    [InlineData("", null)]
    [InlineData("1,200.5", null)]
    [InlineData("-3", null)]
    [InlineData("many", null)]
    public void Reads_a_number_typed_with_a_comma_or_a_point(string typed, double? number)
    {
        Assert.Equal((decimal?)number, Figures.Typed(typed));
    }

    [Theory]
    [InlineData("1,234", 1234.0)]
    [InlineData("1.234", 1234.0)]
    [InlineData("1 234", 1234.0)]
    [InlineData("1\u00a0234", 1234.0)]
    [InlineData("1,234,567", 1234567.0)]
    [InlineData("1234", 1234.0)]
    [InlineData("12,5", 12.5)]
    [InlineData("12.25", 12.25)]
    [InlineData("0.125", 0.125)]
    [InlineData("1,23", 1.23)]
    [InlineData("1 2", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Reads_pages_typed_with_their_thousands_apart(string? typed, double? number)
    {
        Assert.Equal((decimal?)number, Figures.TypedPages(typed));
    }

    [Theory]
    [InlineData(1, "1 day")]
    [InlineData(4, "4 days")]
    public void Writes_days(int days, string said)
    {
        Assert.Equal(said, Figures.Days(days));
    }

    [Theory]
    [InlineData(45, "45 min")]
    [InlineData(120, "2 h")]
    [InlineData(80, "1 h 20 min")]
    public void Writes_time_spent(int minutes, string said)
    {
        Assert.Equal(said, Figures.Duration(minutes));
    }

    [Theory]
    [InlineData(0, "today")]
    [InlineData(1, "yesterday")]
    [InlineData(5, "5 days ago")]
    [InlineData(13, "13 days ago")]
    [InlineData(14, "2 weeks ago")]
    [InlineData(21, "3 weeks ago")]
    [InlineData(41, "5 weeks ago")]
    [InlineData(42, "1 month ago")]
    [InlineData(59, "1 month ago")]
    [InlineData(60, "2 months ago")]
    [InlineData(364, "11 months ago")]
    [InlineData(365, "1 year ago")]
    [InlineData(800, "2 years ago")]
    public void Writes_how_long_ago(int days, string said)
    {
        var now = new DateTimeOffset(2026, 9, 29, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(said, Figures.Ago(now.AddDays(-days), now));
    }

    [Fact]
    public void Never_writes_a_time_in_the_future()
    {
        var now = new DateTimeOffset(2026, 9, 29, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal("today", Figures.Ago(now.AddDays(2), now));
    }

    [Theory]
    [InlineData(387, 21, "387 pages · added 3 weeks ago")]
    [InlineData(1, 0, "1 page · added today")]
    [InlineData(null, 2, "Added 2 days ago")]
    [InlineData(0, 2, "Added 2 days ago")]
    public void Says_what_a_book_not_yet_begun_has(int? pages, int daysAgo, string said)
    {
        var now = new DateTimeOffset(2026, 9, 29, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(said, Figures.Added(pages, now.AddDays(-daysAgo), now));
    }

    private static readonly DateTimeOffset Now = new(2026, 9, 21, 20, 0, 0, TimeSpan.FromHours(3));

    private static LibraryEntry Entry(Progress? progress, int? pages = 490, string status = "Reading", Bookmark? bookmark = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), status, "Pages", Now.AddDays(-30), null, null, pages,
            new BookDetails("Pachinko", ["Min Jin Lee"], null, null, pages), progress, bookmark);

    [Fact]
    public void Writes_what_a_percentage_comes_to_in_pages()
    {
        Assert.Equal("186 of 490 pages", Figures.PagesOf(Entry(LibrarySays.Pages(186, 38))));
        Assert.Equal("186 pages read", Figures.PagesOf(Entry(LibrarySays.Pages(186, null), pages: null)));
        Assert.Equal("read", Figures.PagesOf(Entry(LibrarySays.Percent(38, 38))));
        Assert.Equal("Set a page count to total this up", Figures.PagesOf(Entry(LibrarySays.CannotTotal, pages: null)));
        Assert.Equal("All 490 pages", Figures.PagesOf(Entry(LibrarySays.Pages(12, 2), status: "Finished")));
        Assert.Equal("All of it", Figures.PagesOf(Entry(LibrarySays.Nothing, pages: null, status: "Finished")));
    }

    [Theory]
    [InlineData(38, 0, "186 of 490 pages, from your e-reader today")]
    [InlineData(39, 3, "186 of 490 pages, from your e-reader on 18 Sep")]
    [InlineData(52, 0, "186 of 490 pages · e-reader at 52% today")]
    [InlineData(52, 400, "186 of 490 pages · e-reader at 52% on 17 Aug 2025")]
    public void Writes_the_pages_read_and_the_e_readers_place_as_one_line(int percent, int daysAgo, string said)
    {
        var entry = Entry(LibrarySays.Pages(186, 38), bookmark: new Bookmark(percent, Now.AddDays(-daysAgo)));

        Assert.Equal(said, Figures.ReadSoFar(entry, Now));
    }

    [Fact]
    public void Writes_whichever_of_the_two_there_is_and_nothing_with_neither()
    {
        var atThePlace = new Bookmark(52, Now);

        Assert.Equal("186 of 490 pages", Figures.ReadSoFar(Entry(LibrarySays.Pages(186, 38)), Now));
        Assert.Equal("e-reader at 52% today", Figures.ReadSoFar(Entry(LibrarySays.Nothing, bookmark: atThePlace), Now));
        Assert.Equal("Read, from your e-reader today", Figures.ReadSoFar(Entry(LibrarySays.Percent(52, 52), bookmark: atThePlace), Now));
        Assert.Null(Figures.ReadSoFar(Entry(LibrarySays.Nothing), Now));
    }

    [Fact]
    public void An_e_readers_day_is_the_readers_own()
    {
        // 22:30 UTC on the 20th is half past one on the 21st, three hours east.
        var reported = new DateTimeOffset(2026, 9, 20, 22, 30, 0, TimeSpan.Zero);

        Assert.Equal("e-reader at 52% today", Figures.ReadSoFar(Entry(LibrarySays.Nothing, bookmark: new Bookmark(52, reported)), Now));
    }

    [Theory]
    [InlineData(3.5, "3.5")]
    [InlineData(4, "4")]
    [InlineData(23.4, "23")]
    public void Writes_a_rate_of_pages_a_day(double rate, string said) => Assert.Equal(said, Figures.Rate((decimal)rate));

    [Theory]
    [InlineData(0, "Today")]
    [InlineData(3, "18 Sep")]
    [InlineData(400, "17 Aug 2025")]
    public void Writes_a_day_with_its_year_only_when_it_is_another(int daysAgo, string said)
    {
        var today = new DateOnly(2026, 9, 21);

        Assert.Equal(said, Figures.Day(today.AddDays(-daysAgo), today));
    }
}
