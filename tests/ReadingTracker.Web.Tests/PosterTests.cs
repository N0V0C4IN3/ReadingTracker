using System.Text.Json;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>What the shared pictures say. How they are drawn is js/poster.js's.</summary>
public class PosterTests
{
    private static readonly Guid Dune = Guid.NewGuid();
    private static readonly Guid Emma = Guid.NewGuid();

    /// <summary>Days read in a row from 1 March 2026, a Sunday.</summary>
    private static YearStory Story(int daysRead, decimal? pages = 100, int finished = 0, DateOnly? today = null, bool twoBooks = false, string? category = null)
    {
        var days = Enumerable.Range(0, daysRead).Select(n => new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero).AddDays(n)).ToList();
        IEnumerable<SessionInPages> sessions = days.Select(at => new SessionInPages(Dune, at, pages, null, false));

        if (twoBooks)
        {
            sessions = sessions.Concat(days.Select(at => new SessionInPages(Emma, at, pages, null, false)));
        }

        var year = ReadingYear.From(2026, new ReadingSpan([new(Dune, "Dune"), new(Emma, "Emma")], [.. sessions]), today ?? new DateOnly(2026, 9, 28), TimeZoneInfo.Utc);

        return new YearStory(year, [.. Enumerable.Range(0, finished).Select(n => new LibraryEntry(
            Guid.NewGuid(), Guid.NewGuid(), "Finished", "Pages", DateTimeOffset.UnixEpoch, new DateOnly(2026, 2, 1), null, null,
            new BookDetails($"Book {n}", [], null, n == 0 ? null : $"https://covers.example/{n}", null, category is null ? null : [category]), null, null))], null);
    }

    [Theory]
    [InlineData(null, "I finished", "I am a", "My 2026 so far")]
    [InlineData("  ", "I finished", "I am a", "My 2026 so far")]
    [InlineData("Dana", "Dana finished", "Dana is a", "Dana’s 2026 so far")]
    public void Speaks_as_the_reader_or_of_them_by_name(string? name, string finished, string kind, string all)
    {
        var story = Story(20, finished: 2);

        Assert.Equal(finished, Poster.Of(StoryCard.Finished, story, name).Heading);
        Assert.Equal(kind, Poster.Of(StoryCard.Kind, story, name).Heading);
        Assert.Equal(all, Poster.Of(StoryCard.AllInOne, story, name).Heading);
        Assert.Equal(kind, Poster.Of(StoryCard.AllInOne, story, name).Bands[^1].Name);
    }

    [Fact]
    public void A_year_that_is_over_is_told_as_over()
    {
        var story = Story(20, today: new DateOnly(2027, 1, 5));

        Assert.Equal("I was a", Poster.Of(StoryCard.Kind, story, null).Heading);
        Assert.Equal("Dana was a", Poster.Of(StoryCard.Kind, story, "Dana").Heading);
        Assert.Equal("My 2026", Poster.Of(StoryCard.AllInOne, story, null).Heading);
        Assert.Equal("2026", Poster.Of(StoryCard.AllInOne, story, null).Period);
    }

    [Theory]
    [InlineData(1, "book\nin 2026")]
    [InlineData(2, "books\nin 2026")]
    public void Counts_the_books(int finished, string says)
    {
        var poster = Poster.Of(StoryCard.Finished, Story(3, finished: finished), null);

        Assert.Equal(($"{finished}", says), (poster.Figure, poster.Says));
    }

    [Fact]
    public void Shows_no_more_covers_than_can_be_told_apart_and_still_counts_them_all()
    {
        var poster = Poster.Of(StoryCard.Finished, Story(3, finished: 41), null);

        Assert.Equal((Poster.MostCovers, "41"), (poster.Books.Count, poster.Figure));
    }

    [Fact]
    public void Says_what_the_amber_rays_are()
    {
        Assert.EndsWith("The amber ones are days with Dune: 100% of the pages logged.", Poster.Of(StoryCard.Kind, Story(20), null).Says);
        Assert.EndsWith("The amber ones are days with two books or more: 100% of them.", Poster.Of(StoryCard.Kind, Story(20, twoBooks: true), null).Says);
    }

    [Fact]
    public void Names_the_favourite_genre_among_the_figures()
    {
        var bands = Poster.Of(StoryCard.AllInOne, Story(20, finished: 2, category: "Fantasy"), null).Bands;

        Assert.Equal(["Read", "Finished", "Favourite genre", "Longest streak", "Most read", "I am a"], bands.Select(band => band.Name));
        Assert.Equal(("rose", "Fantasy"), (bands[2].Colour, bands[2].Figure));
    }

    [Fact]
    public void Is_described_in_one_sentence_after_another() =>
        Assert.Equal("I finished 2 books in 2026.", Poster.Of(StoryCard.Finished, Story(3, finished: 2), null).Described);

    [Fact]
    public void A_long_title_is_shortened_so_the_share_after_it_is_still_read()
    {
        var year = ReadingYear.From(2026, new ReadingSpan([new(Dune, "The Strange and Surprising Adventures of a Mariner of York")],
            [.. Enumerable.Range(0, 20).Select(n => new SessionInPages(Dune, new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero).AddDays(n), 100, null, false))]),
            new DateOnly(2026, 9, 28), TimeZoneInfo.Utc);

        Assert.EndsWith("days with The Strange and Surprising Adventures of a…: 100% of the pages logged.", Poster.Of(StoryCard.Kind, new YearStory(year, [], null), null).Says);
    }

    [Fact]
    public void Leaves_out_a_band_there_is_no_figure_for()
    {
        Assert.Equal(["mint", "blue", "amber", "coral", "deep"], Poster.Of(StoryCard.AllInOne, Story(20, finished: 2), null).Bands.Select(band => band.Colour));
        Assert.Equal(["amber"], Poster.Of(StoryCard.AllInOne, Story(3, pages: null), null).Bands.Select(band => band.Colour));
    }

    [Fact]
    public void Figures_are_whole_and_grouped()
    {
        Assert.Equal(["2,000 pages", "1 book", "20 days", "Dune", "Deep Diver"], Poster.Of(StoryCard.AllInOne, Story(20, finished: 1), null).Bands.Select(band => band.Figure));
    }

    [Fact]
    public void Is_handed_over_with_each_cover_where_it_can_be_fetched()
    {
        var said = JsonDocument.Parse(Poster.Of(StoryCard.Finished, Story(3, finished: 2), null)
            .ToJson((cover, width) => [$"large {width} {cover}", cover])).RootElement;
        var books = said.GetProperty("books");

        Assert.Equal("Finished", said.GetProperty("card").GetString());
        Assert.Equal("reading-2026-books.png", said.GetProperty("fileName").GetString());
        Assert.Equal(0, books[0].GetProperty("covers").GetArrayLength());
        Assert.Equal("large 800 https://covers.example/1", books[1].GetProperty("covers")[0].GetString());
    }
}
