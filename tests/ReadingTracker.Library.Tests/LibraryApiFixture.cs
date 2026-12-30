using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ReadingTracker.Library.Catalog;
using Testcontainers.PostgreSql;

namespace ReadingTracker.Library.Tests;

/// <summary>
/// Boots the real Library application in-process against a throwaway Postgres
/// container. This is the single seam the Library test suite exercises: tests drive the
/// service through its HTTP surface, never through its internals.
///
/// Catalog is stubbed at the network boundary rather than by replacing <see cref="CatalogClient"/>,
/// so Library's own client code — including how it reads Catalog's JSON — runs for real
/// while no test needs a running Catalog.
/// </summary>
public sealed class LibraryApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public StubHttpMessageHandler Catalog { get; } = new();

    public Task InitializeAsync() => _postgres.StartAsync();

    /// <summary>
    /// A client that speaks for one reader, the way the Gateway does. Tests give each reader a
    /// distinct id so their shelves cannot see each other.
    /// </summary>
    public HttpClient ClientFor(string readerId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Reader-Id", readerId);
        return client;
    }

    /// <summary>
    /// Puts a book on a reader's shelf and returns the new entry's id. Pass a null
    /// <paramref name="totalPages"/> for a book whose length nobody knows.
    /// </summary>
    public async Task<Guid> AddBookAsync(HttpClient client, int? totalPages = 200)
    {
        var bookId = Guid.NewGuid();
        CatalogHasBook(bookId, totalPages);

        var response = await client.PostAsJsonAsync("/api/library", new { bookId });
        return (await response.Content.ReadFromJsonAsync<AddedEntry>())!.Id;
    }

    /// <summary>
    /// Stubs Catalog to know one book, which it answers any lookup with: Library always asks for a
    /// list, of one when adding.
    /// </summary>
    public void CatalogHasBook(Guid bookId, int? totalPages = 200) =>
        Catalog.Respond = _ => StubHttpMessageHandler.Json($$"""
            [{
              "id": "{{bookId}}",
              "title": "A Book",
              "authors": ["A. Writer"],
              "totalPages": {{totalPages?.ToString() ?? "null"}}
            }]
            """);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:LibraryDb", _postgres.GetConnectionString());

        builder.ConfigureTestServices(services =>
            services.AddHttpClient<CatalogClient>().ConfigurePrimaryHttpMessageHandler(() => Catalog));
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        // Shut the host down first so its pooled connections close before the database goes away.
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private sealed record AddedEntry(Guid Id);
}
