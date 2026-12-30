using Microsoft.JSInterop;

namespace ReadingTracker.Web.Services;

/// <summary>
/// Whether the window is wide enough for the shelf and the Book page to stand in columns: 1200px, the
/// one breakpoint the stylesheets widen at (css/wide.css), asked by the same media query
/// (readingTracker.watchWide in index.html). For what a stylesheet cannot do alone: which card is the
/// big one, how many days of history there is room for, which wording fits.
///
/// Asked synchronously as this is made, as <see cref="Orientation"/> is, so the first drawing is right.
/// One scoped instance per app.
/// </summary>
public sealed class WideScreen : IDisposable
{
    private readonly DotNetObjectReference<WideScreen> _self;

    public WideScreen(IJSRuntime js)
    {
        _self = DotNetObjectReference.Create(this);
        Is = ((IJSInProcessRuntime)js).Invoke<bool>("readingTracker.watchWide", _self);
    }

    public bool Is { get; private set; }

    /// <summary>Raised when the window has been widened or narrowed past it.</summary>
    public event Action? Changed;

    [JSInvokable]
    public void Became(bool wide)
    {
        if (wide != Is)
        {
            Is = wide;
            Changed?.Invoke();
        }
    }

    public void Dispose() => _self.Dispose();
}
