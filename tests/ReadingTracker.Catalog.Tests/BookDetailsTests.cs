using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReadingTracker.Catalog.Persistence;

namespace ReadingTracker.Catalog.Tests;

/// <summary>
/// The longer details of a Book — description, publisher, date, categories — which the single
/// lookup answers with and the list lookups leave out. Neither provider's search carries them
/// as the Book has them — a Google Books search flattens the description to one run of text,
/// and an Open Library one has none — so a Book is asked about once, from its provider, the
/// first time somebody looks.
/// </summary>
[Collection(CatalogApiCollection.Name)]
public sealed class BookDetailsTests(CatalogApiFixture fixture)
{
    private const string GoogleNoMatches = """{ "kind": "books#volumes", "totalItems": 0 }""";

    // As Google answers a search: the description with its markup and its paragraph breaks gone.
    private static string GoogleVolumes(string isbn, string volumeId) => $$"""
        {
          "kind": "books#volumes",
          "totalItems": 1,
          "items": [
            {
              "id": "{{volumeId}}",
              "volumeInfo": {
                "title": "Red Rising",
                "authors": ["Pierce Brown"],
                "industryIdentifiers": [{ "type": "ISBN_13", "identifier": "{{isbn}}" }],
                "pageCount": 382,
                "publisher": "Del Rey",
                "publishedDate": "2014-01-28",
                "description": "Darrow is a Red, a member of the lowest caste. He works all day & believes. Yet he spends his life willingly.",
                "categories": ["Fiction / General", "Fiction / Science Fiction / Space Opera", "Fiction / Dystopian", "fiction"]
              }
            }
          ]
        }
        """;

    // As Google answers for the one volume: the description as the publisher wrote it, in HTML.
    private static string GoogleVolume(string isbn, string volumeId) => $$"""
        {
          "kind": "books#volume",
          "id": "{{volumeId}}",
          "volumeInfo": {
            "title": "Red Rising",
            "authors": ["Pierce Brown"],
            "industryIdentifiers": [{ "type": "ISBN_13", "identifier": "{{isbn}}" }],
            "pageCount": 382,
            "publisher": "Del Rey",
            "publishedDate": "2014-01-28",
            "description": "<p>Darrow is a Red, a member of the lowest caste.</p><p>He works <b>all day</b> &amp; believes.<br>Yet he spends his life willingly.</p>",
            "categories": ["Fiction / General", "Fiction / Science Fiction / Space Opera", "Fiction / Dystopian", "fiction"]
          }
        }
        """;

    private static string OpenLibraryIsbnMatch(string isbn, string editionKey) => $$"""
        {
          "ISBN:{{isbn}}": {
            "key": "{{editionKey}}",
            "title": "The Word for World Is Forest",
            "authors": [{ "name": "Ursula K. Le Guin" }],
            "number_of_pages": 189
          }
        }
        """;

    private const string OpenLibraryEdition = """
        {
          "key": "/books/OL17952222M",
          "title": "The Word for World Is Forest",
          "publishers": ["Tor Books"],
          "publish_date": "2010",
          "works": [{ "key": "/works/OL59870W" }]
        }
        """;

    private const string OpenLibraryWork = """
        {
          "key": "/works/OL59870W",
          "description": { "type": "/type/text", "value": "Centuries in the future, Terra has colonised Athshe.\r\n\r\nThe Athsheans fight back." },
          "subjects": ["Science fiction", "Colonization", "Forests", "Fiction", "science fiction", "War", "Ecology", "Dreams", "Athshe (Le Guin, Ursula K.)", "Anthropology", "Colonies"]
        }
        """;

    [Fact]
    public async Task Asks_google_books_once_for_a_book_a_search_found_and_keeps_its_paragraphs()
    {
        const string isbn = "9780345539786";
        fixture.GoogleBooks.Respond = request => StubHttpMessageHandler.Json(
            request.RequestUri!.AbsolutePath.EndsWith("/volumes/redrising-1", StringComparison.Ordinal)
                ? GoogleVolume(isbn, "redrising-1")
                : GoogleVolumes(isbn, "redrising-1"));
        var client = fixture.CreateClient();

        var found = Assert.Single((await client.GetFromJsonAsync<SearchResponse>($"/api/books/search?isbn={isbn}"))!.Results);
        var callsAfterSearch = fixture.GoogleBooks.RequestCount;

        var book = await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");

        // The volume itself, once: the search's description had lost its paragraphs.
        Assert.Equal(callsAfterSearch + 1, fixture.GoogleBooks.RequestCount);
        // Paragraphs kept, a lone line break made a space, markup gone, entities decoded.
        Assert.Equal(
            "Darrow is a Red, a member of the lowest caste.\n\nHe works all day & believes. Yet he spends his life willingly.",
            book!.Description);
        Assert.Equal("Del Rey", book.Publisher);
        Assert.Equal("2014-01-28", book.PublishedDate);
        // Paths split into names, "General" left out, repeats dropped whatever their case, provider's order kept.
        Assert.Equal(["Fiction", "Science Fiction", "Space Opera", "Dystopian"], book.Categories);
        Assert.Equal("https://books.google.com/books?id=redrising-1", book.ProviderUrl);
        Assert.False(book.DetailsUnavailable);

        await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");

        Assert.Equal(callsAfterSearch + 1, fixture.GoogleBooks.RequestCount);
    }

    [Fact]
    public async Task Asks_open_library_once_for_a_book_it_found_and_keeps_what_came_back()
    {
        const string isbn = "9780765399991";
        fixture.GoogleBooks.Respond = _ => StubHttpMessageHandler.Json(GoogleNoMatches);
        fixture.OpenLibrary.Respond = request => request.RequestUri!.AbsolutePath switch
        {
            "/books/OL17952222M.json" => StubHttpMessageHandler.Json(OpenLibraryEdition),
            "/works/OL59870W.json" => StubHttpMessageHandler.Json(OpenLibraryWork),
            _ => StubHttpMessageHandler.Json(OpenLibraryIsbnMatch(isbn, "/books/OL17952222M")),
        };
        var client = fixture.CreateClient();

        var found = Assert.Single((await client.GetFromJsonAsync<SearchResponse>($"/api/books/search?isbn={isbn}"))!.Results);
        var callsAfterSearch = fixture.OpenLibrary.RequestCount;

        var book = await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");

        // The edition, then the work it left the description and subjects to.
        Assert.Equal(callsAfterSearch + 2, fixture.OpenLibrary.RequestCount);
        Assert.Equal("Centuries in the future, Terra has colonised Athshe.\n\nThe Athsheans fight back.", book!.Description);
        Assert.Equal("Tor Books", book.Publisher);
        Assert.Equal("2010", book.PublishedDate);
        // Eleven subjects, one a repeat: the first eight distinct ones, a comma inside a name left alone.
        Assert.Equal(
            ["Science fiction", "Colonization", "Forests", "Fiction", "War", "Ecology", "Dreams", "Athshe (Le Guin, Ursula K.)"],
            book.Categories);
        Assert.Equal("https://openlibrary.org/books/OL17952222M", book.ProviderUrl);

        await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");

        Assert.Equal(callsAfterSearch + 2, fixture.OpenLibrary.RequestCount);
    }

    [Fact]
    public async Task Keeps_what_a_book_has_when_it_is_asked_about_again_and_the_volume_has_gone()
    {
        const string isbn = "9780345539793";
        var volumeGone = false;
        fixture.GoogleBooks.Respond = request =>
            !request.RequestUri!.AbsolutePath.EndsWith("/volumes/golden-son", StringComparison.Ordinal)
                ? StubHttpMessageHandler.Json(GoogleVolumes(isbn, "golden-son"))
                : volumeGone
                    ? new HttpResponseMessage(HttpStatusCode.NotFound)
                    : StubHttpMessageHandler.Json(GoogleVolume(isbn, "golden-son"));
        var client = fixture.CreateClient();
        var found = Assert.Single((await client.GetFromJsonAsync<SearchResponse>($"/api/books/search?isbn={isbn}"))!.Results);
        var had = await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");

        // As the migration that looks again at descriptions from searches leaves a Book.
        await ForgetTheLookupAsync(found.Id);
        volumeGone = true;
        var callsBefore = fixture.GoogleBooks.RequestCount;

        var book = await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");
        await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");

        Assert.NotNull(had!.Description);
        Assert.Equal(had.Description, book!.Description);
        Assert.Equal(had.Publisher, book.Publisher);
        Assert.Equal(had.Categories, book.Categories);
        Assert.False(book.DetailsUnavailable);
        // Asked once, and the look recorded: not asked again at the next visit.
        Assert.Equal(callsBefore + 1, fixture.GoogleBooks.RequestCount);
    }

    private async Task ForgetTheLookupAsync(Guid bookId)
    {
        using var scope = fixture.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await database.Books
            .Where(book => book.Id == bookId)
            .ExecuteUpdateAsync(set => set.SetProperty(book => book.DetailsLookedAt, (DateTimeOffset?)null));
    }

    [Fact]
    public async Task Records_that_it_looked_when_the_provider_no_longer_had_the_book()
    {
        const string isbn = "9780765324658";
        fixture.GoogleBooks.Respond = _ => StubHttpMessageHandler.Json(GoogleNoMatches);
        fixture.OpenLibrary.Respond = request => request.RequestUri!.AbsolutePath.EndsWith(".json")
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : StubHttpMessageHandler.Json(OpenLibraryIsbnMatch(isbn, "/books/OL99999999M"));
        var client = fixture.CreateClient();

        var found = Assert.Single((await client.GetFromJsonAsync<SearchResponse>($"/api/books/search?isbn={isbn}"))!.Results);

        var first = await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");
        var callsAfterFirstLook = fixture.OpenLibrary.RequestCount;
        var second = await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");

        Assert.Null(first!.Description);
        Assert.Empty(first.Categories);
        Assert.False(first.DetailsUnavailable);
        Assert.Equal("The Word for World Is Forest", second!.Title);
        // Nothing is an answer too; the provider is not asked again for it.
        Assert.Equal(callsAfterFirstLook, fixture.OpenLibrary.RequestCount);
    }

    [Fact]
    public async Task Never_asks_a_provider_about_a_book_entered_by_hand()
    {
        var client = fixture.CreateClient();
        var created = await client.PostAsJsonAsync("/api/books", new
        {
            title = "My Grandmother's Recipes",
            authors = new[] { "Family" },
            totalPages = 40,
        });
        var byHand = (await created.Content.ReadFromJsonAsync<BookDetail>())!;
        var googleCalls = fixture.GoogleBooks.RequestCount;
        var openLibraryCalls = fixture.OpenLibrary.RequestCount;

        var book = await client.GetFromJsonAsync<BookDetail>($"/api/books/{byHand.Id}");

        Assert.Equal(googleCalls, fixture.GoogleBooks.RequestCount);
        Assert.Equal(openLibraryCalls, fixture.OpenLibrary.RequestCount);
        Assert.Null(book!.Description);
        Assert.Null(book.ProviderUrl);
        Assert.False(book.DetailsUnavailable);
    }

    [Fact]
    public async Task Tries_again_next_time_when_the_provider_could_not_be_reached()
    {
        const string isbn = "9780765324665";
        fixture.GoogleBooks.Respond = _ => StubHttpMessageHandler.Json(GoogleNoMatches);
        fixture.OpenLibrary.Respond = request => request.RequestUri!.AbsolutePath.EndsWith(".json")
            ? new HttpResponseMessage(HttpStatusCode.BadGateway)
            : StubHttpMessageHandler.Json(OpenLibraryIsbnMatch(isbn, "/books/OL17952222M"));
        var client = fixture.CreateClient();

        var found = Assert.Single((await client.GetFromJsonAsync<SearchResponse>($"/api/books/search?isbn={isbn}"))!.Results);

        var response = await client.GetAsync($"/api/books/{found.Id}");

        // The Book is still answered, as it is, and says why its details are missing.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var withoutDetails = (await response.Content.ReadFromJsonAsync<BookDetail>())!;
        Assert.Null(withoutDetails.Description);
        Assert.True(withoutDetails.DetailsUnavailable);

        // The provider is back.
        fixture.OpenLibrary.Respond = request => request.RequestUri!.AbsolutePath switch
        {
            "/books/OL17952222M.json" => StubHttpMessageHandler.Json(OpenLibraryEdition),
            "/works/OL59870W.json" => StubHttpMessageHandler.Json(OpenLibraryWork),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };

        var withDetails = await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");

        Assert.Equal("Tor Books", withDetails!.Publisher);
        Assert.False(withDetails.DetailsUnavailable);
    }

    [Fact]
    public async Task Leaves_the_details_out_of_the_list_lookup()
    {
        const string isbn = "9780345539809";
        fixture.GoogleBooks.Respond = _ => StubHttpMessageHandler.Json(GoogleVolumes(isbn, "redrising-2"));
        var client = fixture.CreateClient();

        var found = Assert.Single((await client.GetFromJsonAsync<SearchResponse>($"/api/books/search?isbn={isbn}"))!.Results);

        var listed = await client.GetFromJsonAsync<JsonElement>($"/api/books?ids={found.Id}");

        var book = Assert.Single(listed.EnumerateArray());
        Assert.Equal("Red Rising", book.GetProperty("title").GetString());
        Assert.False(book.TryGetProperty("description", out _));
        // What it is about is a few words, and a shelf is summed up by it.
        Assert.Equal(JsonValueKind.Array, book.GetProperty("categories").ValueKind);
        // Its page at the provider needs no looking up, so it is there.
        Assert.Equal("https://books.google.com/books?id=redrising-2", book.GetProperty("providerUrl").GetString());

        await UntilLookedUpAsync(found.Id); // before the next test counts requests
    }

    [Fact]
    public async Task Looks_up_a_listed_book_before_it_is_opened_and_the_list_does_not_wait_for_it()
    {
        const string isbn = "9780345539816";
        using var googleAnswers = new ManualResetEventSlim();
        fixture.GoogleBooks.Respond = request =>
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith("/volumes/redrising-3", StringComparison.Ordinal))
            {
                return StubHttpMessageHandler.Json(GoogleVolumes(isbn, "redrising-3"));
            }

            googleAnswers.Wait(TimeSpan.FromSeconds(20));
            return StubHttpMessageHandler.Json(GoogleVolume(isbn, "redrising-3"));
        };
        var client = fixture.CreateClient();
        var found = Assert.Single((await client.GetFromJsonAsync<SearchResponse>($"/api/books/search?isbn={isbn}"))!.Results);
        var callsAfterSearch = fixture.GoogleBooks.RequestCount;

        // Twice, as a shelf is: answered both times while Google has yet to.
        await client.GetStringAsync($"/api/books?ids={found.Id}").WaitAsync(TimeSpan.FromSeconds(10));
        await client.GetStringAsync($"/api/books?ids={found.Id}").WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(await IsLookedUpAsync(found.Id));
        googleAnswers.Set();
        await UntilLookedUpAsync(found.Id);

        var book = await client.GetFromJsonAsync<BookDetail>($"/api/books/{found.Id}");
        await client.GetStringAsync($"/api/books?ids={found.Id}");

        Assert.Equal("Del Rey", book!.Publisher);
        Assert.Equal(callsAfterSearch + 1, fixture.GoogleBooks.RequestCount);
    }

    [Fact]
    public async Task Looks_up_a_listed_book_after_a_later_listing_when_its_provider_could_not_be_reached()
    {
        const string isbn = "9780345539823";
        var asked = new TaskCompletionSource();
        var reachable = false;
        fixture.GoogleBooks.Respond = request =>
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith("/volumes/redrising-4", StringComparison.Ordinal))
            {
                return StubHttpMessageHandler.Json(GoogleVolumes(isbn, "redrising-4"));
            }

            asked.TrySetResult();
            return reachable
                ? StubHttpMessageHandler.Json(GoogleVolume(isbn, "redrising-4"))
                : new HttpResponseMessage(HttpStatusCode.BadGateway);
        };
        var client = fixture.CreateClient();
        var found = Assert.Single((await client.GetFromJsonAsync<SearchResponse>($"/api/books/search?isbn={isbn}"))!.Results);

        await client.GetStringAsync($"/api/books?ids={found.Id}");
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(await IsLookedUpAsync(found.Id));
        reachable = true;

        await UntilLookedUpAsync(found.Id, () => client.GetStringAsync($"/api/books?ids={found.Id}"));
    }

    [Fact]
    public async Task Goes_on_to_the_next_book_after_one_that_worked_and_rests_after_one_that_did_not()
    {
        var reachable = true;
        var asked = 0;
        fixture.GoogleBooks.Respond = request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/volumes", StringComparison.Ordinal))
            {
                var isbn = Uri.UnescapeDataString(request.RequestUri.Query).Split("isbn:")[1][..13];
                return StubHttpMessageHandler.Json(GoogleVolumes(isbn, $"rest-{isbn}"));
            }

            Interlocked.Increment(ref asked);
            return reachable
                ? StubHttpMessageHandler.Json(GoogleVolume(path[^13..], $"rest-{path[^13..]}"))
                : new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        };
        // A rest longer than the test, and no pause: a second Book is asked about only without a rest.
        await using var app = fixture.WithWebHostBuilder(builder => builder.UseSetting("DetailsAhead:Rest", "01:00:00"));
        var client = app.CreateClient();
        async Task<Guid> FindAsync(string isbn) =>
            Assert.Single((await client.GetFromJsonAsync<SearchResponse>($"/api/books/search?isbn={isbn}"))!.Results).Id;

        Guid[] worked = [await FindAsync("9780345539830"), await FindAsync("9780345539847")];
        await client.GetStringAsync($"/api/books?ids={worked[0]}&ids={worked[1]}");
        await UntilLookedUpAsync(worked[0]);
        await UntilLookedUpAsync(worked[1]);

        reachable = false;
        asked = 0;
        Guid[] refused = [await FindAsync("9780345539854"), await FindAsync("9780345539861")];
        await client.GetStringAsync($"/api/books?ids={refused[0]}&ids={refused[1]}");
        for (var tries = 0; Volatile.Read(ref asked) == 0 && tries < 200; tries++)
        {
            await Task.Delay(50);
        }

        await Task.Delay(500);
        Assert.Equal(1, asked);
    }

    private async Task UntilLookedUpAsync(Guid bookId, Func<Task>? meanwhile = null)
    {
        for (var tries = 0; !await IsLookedUpAsync(bookId); tries++)
        {
            Assert.True(tries < 200, "The book was not looked up within ten seconds.");
            await (meanwhile?.Invoke() ?? Task.CompletedTask);
            await Task.Delay(50);
        }
    }

    private async Task<bool> IsLookedUpAsync(Guid bookId)
    {
        using var scope = fixture.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        return await database.Books.AnyAsync(book => book.Id == bookId && book.DetailsLookedAt != null);
    }

    private sealed record SearchResponse(IReadOnlyList<BookDetail> Results);

    private sealed record BookDetail(
        Guid Id,
        string Title,
        string? Description,
        string? Publisher,
        string? PublishedDate,
        IReadOnlyList<string> Categories,
        string? ProviderUrl,
        bool DetailsUnavailable);
}
