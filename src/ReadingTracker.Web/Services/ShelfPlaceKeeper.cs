using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;

namespace ReadingTracker.Web.Services;

/// <summary>
/// Keeps the reader's place on the shelf across a visit to another page, and across the cover flow
/// of a phone on its side (<see cref="StandUpAsync"/>). When the shelf is left
/// — for a book's page, most often — it asks the shelf what its search is (<paramref name="search"/>)
/// and measures where the screen is (js/shelfPlace.js), and puts both in ShelfMemory while the
/// shelf is still on screen to be measured. The shelf that comes back takes the place (Take) and,
/// once it has rendered, has the screen put back (PutBackAsync).
///
/// A place is the reader's who left it: one taken by anybody else is let go, so a reader signing
/// in where another signed out (dev sign-in does, in place) never gets the other's search.
/// </summary>
public sealed class ShelfPlaceKeeper : IAsyncDisposable
{
    private readonly NavigationManager _navigation;
    private readonly ShelfMemory _memory;
    private readonly IJSRuntime _js;
    private readonly Func<ShelfSearch?> _search;
    private readonly Func<ElementReference> _dock;
    private IDisposable? _leaving;
    private IJSObjectReference? _module;

    /// <param name="search">The shelf's search as it stands, and whose shelf it is; null when nobody's shelf is showing.</param>
    /// <param name="dock">The search dock, whose results scroll inside it on a phone.</param>
    public ShelfPlaceKeeper(
        NavigationManager navigation,
        ShelfMemory memory,
        IJSRuntime js,
        Func<ShelfSearch?> search,
        Func<ElementReference> dock)
    {
        _navigation = navigation;
        _memory = memory;
        _js = js;
        _search = search;
        _dock = dock;
        Listen();
    }

    /// <summary>
    /// Listens for the shelf being left: from when it shows until it is gone from the screen. Only
    /// then: Blazor walks every move through history back and forth again while anything listens
    /// (to let it object), which a kept, hidden shelf has no business doing on other pages, and
    /// which would tell js/coverFlight.js of the browser's back twice.
    /// </summary>
    public void Listen() => _leaving ??= _navigation.RegisterLocationChangingHandler(LeavingAsync);

    /// <summary>The shelf is off the screen: nothing to keep a place on until it shows again.</summary>
    public void StopListening()
    {
        _leaving?.Dispose();
        _leaving = null;
    }

    /// <summary>The place <paramref name="reader"/> left the shelf at, taken once; null if there is none of theirs.</summary>
    public ShelfPlace? Take(string reader) => _memory.Return() is { } place && place.Search.Reader == reader ? place : null;

    /// <summary>Puts the screen back where it was, once the shelf it was measured on is rendered again.</summary>
    public async Task PutBackAsync(ShelfScroll scroll) =>
        await (await ModuleAsync()).InvokeVoidAsync("returnTo", _dock(), scroll);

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

    private async ValueTask LeavingAsync(LocationChangingContext leaving)
    {
        // Going to the shelf is not leaving it.
        if (IsShelf(leaving.TargetLocation) || _search() is not { } search)
        {
            return;
        }

        var scroll = await (await ModuleAsync()).InvokeAsync<ShelfScroll>("where", _dock());
        _memory.Leave(new ShelfPlace(search, scroll));
    }

    private bool IsShelf(string location) =>
        _navigation.ToBaseRelativePath(_navigation.ToAbsoluteUri(location).ToString()).Length == 0;

    private async Task<IJSObjectReference> ModuleAsync() =>
        _module ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/shelfPlace.js");

    public async ValueTask DisposeAsync()
    {
        StopListening();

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
