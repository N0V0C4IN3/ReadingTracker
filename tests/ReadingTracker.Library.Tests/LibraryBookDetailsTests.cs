using System.Net;
using System.Net.Http.Json;

namespace ReadingTracker.Library.Tests;

[Collection(LibraryApiCollection.Name)]
public sealed class LibraryBookDetailsTests(LibraryApiFixture fixture)
{
    [Fact]
    public async Task Shows_the_title_authors_and_cover_for_each_book_on_my_shelf()
    {
        var bookId = Guid.NewGuid();
        var client = fixture.ClientFor("details-reader");
        CatalogHas([(bookId, "The Lathe of Heaven")]);
        await client.PostAsJsonAsync("/api/library", new { bookId });

        var entries = await client.GetFromJsonAsync<IReadOnlyList<Entry>>("/api/library");

        var entry = Assert.Single(entries!);
        Assert.NotNull(entry.Book);
        Assert.Equal("The Lathe of Heaven", entry.Book!.Title);
        Assert.Equal(["Ursula K. Le Guin"], entry.Book.Authors);
        Assert.Equal("https://example.test/cover.jpg", entry.Book.CoverUrl);
        Assert.Equal(304, entry.Book.TotalPages);
    }

    [Fact]
    public async Task Asks_the_catalog_once_for_a_whole_shelf_rather_than_once_per_book()
    {
        var client = fixture.ClientFor("batch-reader");
        var books = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        foreach (var bookId in books)
        {
            CatalogHas([(bookId, $"Book {bookId}")]);
            await client.PostAsJsonAsync("/api/library", new { bookId });
        }

        CatalogHas(books.Select(id => (id, $"Book {id}")).ToArray());
        var callsBefore = fixture.Catalog.RequestCount;
        var entries = await client.GetFromJsonAsync<IReadOnlyList<Entry>>("/api/library");

        Assert.Equal(3, entries!.Count);
        // Three books on the shelf, one trip to Catalog.
        Assert.Equal(1, fixture.Catalog.RequestCount - callsBefore);
    }

    [Fact]
    public async Task Still_gives_me_my_shelf_when_the_catalog_is_down()
    {
        var bookId = Guid.NewGuid();
        var client = fixture.ClientFor("outage-reader");
        CatalogHas([(bookId, "A Book I Own")]);
        await client.PostAsJsonAsync("/api/library", new { bookId });

        fixture.Catalog.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        var response = await client.GetAsync("/api/library");

        // Losing book covers is a degraded shelf; losing the shelf is a broken app.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = Assert.Single((await response.Content.ReadFromJsonAsync<IReadOnlyList<Entry>>())!);
        Assert.Equal(bookId, entry.BookId);
        Assert.Equal("WantToRead", entry.Status);
        Assert.Null(entry.Book);
    }

    [Fact]
    public async Task A_shelf_larger_than_one_catalog_lookup_still_gets_every_books_details()
    {
        var client = fixture.ClientFor("big-shelf-reader");
        var titles = new Dictionary<Guid, string>();
        for (var i = 0; i < 201; i++)
        {
            titles[Guid.NewGuid()] = $"Book {i}";
        }

        // Catalog as it is: it answers the ids asked for, and refuses more than 200 at once.
        fixture.Catalog.Respond = request =>
        {
            var asked = System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query).GetValues("ids") ?? [];
            if (asked.Length == 0)
            {
                var id = Guid.Parse(request.RequestUri.Segments[^1]);
                return StubHttpMessageHandler.Json(BookJson(id, titles[id]));
            }

            return asked.Length > 200
                ? new HttpResponseMessage(HttpStatusCode.BadRequest)
                : StubHttpMessageHandler.Json($"[{string.Join(",", asked.Select(Guid.Parse).Select(id => BookJson(id, titles[id])))}]");
        };
        foreach (var bookId in titles.Keys)
        {
            await client.PostAsJsonAsync("/api/library", new { bookId });
        }

        var entries = await client.GetFromJsonAsync<IReadOnlyList<Entry>>("/api/library");

        Assert.Equal(201, entries!.Count);
        Assert.All(entries, entry => Assert.Equal(titles[entry.BookId], entry.Book?.Title));
    }

    [Fact]
    public async Task Gives_one_book_on_my_shelf_as_the_shelf_lists_it()
    {
        var mine = Guid.NewGuid();
        var other = Guid.NewGuid();
        var client = fixture.ClientFor("one-entry-reader");
        CatalogHas([(mine, "The Dispossessed"), (other, "Always Coming Home")]);
        await client.PostAsJsonAsync("/api/library", new { bookId = mine });
        await client.PostAsJsonAsync("/api/library", new { bookId = other });
        var listed = (await client.GetFromJsonAsync<IReadOnlyList<Entry>>("/api/library"))!.Single(entry => entry.BookId == mine);

        var entry = await client.GetFromJsonAsync<Entry>($"/api/library/{listed.Id}");

        Assert.Equal(listed.Id, entry!.Id);
        Assert.Equal(mine, entry.BookId);
        Assert.Equal(listed.Status, entry.Status);
        Assert.Equal("The Dispossessed", entry.Book!.Title);
        Assert.Equal(listed.Book!.Authors, entry.Book.Authors);
        Assert.Equal(listed.Book.CoverUrl, entry.Book.CoverUrl);
        Assert.Equal(listed.Book.TotalPages, entry.Book.TotalPages);
    }

    [Fact]
    public async Task Does_not_give_one_book_from_someone_elses_shelf()
    {
        var bookId = Guid.NewGuid();
        CatalogHas([(bookId, "The Word for World Is Forest")]);
        var owner = fixture.ClientFor("one-entry-owner");
        await owner.PostAsJsonAsync("/api/library", new { bookId });
        var entryId = (await owner.GetFromJsonAsync<IReadOnlyList<Entry>>("/api/library"))!.Single().Id;

        var response = await fixture.ClientFor("one-entry-stranger").GetAsync($"/api/library/{entryId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Still_gives_one_book_when_the_catalog_is_down()
    {
        var bookId = Guid.NewGuid();
        var client = fixture.ClientFor("one-entry-outage-reader");
        CatalogHas([(bookId, "Four Ways to Forgiveness")]);
        await client.PostAsJsonAsync("/api/library", new { bookId });
        var entryId = (await client.GetFromJsonAsync<IReadOnlyList<Entry>>("/api/library"))!.Single().Id;

        fixture.Catalog.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        var response = await client.GetAsync($"/api/library/{entryId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = await response.Content.ReadFromJsonAsync<Entry>();
        Assert.Equal(bookId, entry!.BookId);
        Assert.Null(entry.Book);
    }

    /// <summary>
    /// Answers both the single-book lookup used when adding and the batch lookup used when listing.
    /// </summary>
    private void CatalogHas(params (Guid Id, string Title)[] books) =>
        fixture.Catalog.Respond = request =>
        {
            var single = books.FirstOrDefault(book =>
                request.RequestUri!.AbsolutePath.EndsWith(book.Id.ToString(), StringComparison.OrdinalIgnoreCase));

            return StubHttpMessageHandler.Json(
                single.Id == Guid.Empty
                    ? $"[{string.Join(",", books.Select(book => BookJson(book.Id, book.Title)))}]"
                    : BookJson(single.Id, single.Title));
        };

    private static string BookJson(Guid id, string title) => $$"""
        {
          "id": "{{id}}",
          "title": "{{title}}",
          "authors": ["Ursula K. Le Guin"],
          "isbn": "9780380014422",
          "coverUrl": "https://example.test/cover.jpg",
          "totalPages": 304
        }
        """;

    private sealed record Entry(Guid Id, Guid BookId, string Status, BookDetails? Book);

    private sealed record BookDetails(string Title, IReadOnlyList<string> Authors, string? CoverUrl, int? TotalPages);
}
