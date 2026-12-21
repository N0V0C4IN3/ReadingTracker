using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ReadingTracker.Library.Tests;

[Collection(LibraryApiCollection.Name)]
public sealed class RecommendationTests(LibraryApiFixture fixture)
{
    [Fact]
    public async Task A_link_says_the_book_and_my_name_to_anybody_and_nothing_else_of_me()
    {
        var me = fixture.ClientFor("recommending-reader");
        var bookId = await BookOnShelfAsync(me);

        var made = await me.PostAsJsonAsync("/api/library/recommendations", new { bookId, name = "  Kirill \u0007" });
        Assert.Equal(HttpStatusCode.Created, made.StatusCode);
        var code = (await made.Content.ReadFromJsonAsync<Mine>())!.Code;

        // Read by nobody in particular, as the public page does.
        var read = await fixture.CreateClient().GetAsync($"/api/recommendations/{code}");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        var said = await read.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(bookId, said.GetProperty("bookId").GetGuid());
        Assert.Equal("Kirill", said.GetProperty("name").GetString());

        // The Book and the name: no reader, no entry, no status, nothing else.
        Assert.Equal(["bookId", "name"], said.EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public async Task Shares_without_a_name_when_i_leave_it_blank()
    {
        var me = fixture.ClientFor("nameless-recommender");
        var bookId = await BookOnShelfAsync(me);

        var code = await RecommendAsync(me, bookId, "   ");

        var said = await fixture.CreateClient().GetFromJsonAsync<JsonElement>($"/api/recommendations/{code}");
        Assert.Equal(JsonValueKind.Null, said.GetProperty("name").ValueKind);
    }

    [Fact]
    public async Task Refuses_a_name_that_is_a_message_rather_than_a_name()
    {
        var me = fixture.ClientFor("long-name-recommender");
        var bookId = await BookOnShelfAsync(me);

        var made = await me.PostAsJsonAsync("/api/library/recommendations", new { bookId, name = new string('a', 41) });

        Assert.Equal(HttpStatusCode.BadRequest, made.StatusCode);
    }

    [Fact]
    public async Task Recommends_only_a_book_on_my_own_shelf()
    {
        var me = fixture.ClientFor("shelfless-recommender");
        var theirs = await BookOnShelfAsync(fixture.ClientFor("shelf-owner"));

        var made = await me.PostAsJsonAsync("/api/library/recommendations", new { bookId = theirs, name = "Me" });

        Assert.Equal(HttpStatusCode.NotFound, made.StatusCode);
    }

    [Fact]
    public async Task Lists_mine_and_stops_one_after_which_the_link_names_nobody()
    {
        var me = fixture.ClientFor("stopping-recommender");
        var bookId = await BookOnShelfAsync(me);
        var code = await RecommendAsync(me, bookId, "Ana");

        var mine = await me.GetFromJsonAsync<List<Mine>>("/api/library/recommendations");
        var listed = Assert.Single(mine!);
        Assert.Equal((code, bookId, "Ana", "A Book"), (listed.Code, listed.BookId, listed.Name, listed.Title));

        // Not anybody else's to stop.
        var other = await fixture.ClientFor("not-the-recommender").DeleteAsync($"/api/library/recommendations/{code}");
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);

        var stopped = await me.DeleteAsync($"/api/library/recommendations/{code}");
        Assert.Equal(HttpStatusCode.NoContent, stopped.StatusCode);

        var read = await fixture.CreateClient().GetAsync($"/api/recommendations/{code}");
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Empty((await me.GetFromJsonAsync<List<Mine>>("/api/library/recommendations"))!);
    }

    [Fact]
    public async Task Sharing_the_same_book_under_the_same_name_again_is_the_same_link()
    {
        var me = fixture.ClientFor("resharing-recommender");
        var bookId = await BookOnShelfAsync(me);

        var first = await RecommendAsync(me, bookId, "Ana");
        var again = await RecommendAsync(me, bookId, " Ana ");
        var other = await RecommendAsync(me, bookId, "Anya");

        Assert.Equal(first, again);
        Assert.NotEqual(first, other);
        Assert.Equal(2, (await me.GetFromJsonAsync<List<Mine>>("/api/library/recommendations"))!.Count);
    }

    [Fact]
    public async Task Keeps_naming_the_book_it_was_shared_for_after_i_change_the_edition()
    {
        var me = fixture.ClientFor("edition-recommender");
        var entryId = await fixture.AddBookAsync(me);
        var bookId = await BookIdOfAsync(me, entryId);
        var code = await RecommendAsync(me, bookId, "Ana");

        var otherEdition = Guid.NewGuid();
        fixture.CatalogHasBook(otherEdition);
        var changed = await me.PutAsJsonAsync($"/api/library/{entryId}/book", new { bookId = otherEdition });
        changed.EnsureSuccessStatusCode();

        var said = await fixture.CreateClient().GetFromJsonAsync<JsonElement>($"/api/recommendations/{code}");
        Assert.Equal(bookId, said.GetProperty("bookId").GetGuid());
        Assert.Equal(bookId, Assert.Single((await me.GetFromJsonAsync<List<Mine>>("/api/library/recommendations"))!).BookId);
    }

    [Fact]
    public async Task Takes_out_invisible_characters_that_would_turn_the_words_after_the_name_around()
    {
        var me = fixture.ClientFor("bidi-recommender");
        var bookId = await BookOnShelfAsync(me);

        var code = await RecommendAsync(me, bookId, "Ana\u202E\u2066");

        var said = await fixture.CreateClient().GetFromJsonAsync<JsonElement>($"/api/recommendations/{code}");
        Assert.Equal("Ana", said.GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("\u0645\u06cc\u200c\u062e\u0648\u0627\u0647\u0645")]
    [InlineData("Ana \U0001F468\u200D\U0001F469\u200D\U0001F467")]
    public void Keeps_the_invisible_characters_a_name_is_spelled_with(string name)
    {
        Assert.True(ReadingTracker.Library.Entries.Recommendation.TryTidyName(name, out var tidy));
        Assert.Equal(name, tidy);
    }

    [Fact]
    public async Task Goes_when_the_book_leaves_my_shelf()
    {
        var me = fixture.ClientFor("removing-recommender");
        var entryId = await fixture.AddBookAsync(me);
        var bookId = await BookIdOfAsync(me, entryId);
        var code = await RecommendAsync(me, bookId, "Ana");

        await me.DeleteAsync($"/api/library/{entryId}");

        var read = await fixture.CreateClient().GetAsync($"/api/recommendations/{code}");
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
    }

    [Theory]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("not-a-code")]
    [InlineData("AAAAAAAAAAAAAAAAAAAA%25")]
    public async Task A_code_that_was_never_made_is_nothing(string code)
    {
        var read = await fixture.CreateClient().GetAsync($"/api/recommendations/{code}");

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
    }

    [Fact]
    public async Task Making_or_listing_them_needs_a_reader()
    {
        var anybody = fixture.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anybody.GetAsync("/api/library/recommendations")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anybody.PostAsJsonAsync("/api/library/recommendations", new { bookId = Guid.NewGuid() })).StatusCode);
    }

    private async Task<Guid> BookOnShelfAsync(HttpClient client) =>
        await BookIdOfAsync(client, await fixture.AddBookAsync(client));

    private static async Task<Guid> BookIdOfAsync(HttpClient client, Guid entryId) =>
        (await client.GetFromJsonAsync<List<Entry>>("/api/library"))!.Single(e => e.Id == entryId).BookId;

    private static async Task<string> RecommendAsync(HttpClient client, Guid bookId, string? name)
    {
        var made = await client.PostAsJsonAsync("/api/library/recommendations", new { bookId, name });
        made.EnsureSuccessStatusCode();
        return (await made.Content.ReadFromJsonAsync<Mine>())!.Code;
    }

    private sealed record Entry(Guid Id, Guid BookId);

    private sealed record Mine(string Code, Guid BookId, string? Name, string? Title);
}
