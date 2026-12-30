using System.Net;
using System.Net.Http.Json;

namespace ReadingTracker.Catalog.Tests;

/// <summary>
/// Searches that find the same new books at the same moment, and store them. Before they took turns
/// they met in the database: one found the other had been first, or each waited for the other and
/// Postgres ended one of them (a deadlock). Every reader is owed all of their results.
/// </summary>
[Collection(CatalogApiCollection.Name)]
public sealed class SearchesAtOnceTests(CatalogApiFixture fixture)
{
    [Fact]
    public async Task Two_searches_for_the_same_new_books_both_get_every_one_of_them()
    {
        // How two saves meet is down to timing: a few rounds, each with books nobody has searched
        // for yet, meet in every way there is.
        for (var round = 0; round < 5; round++)
        {
            var isbns = Isbns(first: round * 100, count: 40);

            var answers = await SearchAtOnceAsync(isbns, isbns);

            Assert.Equal(isbns, answers[0].Select(book => book.Isbn));
            // The same books, not a second copy of each: a BookId is what a shelf points at.
            Assert.Equal(answers[0], answers[1]);
        }
    }

    [Fact]
    public async Task A_crowd_of_searches_for_the_same_new_books_all_get_every_one_of_them()
    {
        var isbns = Isbns(first: 2000, count: 40);

        var answers = await SearchAtOnceAsync([.. Enumerable.Repeat(isbns, 8)]);

        Assert.All(answers, books => Assert.Equal(isbns, books.Select(book => book.Isbn)));
        Assert.Single(answers.Select(books => string.Join(",", books.Select(book => book.Id))).Distinct());
    }

    [Fact]
    public async Task Books_without_an_isbn_are_stored_once_too()
    {
        // No unique index stands behind these: only taking turns keeps them single.
        var volumes = Enumerable.Range(0, 20).Select(number => $"at-once-{number}").ToArray();

        var answers = await SearchAtOnceAsync(volumes, volumes);

        Assert.Equal(20, answers[0].Count);
        Assert.Equal(answers[0], answers[1]);
    }

    [Fact]
    public async Task Two_searches_that_share_only_some_new_books_each_get_all_of_their_own()
    {
        for (var round = 0; round < 5; round++)
        {
            var ones = Isbns(first: 1000 + round * 100, count: 20);
            var others = Isbns(first: 1010 + round * 100, count: 20);

            var answers = await SearchAtOnceAsync(ones, others);

            Assert.Equal(ones, answers[0].Select(book => book.Isbn));
            Assert.Equal(others, answers[1].Select(book => book.Isbn));
        }
    }

    /// <summary>
    /// One search for each list of books, holding the provider's answers back until all have asked,
    /// so they all go on to store at once.
    /// </summary>
    private async Task<IReadOnlyList<Book>[]> SearchAtOnceAsync(params string[][] found)
    {
        var asked = 0;
        var allAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        fixture.GoogleBooks.RespondAsync = async (request, cancellationToken) =>
        {
            var search = Enumerable.Range(0, found.Length)
                .First(number => request.RequestUri!.Query.Contains($"q=search{number}&", StringComparison.Ordinal));

            if (Interlocked.Increment(ref asked) == found.Length)
            {
                allAsked.SetResult();
            }

            await allAsked.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);

            return StubHttpMessageHandler.Json(GoogleMatches(found[search]));
        };

        var client = fixture.CreateClient();
        var answers = await Task.WhenAll(
            found.Select((_, number) => client.GetAsync($"/api/books/search?q=search{number}&pageSize=40")));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));

        return await Task.WhenAll(answers.Select(BooksOf));
    }

    private static async Task<IReadOnlyList<Book>> BooksOf(HttpResponseMessage answer) =>
        (await answer.Content.ReadFromJsonAsync<SearchResponse>())!.Results;

    /// <summary>ISBNs no other test uses: the database is shared, and these have to be new to it.</summary>
    private static string[] Isbns(int first, int count) =>
        [.. Enumerable.Range(first, count).Select(number => $"97933250{number:00000}")];

    /// <summary>Google's answer listing these: each an ISBN, or the id of a volume that has none.</summary>
    private static string GoogleMatches(string[] books) => $$"""
        {
          "kind": "books#volumes",
          "totalItems": {{books.Length}},
          "items": [
            {{string.Join(",", books.Select(book => $$"""
            {
              "id": "vol-{{book}}",
              "volumeInfo": {
                "title": "Book {{book}}",
                "industryIdentifiers": [{{Isbn13(book)}}]
              }
            }
            """))}}
          ]
        }
        """;

    private static string Isbn13(string book) =>
        char.IsAsciiDigit(book[0]) ? $$"""{ "type": "ISBN_13", "identifier": "{{book}}" }""" : "";

    private sealed record SearchResponse(IReadOnlyList<Book> Results);

    private sealed record Book(Guid Id, string? Isbn);
}
