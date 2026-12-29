using Microsoft.JSInterop;

namespace ReadingTracker.Web.Services;

/// <summary>
/// Whether the window matches a media query the stylesheets also use, for what a stylesheet cannot do
/// alone. Asked synchronously as this is made, as <see cref="Orientation"/> is, so the first drawing
/// is right, and kept up to date after (readingTracker.watchMedia in index.html).
/// </summary>
public abstract class MatchedMedia : IDisposable
{
    private readonly DotNetObjectReference<MatchedMedia> _self;

    protected MatchedMedia(IJSRuntime js, string query)
    {
        _self = DotNetObjectReference.Create(this);
        Is = ((IJSInProcessRuntime)js).Invoke<bool>("readingTracker.watchMedia", query, _self);
    }

    public bool Is { get; private set; }

    /// <summary>Raised when the window has gone past the breakpoint, either way.</summary>
    public event Action? Changed;

    [JSInvokable]
    public void Became(bool matches)
    {
        if (matches != Is)
        {
            Is = matches;
            Changed?.Invoke();
        }
    }

    public void Dispose() => _self.Dispose();
}

/// <summary>
/// Whether the window is wide enough for the shelf and the Book page to stand in columns: 1200px, the
/// one breakpoint the stylesheets widen at (css/wide.css). Which card is the big one, how many days of
/// history there is room for. One scoped instance per app.
/// </summary>
public sealed class WideScreen(IJSRuntime js) : MatchedMedia(js, "(min-width: 1200px)");

/// <summary>
/// Whether what opens over the page is a sheet from the foot (Components/Sheet.razor) rather than a
/// panel in a card or a menu beside its button: 560px, as css/sheet.css has it. The two hold different
/// things, so a component asks which to draw. One scoped instance per app.
/// </summary>
public sealed class PhoneScreen(IJSRuntime js) : MatchedMedia(js, "(max-width: 560px)");
