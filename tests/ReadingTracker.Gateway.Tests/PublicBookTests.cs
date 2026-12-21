using System.Net;

namespace ReadingTracker.Gateway.Tests;

/// <summary>
/// A Book's public page is for anybody with its address, signed in or not (ADR-0019). The Gateway
/// lets a caller with no reader read one Book's details, which belong to nobody, and nothing else
/// behind it: everything else still turns them away, and nothing they send can stand for a reader.
/// </summary>
[Collection(GatewayCollection.Name)]
public sealed class PublicBookTests(GatewayFixture fixture)
{
    [Fact]
    public async Task Lets_anybody_read_one_books_details_as_nobody()
    {
        var seen = fixture.ResetWithOkResponses();
        var bookId = Guid.NewGuid();
        var nobody = fixture.CreateClient();
        nobody.DefaultRequestHeaders.Add("X-Reader-Id", "someone-else");

        var response = await nobody.GetAsync($"/api/books/{bookId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var forwarded = seen.Single();
        Assert.Equal(GatewayFixture.CatalogHost, forwarded.RequestUri!.Host);
        Assert.Equal($"/api/books/{bookId}", forwarded.RequestUri.AbsolutePath);
        Assert.False(forwarded.Headers.Contains("X-Reader-Id"));
    }

    [Fact]
    public async Task Still_says_who_is_asking_when_a_reader_reads_a_book()
    {
        var seen = fixture.ResetWithOkResponses();

        await fixture.ClientFor("public-book-reader").GetAsync($"/api/books/{Guid.NewGuid()}");

        Assert.Equal("public-book-reader", seen.Single().Headers.GetValues("X-Reader-Id").Single());
    }

    [Fact]
    public async Task Lets_anybody_read_what_a_shared_link_says_as_nobody()
    {
        var seen = fixture.ResetWithOkResponses();
        var nobody = fixture.CreateClient();
        nobody.DefaultRequestHeaders.Add("X-Reader-Id", "someone-else");

        var response = await nobody.GetAsync("/api/recommendations/AAAAAAAAAAAAAAAAAAAAAA");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var forwarded = seen.Single();
        Assert.Equal(GatewayFixture.LibraryHost, forwarded.RequestUri!.Host);
        Assert.Equal("/api/recommendations/AAAAAAAAAAAAAAAAAAAAAA", forwarded.RequestUri.AbsolutePath);
        Assert.False(forwarded.Headers.Contains("X-Reader-Id"));
    }

    [Theory]
    [InlineData("rt_not-a-real-device-token")]
    [InlineData("eyJhbGciOiJSUzI1NiJ9.eyJzdWIiOiJ4In0.bm90LXNpZ25lZA")]
    public async Task Refuses_a_wrong_token_rather_than_take_it_for_none(string token)
    {
        var seen = fixture.ResetWithOkResponses();

        var response = await fixture.ClientWithToken(token).GetAsync($"/api/books/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(seen);
    }

    [Theory]
    [InlineData("GET", "/api/books/search?q=dune")]
    [InlineData("GET", "/api/books?ids=00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", "/api/books/not-a-book")]
    [InlineData("HEAD", "/api/books/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/books")]
    [InlineData("PUT", "/api/books/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/books/00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", "/api/library")]
    [InlineData("GET", "/api/library/00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", "/api/devices")]
    [InlineData("GET", "/api/library/recommendations")]
    [InlineData("POST", "/api/library/recommendations")]
    [InlineData("DELETE", "/api/library/recommendations/AAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("DELETE", "/api/recommendations/AAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("GET", "/api/recommendations")]
    public async Task Turns_a_caller_with_no_reader_away_from_everything_else(string method, string path)
    {
        var seen = fixture.ResetWithOkResponses();

        var response = await fixture.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(seen);
    }
}
