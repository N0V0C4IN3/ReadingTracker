using System.Net;
using System.Net.Http.Json;

namespace ReadingTracker.Catalog.Tests;

/// <summary>
/// Searches that find the same new books at the same moment. Each stores what it found, so they
/// meet in the database: one waits for the other, or each waits for the other and Postgres ends
/// one of them (a deadlock). Whichever way it goes, every reader is owed all of their results.
/// </summary>
[Collection(CatalogApiCollection.Name)]
public sealed class SearchesAtOnceTests(CatalogApiFixture fixture)
{
    [Fact]
    public async Task Two_searches_for_the_same_new_books_both_get_every_one_of_them()
    {
        // Which save the database ends, if any, is down to timing: a few rounds, each with books
        // nobody has searched for yet, meet in every way there is.
        for (var round = 0; round < 5; round++)
        {
            var isbns = Isbns(first: round * 100, count: 40);

            var (one, other) = await SearchAtOnceAsync(isbns, isbns);

            Assert.Equal(isbns, one.Select(book => book.Isbn));
            // The same books, not a second copy of each: a BookId is what a shelf points at.
            Assert.Equal(one, other);
        }
    }

    [Fact]
    public async Task Two_searches_that_share_only_some_new_books_each_get_all_of_their_own()
    {
        for (var round = 0; round < 5; round++)
        {
            var ones = Isbns(first: 1000 + round * 100, count: 20);
            var others = Isbns(first: 1010 + round * 100, count: 20);

            var (one, other) = await SearchAtOnceAsync(ones, others);

            Assert.Equal(ones, one.Select(book => book.Isbn));
            Assert.Equal(others, other.Select(book => book.Isbn));
        }
    }

    /// <summary>Searches twice, holding the provider's answers back until both have asked, so both go on to store at once.</summary>
    private async Task<(IReadOnlyList<Book> One, IReadOnlyList<Book> Other)> SearchAtOnceAsync(string[] ones, string[] others)
    {
        var asked = 0;
        var bothAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        fixture.GoogleBooks.RespondAsync = async (request, cancellationToken) =>
        {
            if (Interlocked.Increment(ref asked) == 2)
            {
                bothAsked.SetResult();
            }

            await bothAsked.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);

            return StubHttpMessageHandler.Json(
                GoogleMatches(request.RequestUri!.Query.Contains("q=one", StringComparison.Ordinal) ? ones : others));
        };

        var client = fixture.CreateClient();
        var answers = await Task.WhenAll(
            client.GetAsync("/api/books/search?q=one&pageSize=40"),
            client.GetAsync("/api/books/search?q=other&pageSize=40"));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));

        return (await BooksOf(answers[0]), await BooksOf(answers[1]));
    }

    private static async Task<IReadOnlyList<Book>> BooksOf(HttpResponseMessage answer) =>
        (await answer.Content.ReadFromJsonAsync<SearchResponse>())!.Results;

    /// <summary>ISBNs no other test uses: the database is shared, and these have to be new to it.</summary>
    private static string[] Isbns(int first, int count) =>
        [.. Enumerable.Range(first, count).Select(number => $"97933250{number:00000}")];

    private static string GoogleMatches(string[] isbns) => $$"""
        {
          "kind": "books#volumes",
          "totalItems": {{isbns.Length}},
          "items": [
            {{string.Join(",", isbns.Select(isbn => $$"""
            {
              "id": "vol-{{isbn}}",
              "volumeInfo": {
                "title": "Book {{isbn}}",
                "industryIdentifiers": [{ "type": "ISBN_13", "identifier": "{{isbn}}" }]
              }
            }
            """))}}
          ]
        }
        """;

    private sealed record SearchResponse(IReadOnlyList<Book> Results);

    private sealed record Book(Guid Id, string? Isbn);
}
