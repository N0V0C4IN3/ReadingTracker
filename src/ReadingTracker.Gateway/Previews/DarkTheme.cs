using SkiaSharp;

namespace ReadingTracker.Gateway.Previews;

/// <summary>
/// The app's dark theme as the preview card paints it: app.css's tokens, named as they are
/// there. A change to one there is a change here.
/// </summary>
internal static class DarkTheme
{
    /// <summary>--page</summary>
    public static readonly SKColor Page = new(0x11, 0x13, 0x14);

    /// <summary>--card</summary>
    public static readonly SKColor Card = new(0x1c, 0x1f, 0x21);

    /// <summary>--card-frosted: the card at half strength over what is behind it.</summary>
    public static readonly SKColor CardFrosted = new(0x1c, 0x1f, 0x21, 128);

    /// <summary>--ink</summary>
    public static readonly SKColor Ink = new(0xed, 0xed, 0xea);

    /// <summary>--ink-soft</summary>
    public static readonly SKColor InkSoft = new(0xa6, 0xab, 0xa8);

    /// <summary>--ink-faint</summary>
    public static readonly SKColor InkFaint = new(0x7c, 0x81, 0x7f);

    /// <summary>--accent</summary>
    public static readonly SKColor Accent = new(0x8e, 0xc5, 0xa4);
}
