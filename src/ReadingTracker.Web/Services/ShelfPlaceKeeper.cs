using Microsoft.JSInterop;

namespace ReadingTracker.Web.Services;

/// <summary>
/// Keeps the reader's place on the shelf across a visit to another page, and across the cover flow
/// of a phone on its side (<see cref="StandUpAsync"/>). When the shelf is left
/// — for a book's page, most often — it asks the shelf what its search is (<paramref name="search"/>)
/// and where the screen was (js/shelfPlace.js, which notes it as the shelf scrolls), and puts both
/// in ShelfMemory. The shelf that comes back takes the place (Take) and,
/// once it has rendered, has the screen put back (PutBackAsync).
///
/// A place is the reader's who left it: one taken by anybody else is let go, so a reader signing
/// in where another signed out (dev sign-in does, in place) never gets the other's search.
/// </summary>
public sealed class ShelfPlaceKeeper : IAsyncDisposable
{
    private readonly ShelfMemory _memory;
    private readonly IJSRuntime _js;
    private readonly Func<ShelfSearch?> _search;
    private IJSObjectReference? _module;

    /// <param name="search">The shelf's search as it stands, and whose shelf it is; null when nobody's shelf is there.</param>
    public ShelfPlaceKeeper(
        ShelfMemory memory,
        IJSRuntime js,
        Func<ShelfSearch?> search)
    {
        _memory = memory;
        _js = js;
        _search = search;
    }

    /// <summary>
    /// The shelf is being left for another page: keeps where it was. Told by the shelf, and not
    /// by a location-changing handler. While one of those is registered Blazor answers every step in
    /// the browser's history by stepping back, asking, and stepping again, counting only entries of
    /// its own: it lost its way among those of the phone's search window (js/findWindow.js).
    /// </summary>
    public async Task LeaveAsync()
    {
        if (_search() is { } search)
        {
            _memory.Leave(new ShelfPlace(search, await (await ModuleAsync()).InvokeAsync<ShelfScroll>("where")));
        }
    }

    /// <summary>The place <paramref name="reader"/> left the shelf at, taken once; null if there is none of theirs.</summary>
    public ShelfPlace? Take(string reader) => _memory.Return() is { } place && place.Search.Reader == reader ? place : null;

    /// <summary>Puts the screen back where it was, once the shelf it was measured on is rendered again.</summary>
    public async Task PutBackAsync(ShelfScroll scroll) =>
        await (await ModuleAsync()).InvokeVoidAsync("returnTo", scroll);

    /// <summary>
    /// Starts keeping how far down the list is, for <see cref="StandUpAsync"/>. Before the phone is
    /// turned, so that standing up has nothing to fetch and is done before the list is painted.
    /// </summary>
    public async Task WatchAsync() => await ModuleAsync();

    /// <summary>
    /// The phone is upright again and the list drawn: brings the book the cover flow was turned to
    /// into view, or, if it was left alone, puts the list back where it was.
    /// </summary>
    public async Task StandUpAsync() =>
        await (await ModuleAsync()).InvokeVoidAsync("standUp", _memory.TakeTurnedTo());

    private async Task<IJSObjectReference> ModuleAsync() =>
        _module ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/shelfPlace.js");

    public async ValueTask DisposeAsync()
    {
        if (_module is null)
        {
            return;
        }

        try
        {
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The page went with the circuit; there is nothing to let go of.
        }
    }
}
