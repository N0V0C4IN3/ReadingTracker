using SkiaSharp;

namespace ReadingTracker.Gateway.Previews;

/// <summary>
/// The jacket's colours, as the Book page wears them on the dark theme: three washes for the mesh
/// behind it, the ground under them and one accent. The reading is js/coverPalette.js's, done here for a preview image,
/// which no browser draws (ADR-0021): the cover drawn forty pixels wide, its pixels counted into
/// coarse buckets, and the washes and the accent picked from those the same way. Keep the two
/// alike; a change of rule there is a change here.
/// </summary>
public sealed record JacketPalette(SKColor[] Washes, SKColor Accent, SKColor Ground)
{
    /// <summary>The dark theme's own, for a book with no cover or a cover that cannot be read.</summary>
    public static JacketPalette Theme { get; } = new(DarkTheme.Washes, DarkTheme.Accent, DarkTheme.Page);

    private static readonly SKColor Page = DarkTheme.Page;
    private static readonly SKColor Card = DarkTheme.Card;

    /// <summary>The washes' strength, as a share of 255: the page's 30%, 25% and 18% (washTints).</summary>
    private static readonly byte[] Tints = [77, 64, 46];

    public static JacketPalette Of(SKBitmap cover)
    {
        var width = 40;
        // However tall the picture claims to be, a jacket's colours are read from a jacket's shape at most.
        var height = Math.Clamp((int)Math.Round(40.0 * cover.Height / cover.Width), 1, 120);
        using var small = cover.Resize(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul), new SKSamplingOptions(SKFilterMode.Linear));

        if (small is null)
        {
            return Theme;
        }

        var buckets = new Dictionary<int, (int N, long R, long G, long B)>();

        for (var y = 0; y < small.Height; y++)
        {
            for (var x = 0; x < small.Width; x++)
            {
                var pixel = small.GetPixel(x, y);

                if (pixel.Alpha < 128)
                {
                    continue;
                }

                var key = ((pixel.Red >> 4) << 8) | ((pixel.Green >> 4) << 4) | (pixel.Blue >> 4);
                var (n, r, g, b) = buckets.GetValueOrDefault(key);
                buckets[key] = (n + 1, r + pixel.Red, g + pixel.Green, b + pixel.Blue);
            }
        }

        var colours = buckets.Values
            .Select(bucket => (bucket.N, Hsl: ToHsl(bucket.R / (double)bucket.N, bucket.G / (double)bucket.N, bucket.B / (double)bucket.N)))
            .ToList();

        if (colours.Count == 0)
        {
            return Theme;
        }

        // Black and white grounds tint nothing, so they are left out of the washes unless there is
        // nothing else.
        var coloured = colours.Where(c => c.Hsl.L > 0.12 && c.Hsl.L < 0.94 && c.Hsl.S > 0.12).ToList();
        var byPresence = (coloured.Count >= 3 ? coloured : colours)
            .OrderByDescending(c => c.N * (0.15 + c.Hsl.S))
            .ToList();

        var washes = new List<Hsl>();

        foreach (var (_, hsl) in byPresence)
        {
            if (washes.Count == 3)
            {
                break;
            }

            if (!washes.Any(o => HueGap(o.H, hsl.H) < 28 && Math.Abs(o.L - hsl.L) < 0.25))
            {
                washes.Add(hsl);
            }
        }

        while (washes.Count < 3)
        {
            washes.Add(washes.Count > 0 ? washes[^1] : new Hsl(0, 0, 0.5));
        }

        // Saturated, mid-toned and present: a stripe of red on a beige jacket beats the beige.
        var accent = colours
            .Where(c => c.Hsl.S > 0.3 && c.Hsl.L > 0.18 && c.Hsl.L < 0.82)
            .OrderByDescending(c => c.N * c.Hsl.S)
            .Select(c => (Hsl?)c.Hsl)
            .FirstOrDefault();

        var washColours = washes
            .Select((c, i) => ToColour(c.H, Math.Clamp(c.S, 0.35, 0.7), Math.Clamp(c.L, 0.5, 0.72)).WithAlpha(Tints[i]))
            .ToArray();

        if (accent is not { } picked)
        {
            return new JacketPalette(washColours, Theme.Accent, Theme.Ground);
        }

        return new JacketPalette(washColours, AccentFrom(picked), Mixed(Page, 0.45, ToColour(picked.H, 0.34, 0.11)));
    }

    /// <summary>
    /// Pale on dark, at the jacket's hue, and paled further until it reads at 4.6:1 on both the
    /// page and a card: the Book page's rule (coverPalette.js, coloursOf).
    /// </summary>
    private static SKColor AccentFrom(Hsl jacket)
    {
        var s = Math.Clamp(jacket.S, 0.35, 0.55);
        var l = 0.68;

        while (!(Contrast(ToColour(jacket.H, s, l), Page) >= 4.6 && Contrast(ToColour(jacket.H, s, l), Card) >= 4.6) && l < 0.9)
        {
            l += 0.01;
        }

        return ToColour(jacket.H, s, l);
    }

    /// <summary>So much of one colour in another, as color-mix does it in sRGB.</summary>
    private static SKColor Mixed(SKColor a, double share, SKColor b)
    {
        byte Channel(byte x, byte y) => (byte)Math.Round(x * share + y * (1 - share));

        return new SKColor(Channel(a.Red, b.Red), Channel(a.Green, b.Green), Channel(a.Blue, b.Blue));
    }

    private readonly record struct Hsl(double H, double S, double L);

    private static Hsl ToHsl(double r, double g, double b)
    {
        r /= 255;
        g /= 255;
        b /= 255;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2;
        double h = 0, s = 0;

        if (max != min)
        {
            var d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            h = max == r ? (g - b) / d + (g < b ? 6 : 0)
                : max == g ? (b - r) / d + 2
                : (r - g) / d + 4;
            h *= 60;
        }

        return new Hsl(h, s, l);
    }

    public static SKColor ToColour(double h, double s, double l)
    {
        var c = (1 - Math.Abs(2 * l - 1)) * s;
        var x = c * (1 - Math.Abs(h / 60 % 2 - 1));
        var m = l - c / 2;
        var (r, g, b) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };

        return new SKColor(ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    private static byte ToByte(double value) => (byte)Math.Clamp(Math.Round(value * 255), 0, 255);

    private static double HueGap(double a, double b)
    {
        var d = Math.Abs(a - b) % 360;
        return d > 180 ? 360 - d : d;
    }

    private static double Luminance(SKColor colour)
    {
        static double Channel(byte v)
        {
            var c = v / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(colour.Red) + 0.7152 * Channel(colour.Green) + 0.0722 * Channel(colour.Blue);
    }

    private static double Contrast(SKColor a, SKColor b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }
}
