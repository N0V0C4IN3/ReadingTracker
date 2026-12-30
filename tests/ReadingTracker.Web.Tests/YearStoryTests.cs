using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>Which cards a year's story has, and what it takes from the shelf and the goal.</summary>
public class YearStoryTests
{
    private static readonly Guid Dune = Guid.NewGuid();

    private static ReadingYear Year(int daysRead, decimal? pages = 20) => ReadingYear.From(
        2026,
        new ReadingSpan([new(Dune, "Dune")], [.. Enumerable.Range(0, daysRead).Select(n =>
            new SessionInPages(Dune, new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero).AddDays(n), pages, null, false))]),
        new DateOnly(2026, 9, 28),
        TimeZoneInfo.Utc);

    private static LibraryEntry Book(string status, string? finishedOn = null, Guid? id = null, string? cover = null) => new(
        id ?? Guid.NewGuid(), Guid.NewGuid(), status, "Pages", DateTimeOffset.UnixEpoch,
        finishedOn is null ? null : DateOnly.Parse(finishedOn), null, null,
        new BookDetails("A book", [], null, cover, null), null, null);

    [Fact]
    public void A_full_year_tells_every_card()
    {
        Assert.Equal(
            [StoryCard.Streak, StoryCard.Pages, StoryCard.EveryDay, StoryCard.When, StoryCard.MostRead, StoryCard.Finished, StoryCard.Kind, StoryCard.AllInOne],
            new YearStory(Year(20), [Book("Finished", "2026-03-20")], 24).Cards);
    }

    [Fact]
    public void A_year_with_nothing_logged_is_one_card()
    {
        Assert.Equal([StoryCard.Nothing], new YearStory(Year(0), [], 24).Cards);
    }

    [Fact]
    public void Leaves_out_what_there_is_nothing_to_say_on()
    {
        // Read, in pages nobody knows, for a few days; nothing finished.
        Assert.Equal(
            [StoryCard.Streak, StoryCard.EveryDay, StoryCard.AllInOne],
            new YearStory(Year(3, pages: null), [], null).Cards);
    }

    [Fact]
    public void Books_finished_with_no_session_logged_are_still_told()
    {
        Assert.Equal([StoryCard.Finished], new YearStory(Year(0), [Book("Finished", "2026-02-02")], null).Cards);
    }

    [Fact]
    public void Counts_the_books_finished_in_the_year_latest_first()
    {
        var story = new YearStory(
            Year(1),
            [
                Book("Finished", "2026-02-02"),
                Book("Finished", "2026-05-05"),
                Book("Finished", "2025-12-31"),
                Book("Finished"),
                Book("Reading"),
            ],
            null);

        Assert.Equal([new DateOnly(2026, 5, 5), new DateOnly(2026, 2, 2)], story.Finished.Select(book => book.FinishedOn!.Value));
        Assert.Equal(1, story.ReadingNow);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(3, "2 to go for your goal of 3.")]
    [InlineData(1, "That is your goal of 1, done.")]
    public void Says_where_the_goal_stands(int? goal, string? said)
    {
        Assert.Equal(said, new YearStory(Year(1), [Book("Finished", "2026-02-02")], goal).GoalSaid);
    }

    [Fact]
    public void Knows_the_cover_of_a_book_on_the_shelf()
    {
        var story = new YearStory(Year(20), [Book("Reading", id: Dune, cover: "cover")], null);

        Assert.Equal("cover", story.CoverOf(Dune));
        Assert.Null(story.CoverOf(Guid.NewGuid()));
        Assert.Equal(("cover", (int?)null), (story.MostRead?.Cover, story.MostRead?.Length));
    }

    private static LibraryEntry Of(int? pages, string? finished, Progress? progress = null) =>
        Book(finished is null ? "Reading" : "Finished", finished) with { EffectivePageCount = pages, Progress = progress };

    [Fact]
    public void A_book_finished_without_a_log_counts_in_full_in_the_month_it_was_finished()
    {
        var logged = Year(20);
        var story = new YearStory(
            logged,
            [
                Of(300, "2026-02-02"),
                Of(200, "2026-02-20"),
                Of(null, "2026-05-05"),
                Of(400, "2026-03-20", new Progress(100m, "Percentage", 100)),
                Of(500, "2025-12-31"),
                Of(600, null),
            ],
            null);

        Assert.Equal((2, 500m, logged.LoggedPages + 500m), (story.Unlogged.Count, story.UnloggedPages, story.Pages));
        Assert.Equal(logged.LoggedMonths[1].Pages + 500m, story.Months[1].Pages);
        Assert.Equal(logged.LoggedMonths[2], story.Months[2]);
        Assert.StartsWith("500 of them are from 2 books you finished without logging. On a day you logged, about ", StoryWords.Of(StoryCard.Pages, story).Says);
    }

    [Fact]
    public void A_year_of_books_and_no_log_has_its_pages_told()
    {
        var story = new YearStory(Year(0), [Of(300, "2026-02-02")], null);

        Assert.Equal([StoryCard.Pages, StoryCard.Finished], story.Cards);
        Assert.Equal(("300", "All of them are from a book you finished without logging."), (StoryWords.Of(StoryCard.Pages, story).Answer, StoryWords.Of(StoryCard.Pages, story).Says));
    }

    [Fact]
    public void A_log_of_next_to_nothing_is_not_said_as_no_pages_a_day()
    {
        var story = new YearStory(Year(1, pages: 0.3m), [Of(300, "2026-02-02")], null);

        Assert.Equal("All of them are from a book you finished without logging.", StoryWords.Of(StoryCard.Pages, story).Says);
    }

    [Fact]
    public void Nor_is_it_where_every_book_has_a_log()
    {
        var story = new YearStory(Year(12, pages: 0.1m), [], null);

        Assert.Equal("Under a page on a day you read, over 12 days.", StoryWords.Of(StoryCard.Pages, story).Says);
        Assert.DoesNotContain(story.Kind!.Reasons, reason => reason.Figure == "0");
    }
}
