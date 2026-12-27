using System.Net;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>
/// One entry, as the Book page asks for its own book rather than for the whole shelf: the entry
/// when it is the reader's, nothing when it is not, and the same problems as the listing.
/// </summary>
public sealed class GatewayLibraryClientEntryTests
{
    private static readonly Guid EntryId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task Asks_for_the_one_entry_and_gives_it()
    {
        var (client, gateway) = CreateClient();
        gateway.Respond = _ => StubHttpMessageHandler.Json(EntryJson);

        var (entry, problem) = await client.GetEntryAsync(EntryId, CancellationToken.None);

        Assert.Null(problem);
        Assert.Equal(EntryId, entry!.Id);
        Assert.Equal("Reading", entry.Status);
        Assert.Equal("The Dispossessed", entry.Book!.Title);
        Assert.Equal(HttpMethod.Get, gateway.LastRequest!.Method);
        Assert.Equal($"/api/library/{EntryId}", gateway.LastRequest.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task An_entry_that_is_not_on_the_shelf_is_neither_an_entry_nor_a_problem()
    {
        var (client, gateway) = CreateClient();
        gateway.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        var (entry, problem) = await client.GetEntryAsync(EntryId, CancellationToken.None);

        Assert.Null(entry);
        Assert.Null(problem);
    }

    [Fact]
    public async Task An_ended_session_is_said_as_the_listing_says_it()
    {
        var (client, gateway) = CreateClient();
        gateway.Respond = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        var (entry, problem) = await client.GetEntryAsync(EntryId, CancellationToken.None);

        Assert.Null(entry);
        Assert.Equal(LibraryUnavailable.NotSignedIn, problem);
    }

    [Fact]
    public async Task An_unreachable_gateway_is_said_as_the_listing_says_it()
    {
        var (client, gateway) = CreateClient();
        gateway.Respond = _ => throw new HttpRequestException("down");

        var (entry, problem) = await client.GetEntryAsync(EntryId, CancellationToken.None);

        Assert.Null(entry);
        Assert.Equal(LibraryUnavailable.GatewayUnreachable, problem);
    }

    private static readonly string EntryJson =
        $$"""
        {"id":"{{EntryId}}","bookId":"22222222-2222-2222-2222-222222222222","status":"Reading","trackingMethod":"Pages","addedAt":"2026-10-01T10:00:00+00:00","finishedOn":null,"pageCountOverride":null,"effectivePageCount":387,"book":{"title":"The Dispossessed","authors":["Ursula K. Le Guin"],"isbn":null,"coverUrl":null,"totalPages":387},"progress":{"amountRead":120,"unit":"Pages","percentComplete":31},"bookmark":null}
        """;

    private static (GatewayLibraryClient Client, StubHttpMessageHandler Gateway) CreateClient()
    {
        var gateway = new StubHttpMessageHandler();
        var httpClient = new HttpClient(gateway) { BaseAddress = new Uri("http://gateway.test/") };
        return (new GatewayLibraryClient(httpClient, new ShelfChanges(), TimeProvider.System), gateway);
    }
}
