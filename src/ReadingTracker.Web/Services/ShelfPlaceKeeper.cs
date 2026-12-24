using Microsoft.JSInterop;

namespace ReadingTracker.Web.Services;

/// <summary>
/// Puts the reader back where they were on the shelf, after a visit to another page
/// (<see cref="PutBackAsync"/>) or after the cover flow of a phone on its side
/// (<see cref="StandUpAsync"/>). js/shelfPlace.js notes the place itself, as the shelf scrolls.
///
/// Nothing here listens for the shelf being left. While a location-changing handler is registered
/// Blazor answers every step in the browser's history by stepping back, asking, and stepping again,
/// counting only entries of its own: it lost its way among those of the phone's search window
/// (js/findWindow.js).
/// </summary>
public sealed class ShelfPlaceKeeper(ShelfMemory memory, IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    /// <summary>
    /// Starts noting how far down the shelf is. From its first showing: a place not noted yet has
    /// nothing to go back to.
    /// </summary>
    public async Task WatchAsync() => await ModuleAsync();

    /// <summary>Puts the screen back where it was when the shelf last showed, once it is rendered again.</summary>
    public async Task PutBackAsync() => await (await ModuleAsync()).InvokeVoidAsync("putBack");

    /// <summary>
    /// The phone is upright again and the list drawn: brings the book the cover flow was turned to
    /// into view, or, if it was left alone, puts the list back where it was.
    /// </summary>
    public async Task StandUpAsync() =>
        await (await ModuleAsync()).InvokeVoidAsync("standUp", memory.TakeTurnedTo());

    private async Task<IJSObjectReference> ModuleAsync() =>
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/shelfPlace.js");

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
