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
}
