using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>Which genre a book's categories, as Google Books gives them, put it in.</summary>
public class GenreTests
{
    [Theory]
    [InlineData("Fantasy", "Fiction|Literary|Fantasy|Dark Fantasy|Magical Realism")] // Piranesi
    [InlineData("Fantasy", "Juvenile Fiction|Fantasy & Magic")]
    [InlineData("Fantasy", "Juvenile Fiction|School & Education|Fantasy|Science Fiction")]
    [InlineData("Fantasy", "Fiction|Fantasy|Epic|Paranormal|Literary")]
    [InlineData("Classics", "Fiction|Classics|Literary|Dystopian")] // 1984
    [InlineData("Classics", "Fiction|Classics|Fantasy|Contemporary|Historical|Urban|Romance|Literary")]
    [InlineData("Science fiction", "Fiction|Thrillers|Technological|Suspense|Science Fiction|Action & Adventure")]
    [InlineData("Science fiction", "Fiction|Fantasy|Science Fiction|Apocalyptic & Post-Apocalyptic|Dystopian")]
    [InlineData("Science fiction", "Fiction|Visionary & Metaphysical|Occult & Supernatural|Time Travel|Historical|Literary|Thrillers|Suspense")]
    [InlineData("Horror", "Fiction|Thrillers|Horror|Supernatural|Crime|Psychological|Mystery & Detective|Private Investigators")]
    [InlineData("Crime & thrillers", "Fiction|Mystery & Detective|Police Procedural|Thrillers|Suspense|Crime")]
    [InlineData("Programming", "Computers|Software Development & Engineering|Quality Assurance & Testing")]
    [InlineData("Programming", "Computers|Business & Productivity Software|Databases|Data Science|Data Modeling & Design")]
    [InlineData("Business", "Business & Economics|E-Commerce|Online Trading|Investments & Securities|Futures|Banks & Banking|Industries|Computers & Information Technology")]
    [InlineData("Biography", "Biography & Autobiography|Entertainment & Performing Arts|Memoirs|Performing Arts|Film")]
    [InlineData("Psychology", "Psychology|Cognitive Psychology & Cognition|Business & Economics|Decision-Making & Problem Solving")]
    [InlineData("Food & drink", "Cooking|Beverages|Alcoholic|Wine|Reference|Personal & Practical Guides")]
    [InlineData("Self-help", "Self-Help")]
    [InlineData("Society", "True Crime|Murder|Serial Killers")]
    [InlineData("Crime & thrillers", "Fiction|True Crime")]
    [InlineData("Psychology", "Non-Fiction|Psychology")]
    [InlineData("History", "Non fiction|History")]
    [InlineData("Children’s books", "Juvenile Nonfiction|Animals")]
    [InlineData(null, "Non-Fiction")]
    [InlineData("Essays & criticism", "Literary Criticism|European|Language Arts & Disciplines|Linguistics")]
    [InlineData("Fiction", "Fiction|Literary|Psychological|Family Life")]
    [InlineData("Children’s books", "Juvenile Fiction|Animals")]
    [InlineData(null, "Language Arts & Disciplines|Literacy")]
    [InlineData(null, "")]
    public void Sorts_a_book_by_its_categories(string? genre, string categories) =>
        Assert.Equal(genre, Genre.Of(categories.Split('|', StringSplitOptions.RemoveEmptyEntries)));

    [Fact]
    public void A_book_nobody_described_has_none() => Assert.Null(Genre.Of(null));

    [Theory]
    [InlineData("Artificial Intelligence")]
    [InlineData("Party Planning")]
    public void A_word_inside_another_is_not_that_word(string category) => Assert.Null(Genre.Of([category]));

    private static YearStory Story(int year, params string?[] categories) => new(
        ReadingYear.From(year, new ReadingSpan([], []), new DateOnly(2026, 12, 23), TimeZoneInfo.Utc),
        [.. categories.Select((category, n) => new LibraryEntry(
            Guid.NewGuid(), Guid.NewGuid(), "Finished", "Pages", DateTimeOffset.UnixEpoch, new DateOnly(year, 1, 1).AddDays(300 - n), null, null,
            new BookDetails($"Book {n}", [], null, null, null, category is null ? null : [category]), null, null))],
        null);

    [Theory]
    [InlineData("4 of your 11 books. Classics and horror come next, with 3 each.", "Fantasy", "Classics", "Horror", "Fantasy", "Classics", "Horror", "Fantasy", "Classics", "Horror", "Fantasy", null)]
    [InlineData("2 of your 3 books. Horror comes next, with 1.", "Fantasy", "Horror", "Fantasy")]
    [InlineData("2 of your 5 books. 3 others come next, with 1 each.", "Fantasy", "Horror", "Fantasy", "Classics", "Poetry")]
    [InlineData("2 of your 4 books. As many were horror.", "Fantasy", "Horror", "Fantasy", "Horror")]
    [InlineData("2 of your 6 books. As many were horror, and as many poetry.", "Fantasy", "Horror", "Fantasy", "Horror", "Poetry", "Poetry")]
    [InlineData("Every one of your 2 books.", "Fantasy", "Fantasy")]
    public void Says_how_the_genres_compare(string said, params string?[] categories)
    {
        var words = StoryWords.Of(StoryCard.Genres, Story(2026, categories));

        Assert.Equal(("What do you like to read?", "Fantasy", said), (words.Question, words.Answer, words.Says));
    }

    [Theory]
    [InlineData("Fantasy", "Fantasy", "Fantasy", "Horror")]
    [InlineData(null, "Fantasy", "Fantasy", "Horror", "Horror")]
    [InlineData(null, "Fantasy")]
    public void The_favourite_is_the_genre_with_more_books_than_any_other(string? favourite, params string[] categories) =>
        Assert.Equal(favourite, Story(2026, categories).Favourite);

    [Fact]
    public void A_year_of_one_book_a_genre_has_no_card_for_them()
    {
        Assert.Equal([StoryCard.Finished], Story(2026, "Fantasy", "Horror", null).Cards);
        Assert.Equal([StoryCard.Genres, StoryCard.Finished], Story(2026, "Fantasy", "Fantasy").Cards);
    }

    [Fact]
    public void Books_read_from_and_not_finished_count_once()
    {
        var open = Guid.NewGuid();
        LibraryEntry Entry(Guid id, string status, DateOnly? finished) => new(id, Guid.NewGuid(), status, "Pages", DateTimeOffset.UnixEpoch, finished, null, null, new BookDetails("A book", [], null, null, null, ["Fantasy"]), null, null);
        var done = Guid.NewGuid();
        var sessions = new[] { open, done, open }.Select((id, n) => new SessionInPages(id, new DateTimeOffset(2026, 3, 1 + n, 12, 0, 0, TimeSpan.Zero), 10, null, false));
        var story = new YearStory(
            ReadingYear.From(2026, new ReadingSpan([], [.. sessions]), new DateOnly(2026, 12, 23), TimeZoneInfo.Utc),
            [Entry(open, "Reading", null), Entry(done, "Finished", new(2026, 3, 2)), Entry(Guid.NewGuid(), "WantToRead", null)],
            null);

        Assert.Equal([done, open], story.Genres.Single().Books.Select(book => book.Id));
    }
}
