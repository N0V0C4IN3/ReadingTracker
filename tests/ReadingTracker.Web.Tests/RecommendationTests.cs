using System.Net;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>
/// Sharing a book as a link that says who recommends it (ADR-0020): the link carries the Book and
/// a code, never the name, and the public page asks what a code says with no token at all.
/// </summary>
public sealed class RecommendationTests
{
    private static readonly Guid BookId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void A_link_is_the_books_public_page_carrying_only_the_code()
    {
        var link = ShareLinks.For("https://readingtracker.example/", BookId, "Ab-_09xyzAb-_09xyzAb-");

        Assert.Equal($"https://readingtracker.example/books/{BookId}?from=Ab-_09xyzAb-_09xyzAb-", link);
    }

    [Fact]
    public async Task Asks_library_to_recommend_a_book_under_a_name()
    {
        var (client, gateway) = CreateClient();
        gateway.Respond = _ => WithStatus(HttpStatusCode.Created, 
            $$"""{"code":"c0de","bookId":"{{BookId}}","entryId":"{{Guid.NewGuid()}}","name":"Kirill","createdAt":"2026-12-21T10:00:00+00:00","authors":[]}""");

        var made = await client.RecommendAsync(BookId, "Kirill", CancellationToken.None);

        Assert.True(made.Ok);
        Assert.Equal("c0de", made.Value!.Code);
        Assert.Equal(HttpMethod.Post, gateway.LastRequest!.Method);
        Assert.Equal("/api/library/recommendations", gateway.LastRequest.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Says_a_name_library_refused_in_its_words()
    {
        var (client, gateway) = CreateClient();
        gateway.Respond = _ => WithStatus(HttpStatusCode.BadRequest, 
            """{"errors":{"name":["A name is at most 40 characters."]}}""");

        var made = await client.RecommendAsync(BookId, new string('a', 41), CancellationToken.None);

        Assert.Equal(LibraryChangeProblem.Refused, made.Problem);
        Assert.Equal(["A name is at most 40 characters."], made.Reasons);
    }

    [Fact]
    public async Task Reads_what_a_link_says_and_nothing_when_it_names_nothing()
    {
        var (client, gateway) = CreateClient();
        gateway.Respond = request => request.RequestUri!.AbsolutePath.EndsWith("/known")
            ? StubHttpMessageHandler.Json($$"""{"bookId":"{{BookId}}","name":"Ana"}""")
            : new HttpResponseMessage(HttpStatusCode.NotFound);

        var known = await client.ReadRecommendationAsync("known", CancellationToken.None);
        var unknown = await client.ReadRecommendationAsync("unknown", CancellationToken.None);

        Assert.Equal(new PublicRecommendation(BookId, "Ana"), known);
        Assert.Null(unknown);
    }

    [Fact]
    public async Task Reads_what_a_link_says_with_no_token()
    {
        var (client, gateway) = CreateClient();
        gateway.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        await client.ReadRecommendationAsync("any", CancellationToken.None);

        Assert.True(gateway.LastRequest!.Options.TryGetValue(GatewayAuthorizationHandler.Anonymously, out var anonymously) && anonymously);
    }

    [Theory]
    [InlineData("""{"copied":"copied","shared":"shared"}""", "Shared, and copied too.")]
    [InlineData("""{"copied":"blocked","shared":"shared"}""", "Shared.")]
    [InlineData("""{"copied":"copied","shared":"cancelled"}""", "Link copied. Paste it anywhere.")]
    [InlineData("""{"copied":"copied","shared":null}""", "Link copied. Paste it anywhere.")]
    [InlineData("""{"copied":"blocked","shared":"blocked"}""", "The link is ready. Copy it below.")]
    [InlineData("""{"copied":"failed","shared":null}""", "Your browser would not copy it. Select the link and copy it yourself.")]
    public void Says_what_became_of_a_link_in_the_words_share_js_reports_it_in(string reported, string said)
    {
        var sent = System.Text.Json.JsonSerializer.Deserialize<LinkSent>(reported, System.Text.Json.JsonSerializerOptions.Web)!;

        Assert.Equal(said, ShareLinks.Said(sent));
    }

    [Theory]
    [InlineData("Kirill", "Kirill Ivanov", "Kirill")]
    [InlineData(null, "Kirill Ivanov", "Kirill")]
    [InlineData("  ", "Dev Reader (share-check)", "Dev")]
    [InlineData(null, null, "")]
    [InlineData("Aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\U0001F600", null, "Aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("Aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", null, "Aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Starts_from_the_first_name_the_sign_in_gives(string? givenName, string? name, string expected)
    {
        var claims = new List<System.Security.Claims.Claim>();
        if (givenName is not null) { claims.Add(new("given_name", givenName)); }
        if (name is not null) { claims.Add(new("name", name)); }

        Assert.Equal(expected, ShareLinks.NameFrom(new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(claims, "test"))));
    }

    private static HttpResponseMessage WithStatus(HttpStatusCode status, string body)
    {
        var response = StubHttpMessageHandler.Json(body);
        response.StatusCode = status;
        return response;
    }

    private static (GatewayLibraryClient Client, StubHttpMessageHandler Gateway) CreateClient()
    {
        var gateway = new StubHttpMessageHandler();
        var httpClient = new HttpClient(gateway) { BaseAddress = new Uri("http://gateway.test/") };
        return (new GatewayLibraryClient(httpClient, new ShelfChanges(), TimeProvider.System), gateway);
    }
}
