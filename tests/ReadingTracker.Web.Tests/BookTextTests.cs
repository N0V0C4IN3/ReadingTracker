using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>What a search result says of a book, also when a provider left some of it out.</summary>
public sealed class BookTextTests
{
    [Theory]
    [InlineData(314, "314 pages")]
    [InlineData(2, "2 pages")]
    [InlineData(1, "1 page")]
    [InlineData(0, "Length not known")]
    [InlineData(null, "Length not known")]
    public void Says_how_long_a_book_is(int? pages, string said)
    {
        Assert.Equal(said, BookText.Length(pages));
    }

    [Theory]
    [InlineData("The Other Wind", "The Other Wind")]
    [InlineData("", "No title given")]
    [InlineData("  ", "No title given")]
    [InlineData(null, "No title given")]
    public void Says_when_a_book_has_no_title(string? title, string said)
    {
        Assert.Equal(said, BookText.Title(title));
    }

    [Fact]
    public void Names_the_authors_or_says_nobody_is_named()
    {
        Assert.Equal("Terry Pratchett, Neil Gaiman", BookText.Authors(["Terry Pratchett", "Neil Gaiman"]));
        Assert.Equal("Author not known", BookText.Authors([]));
        Assert.Equal("Author not known", BookText.Authors([""]));
        Assert.Equal("Author not known", BookText.Authors(null));
    }
}
