using Microsoft.AspNetCore.Components;

namespace ReadingTracker.Web.Components;

/// <summary>
/// The icons on buttons and rows, drawn in one line weight and the colour of the words beside them
/// (.icon in css/buttons.css). Fragments rather than a component: a shelf draws hundreds of them, and a
/// component each is slow to make.
/// </summary>
public static class Icons
{
    public static readonly RenderFragment Pen = Drawn("<path d=\"M5 19l1-4.5L16.5 4 20 7.5 9.5 18z\"/>");
    public static readonly RenderFragment Book = Drawn("<path d=\"M12 6.5C9.5 4.8 6.5 4.5 3.5 5v13.5c3-.5 6-.2 8.5 1.5 2.5-1.7 5.5-2 8.5-1.5V5c-3-.5-6-.2-8.5 1.5zM12 6.5V20\"/>");
    public static readonly RenderFragment Clock = Drawn("<circle cx=\"12\" cy=\"12\" r=\"8.5\"/><path d=\"M12 7v5.5l3.5 2\"/>");
    public static readonly RenderFragment Sliders = Drawn("<path d=\"M4 8h8M18 8h2M4 16h2M12 16h8\"/><circle cx=\"15\" cy=\"8\" r=\"2.6\"/><circle cx=\"9\" cy=\"16\" r=\"2.6\"/>");
    public static readonly RenderFragment Bin = Drawn("<path d=\"M4.5 7h15M9.5 7V4h5v3M6.5 7l1 13h9l1-13M10.5 11v5M13.5 11v5\"/>");
    public static readonly RenderFragment Search = Drawn("<circle cx=\"10.5\" cy=\"10.5\" r=\"6.5\"/><path d=\"M15.5 15.5l5 5\"/>");
    public static readonly RenderFragment Calendar = Drawn("<rect x=\"4\" y=\"5.5\" width=\"16\" height=\"14.5\" rx=\"3\"/><path d=\"M4 10.5h16M8.5 3v4M15.5 3v4\"/>");
    public static readonly RenderFragment On = Drawn("<path d=\"M9 5l7 7-7 7\"/>", "icon--on");
    public static readonly RenderFragment Back = Drawn("<path d=\"M15 5l-7 7 7 7\"/>");
    public static readonly RenderFragment Down = Drawn("<path d=\"M6 9.5l6 6 6-6\"/>");
    public static readonly RenderFragment Dots = Drawn("<path d=\"M5 12h.01M12 12h.01M19 12h.01\" stroke-width=\"3.6\"/>");
    public static readonly RenderFragment Tick = Drawn("<path d=\"M4.5 12.5l5 5 10-11\"/>", "icon--tick");
    public static readonly RenderFragment Cross = Drawn("<path d=\"M5 5l14 14M19 5L5 19\"/>");
    public static readonly RenderFragment Share = Drawn("<path d=\"M12 15V3.5M8 7l4-3.5L16 7M6.5 11H5v9.5h14V11h-1.5\"/>");
    public static readonly RenderFragment Copy = Drawn("<rect x=\"8.5\" y=\"8.5\" width=\"11.5\" height=\"11.5\" rx=\"2.5\"/><path d=\"M15.5 5.5V4H4v11.5h1.5\"/>");
    public static readonly RenderFragment Out = Drawn("<path d=\"M10 4H6.5A1.5 1.5 0 0 0 5 5.5v13A1.5 1.5 0 0 0 6.5 20H10M14.5 8l4 4-4 4M18.5 12H10\"/>");
    public static readonly RenderFragment Plus = Drawn("<path d=\"M12 5v14M5 12h14\"/>");
    public static readonly RenderFragment Minus = Drawn("<path d=\"M5 12h14\"/>");

    private static RenderFragment Drawn(string paths, string? kind = null) =>
        builder => builder.AddMarkupContent(0, $"<svg class=\"icon {kind}\" viewBox=\"0 0 24 24\" aria-hidden=\"true\">{paths}</svg>");
}
