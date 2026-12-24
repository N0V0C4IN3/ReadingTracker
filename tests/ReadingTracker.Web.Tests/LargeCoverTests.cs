using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class LargeCoverTests
{
    [Fact]
    public void A_Google_thumbnail_is_asked_for_by_width_and_without_its_curl() =>
        Assert.Equal(
            "http://books.google.com/books/content?id=a1&printsec=frontcover&img=1&zoom=1&source=gbs_api&fife=w800",
            LargeCover.Of("http://books.google.com/books/content?id=a1&printsec=frontcover&img=1&zoom=1&edge=curl&source=gbs_api", 800));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not an address")]
    [InlineData("https://covers.openlibrary.org/b/id/890630-L.jpg")]
    [InlineData("https://example.com/books/content?id=a1")]
    [InlineData("https://books.google.com/books/content?id=a1&fife=w400")]
    public void Any_other_cover_has_no_larger_one(string? cover) => Assert.Null(LargeCover.Of(cover, 800));
}
