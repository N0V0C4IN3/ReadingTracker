using ReadingTracker.Catalog.Books;

namespace ReadingTracker.Catalog.Tests;

public class CoverAddressTests
{
    private const string Plain = "http://books.google.com/books/content?id=a1&printsec=frontcover&img=1&zoom=1&source=gbs_api";

    [Theory]
    [InlineData("http://books.google.com/books/content?id=a1&printsec=frontcover&img=1&zoom=1&edge=curl&source=gbs_api", Plain)]
    [InlineData(Plain, Plain)]
    [InlineData(null, null)]
    [InlineData("not an address", "not an address")]
    [InlineData("https://covers.openlibrary.org/b/id/890630-L.jpg", "https://covers.openlibrary.org/b/id/890630-L.jpg")]
    [InlineData("https://example.test/a?b=1&edge=curl", "https://example.test/a?b=1&edge=curl")]
    public void Only_the_corner_Google_draws_is_left_out(string? cover, string? plain) =>
        Assert.Equal(plain, CoverAddress.Plain(cover));

    [Theory]
    [InlineData("https://books.google.com/books/content?id=a1&printsec=frontcover&img=1&zoom=1")]
    [InlineData("https://books.google.com/books/publisher/content?id=a1&img=1")]
    [InlineData("https://covers.openlibrary.org/b/id/890630-L.jpg")]
    public void A_cover_typed_in_from_where_covers_come_from_is_kept_as_it_is(string cover) =>
        Assert.Equal(cover, CoverAddress.TypedIn($" {cover} "));

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("/b/id/890630-L.jpg")]
    [InlineData("http://covers.openlibrary.org/b/id/890630-L.jpg")]
    [InlineData("https://example.test/cover.jpg")]
    [InlineData("https://covers.openlibrary.org.example.test/b/id/890630-L.jpg")]
    [InlineData("https://covers.openlibrary.org@example.test/b/id/890630-L.jpg")]
    [InlineData("https://reader@covers.openlibrary.org/b/id/890630-L.jpg")]
    [InlineData("https://covers.openlibrary.org:8443/b/id/890630-L.jpg")]
    [InlineData("https://books.google.com/url?q=https://example.test/cover.jpg")]
    [InlineData("https://books.google.com/books/../url?q=https://example.test/cover.jpg")]
    public void Any_other_is_not(string? cover) => Assert.Null(CoverAddress.TypedIn(cover));

    /// <summary>Open Library sends a browser on to whatever address its <c>default</c> gives.</summary>
    [Fact]
    public void Open_Library_is_asked_for_the_cover_and_nothing_else() =>
        Assert.Equal(
            "https://covers.openlibrary.org/b/id/0-L.jpg",
            CoverAddress.TypedIn("https://covers.openlibrary.org/b/id/0-L.jpg?default=https://example.test/cover.jpg"));

    /// <summary>A browser drops these from an address, which would make this one <c>/url</c>, and send it on.</summary>
    [Theory]
    [InlineData('\t')]
    [InlineData('\n')]
    [InlineData('\r')]
    public void What_a_browser_would_drop_is_not_kept_as_typed(char dropped) =>
        Assert.DoesNotContain(dropped, CoverAddress.TypedIn($"https://books.google.com/books/.{dropped}./url?q=https://example.test/cover.jpg") ?? "");
}
