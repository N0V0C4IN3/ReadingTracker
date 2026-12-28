using Microsoft.JSInterop;

namespace ReadingTracker.Web.Services;

/// <summary>
/// Whether somebody has signed in on this device, kept in the browser so that the next visit opens the
/// right way (js/opening.js): the loading screen shows before anything knows who is signed in. A yes or
/// nothing, with no word of who, and a guess about an animation only: it never decides what anybody sees.
/// </summary>
public sealed class RememberedReader(IJSRuntime jsRuntime)
{
    // KEEP IN STEP with js/opening.js.
    public const string StorageKey = "readingtracker.reader";

    private bool _signedIn;

    /// <summary>
    /// Told whenever the app learns who is signed in, which is on every page. Only somebody arriving is
    /// remembered: signing out of Google passes through a page on which the reader is still signed in,
    /// and would otherwise be remembered again there, just after being forgotten.
    /// </summary>
    public async Task SeenAsync(bool signedIn)
    {
        var arrived = signedIn && !_signedIn;
        _signedIn = signedIn;

        if (arrived)
        {
            await TryAsync("localStorage.setItem", StorageKey, "1");
        }
    }

    /// <summary>
    /// The reader asked to sign out. A sign-in that merely ran out is not this: they are a reader still,
    /// and see the name follow the download on the way to signing in again.
    /// </summary>
    public Task ForgetAsync() => TryAsync("localStorage.removeItem", StorageKey);

    private async Task TryAsync(string call, params object?[] args)
    {
        try
        {
            await jsRuntime.InvokeVoidAsync(call, args);
        }
        catch (JSException)
        {
            // A browser that refuses storage remembers nobody.
        }
    }
}
