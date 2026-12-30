using SkiaSharp;

namespace ReadingTracker.Gateway.Previews;

/// <summary>
/// The app's dark theme as the preview card paints it: app.css's tokens, named as they are
/// there. A change to one there is a change here.
/// </summary>
internal static class DarkTheme
{
    /// <summary>--page</summary>
    public static readonly SKColor Page = new(0x0c, 0x1f, 0x17);

    /// <summary>--card</summary>
    public static readonly SKColor Card = new(0x14, 0x25, 0x1d);

    /// <summary>--card-frosted: at half strength over what is behind it.</summary>
    public static readonly SKColor CardFrosted = new(0x0e, 0x2a, 0x1f, 128);

    /// <summary>--ink</summary>
    public static readonly SKColor Ink = new(0xed, 0xed, 0xea);

    /// <summary>--ink-soft</summary>
    public static readonly SKColor InkSoft = new(0xb4, 0xc2, 0xba);

    /// <summary>--header-read</summary>
    public static readonly SKColor HeaderRead = new(0xf2, 0xb8, 0x4b);

    /// <summary>--header-left</summary>
    public static readonly SKColor HeaderLeft = new(0x6f, 0xae, 0x8e);

    /// <summary>--marker, in splash.css</summary>
    public static readonly SKColor Marker = new(0xf6, 0xf3, 0xea);

    /// <summary>--accent</summary>
    public static readonly SKColor Accent = new(0x8e, 0xc5, 0xa4);

    /// <summary>--wash-accent, --wash-warm and --wash-cool, which a jacket's own colours take the place of.</summary>
    public static readonly SKColor[] Washes = [new(47, 122, 84, 153), new(242, 184, 75, 48), new(29, 88, 63, 140)];

    /// <summary>--wash-foot at the strength the mesh has it: the app's own under every page, a jacket's too.</summary>
    public static readonly SKColor WashFoot = new(76, 109, 34, 102);
}
