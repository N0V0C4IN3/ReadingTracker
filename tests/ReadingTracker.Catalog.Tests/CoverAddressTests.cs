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
    [InlineData("https://books.google.com/books/content?id=a1&printsec=frontcover&img=1&zoom=1", true)]
    [InlineData("https://books.google.com/books/publisher/content?id=a1&img=1", true)]
    [InlineData("https://covers.openlibrary.org/b/id/890630-L.jpg", true)]
    [InlineData("https://COVERS.openlibrary.org/b/id/890630-L.jpg", true)]
    [InlineData("https://example.test/cover.jpg", false)]
    [InlineData("https://covers.openlibrary.org.example.test/b/id/890630-L.jpg", false)]
    [InlineData("https://covers.openlibrary.org@example.test/b/id/890630-L.jpg", false)]
    [InlineData("https://reader@covers.openlibrary.org/b/id/890630-L.jpg", false)]
    [InlineData("https://covers.openlibrary.org:8443/b/id/890630-L.jpg", false)]
    // Each host's way of sending a browser on to somewhere else.
    [InlineData("https://covers.openlibrary.org/b/id/0-L.jpg?default=https://example.test/cover.jpg", false)]
    [InlineData("https://books.google.com/url?q=https://example.test/cover.jpg", false)]
    [InlineData("https://books.google.com/books/../url?q=https://example.test/cover.jpg", false)]
    public void A_cover_typed_in_is_kept_only_from_where_covers_come_from(string cover, bool kept) =>
        Assert.Equal(kept, CoverAddress.IsFromACoverHost(new Uri(cover)));
}
