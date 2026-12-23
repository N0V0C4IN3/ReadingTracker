using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>What the cards of Your stats say, over the years that make them say it differently, and the marks drawn a day at a time.</summary>
public class StoryWordsTests
{
    private static readonly Guid Dune = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 9, 28);

    private static YearStory Story(int year, IEnumerable<(string Day, decimal? Pages)> read, int? goal = null, params LibraryEntry[] shelf) => new(
        ReadingYear.From(
            year,
            new ReadingSpan([new(Dune, "Dune")], [.. read.Select(day => new SessionInPages(Dune, DateTimeOffset.Parse($"{day.Day}T12:00:00Z"), day.Pages, null, false))]),
            Today,
            TimeZoneInfo.Utc),
        shelf,
        goal);

    private static LibraryEntry Book(string status, string? finishedOn = null, string title = "Dune") => new(
        Guid.NewGuid(), Guid.NewGuid(), status, "Pages", DateTimeOffset.UnixEpoch,
        finishedOn is null ? null : DateOnly.Parse(finishedOn), null, null,
        new BookDetails(title, [], null, null, null), null, null);

    [Fact]
    public void The_run_going_now_is_measured_against_the_longest()
    {
        var words = StoryWords.Of(StoryCard.Streak, Story(2026, [("2026-03-01", 5), ("2026-03-02", 5), ("2026-03-03", 5), ("2026-09-28", 5)]));

        Assert.Equal(("1", "day in a row"), (words.Answer, words.Unit));
        Assert.EndsWith("2 more ties your longest this year.", words.Says);
    }

    [Fact]
    public void The_run_going_now_can_be_the_longest()
    {
        Assert.EndsWith("your longest this year.", StoryWords.Of(StoryCard.Streak, Story(2026, [("2026-09-27", 5), ("2026-09-28", 5)])).Says);
    }

    [Fact]
    public void With_no_run_going_the_longest_is_told()
    {
        var words = StoryWords.Of(StoryCard.Streak, Story(2026, [("2026-03-01", 5), ("2026-03-02", 5), ("2026-05-01", 5)]));

        Assert.Equal(("2", "days in a row, at best"), (words.Answer, words.Unit));
        Assert.EndsWith("Read today to start a new streak.", words.Says);
    }

    [Fact]
    public void A_year_gone_by_is_told_in_the_past()
    {
        var story = Story(2025, [("2025-12-30", 5), ("2025-12-31", 5)]);

        Assert.EndsWith("You read on 2 days that year.", StoryWords.Of(StoryCard.Streak, story).Says);
        Assert.Contains("were your best day", StoryWords.Of(StoryCard.When, story).Says);
        Assert.Equal("Your 2025", StoryWords.Of(StoryCard.AllInOne, story).Question);
    }

    [Fact]
    public void Names_the_best_day_when_no_kind_of_reader_is_known()
    {
        Assert.Equal("Mondays", StoryWords.Of(StoryCard.When, Story(2026, [("2026-09-28", 5)])).Answer);
    }

    [Fact]
    public void One_book_finished_is_one_book()
    {
        var words = StoryWords.Of(StoryCard.Finished, Story(2026, [], 3, Book("Finished", "2026-02-02"), Book("Reading"), Book("Reading")));

        Assert.Equal(("1", "book", "2 to go for your goal of 3. 2 are open right now."), (words.Answer, words.Unit, words.Says));
    }

    [Fact]
    public void Books_finished_with_no_goal_in_a_year_gone_by_name_the_last()
    {
        Assert.Equal("The last one was Circe.", StoryWords.Of(StoryCard.Finished, Story(2025, [], null, Book("Finished", "2025-02-02"), Book("Finished", "2025-06-02", "Circe"))).Says);
    }

    [Fact]
    public void Hands_the_browser_a_mark_for_every_day_so_far()
    {
        var year = Story(2026, [("2026-01-02", 59.04m), ("2026-01-04", null), ("2026-01-05", 0.01m), ("2026-01-06", 7)]).Year;
        var marks = StoryMarks.Of(year, null).Split(',');

        Assert.Equal(year.DaysSoFar, marks.Length);
        Assert.Equal(["", "590", "", "0?", "1", "70", ""], marks.Take(7));
    }

    [Fact]
    public void Marks_the_days_that_make_the_kind()
    {
        // Every weekend day of the first ten weeks, and one Wednesday.
        var weekends = Enumerable.Range(0, 70).Select(n => new DateOnly(2026, 1, 1).AddDays(n)).Where(day => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        var story = Story(2026, [.. weekends.Append(new DateOnly(2026, 1, 7)).Select(day => ($"{day:yyyy-MM-dd}", (decimal?)20))]);

        Assert.Equal(ReaderType.Weekender, story.Kind!.Type);
        Assert.Equal(["200*", "200*", "", "", "200"], StoryMarks.Of(story.Year, story.Kind).Split(',')[2..7]);
    }
}
