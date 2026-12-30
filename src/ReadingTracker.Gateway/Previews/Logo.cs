using System.Reflection;
using System.Xml.Linq;
using SkiaSharp;

namespace ReadingTracker.Gateway.Previews;

/// <summary>
/// The app's logo as the preview card paints it (Logo.svg): "Reading", the marker, "Tracker". Each is
/// one shape and one colour; the colours are given here, not in the file.
/// </summary>
internal static class Logo
{
    /// <summary>In the outlines' own units: how wide the whole name is, and where its letters stand.</summary>
    private const float FullWidth = 1311;
    private const float Baseline = 108;

    private static readonly Lazy<(SKPath Read, SKPath Left, SKPath Marker)> Shapes = new(Load);

    /// <summary>What each part is painted in.</summary>
    public readonly record struct Colours(SKColor Read, SKColor Left, SKColor Marker);

    /// <summary>In white, for the card's own colours to show through: a book's cover and title are what is seen first. KEEP IN STEP with UNKNOWN in the web frontend's js/opening.js.</summary>
    public static readonly Colours SeeThrough = new(SKColors.White.WithAlpha(102), SKColors.White.WithAlpha(71), SKColors.White.WithAlpha(102));

    /// <summary>As the header of a page with no jacket on it has it.</summary>
    public static readonly Colours Full = new(DarkTheme.HeaderRead, DarkTheme.HeaderLeft, DarkTheme.Marker);

    public static void Draw(SKCanvas canvas, float x, float baseline, float width, Colours colours)
    {
        var scale = width / FullWidth;
        var (read, left, marker) = Shapes.Value;

        canvas.Save();
        canvas.Translate(x, baseline - Baseline * scale);
        canvas.Scale(scale);

        foreach (var (shape, colour) in new[] { (read, colours.Read), (left, colours.Left), (marker, colours.Marker) })
        {
            using var ink = new SKPaint { Color = colour, IsAntialias = true };
            canvas.DrawPath(shape, ink);
        }

        canvas.Restore();
    }

    private static (SKPath, SKPath, SKPath) Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ReadingTracker.Gateway.Previews.Logo.svg")
            ?? throw new InvalidOperationException("The logo is not built into the Gateway.");
        var parts = XDocument.Load(stream).Root!.Elements().ToDictionary(part => (string)part.Attribute("id")!);

        SKPath Shape(string id) => SKPath.ParseSvgPathData((string)parts[id].Attribute("d")!)
            ?? throw new InvalidOperationException($"The logo's outline \"{id}\" could not be read.");

        return (Shape("read"), Shape("left"), Shape("marker"));
    }
}
