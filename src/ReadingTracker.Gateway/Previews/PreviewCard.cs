using System.Reflection;
using SkiaSharp;

namespace ReadingTracker.Gateway.Previews;

/// <summary>
/// The picture a messenger shows under a shared book's link (ADR-0021), in the app's look on its
/// dark theme: the jacket's colours as the mesh behind (JacketPalette), the frosted card on it,
/// the cover on the card, and the title and author beside it in Inter, with the recommender's name
/// above them in the jacket's accent when the link names one. 1200×630, the size Open Graph
/// previewers crop least.
/// </summary>
public static class PreviewCard
{
    public const int Width = 1200;
    public const int Height = 630;

    private static readonly SKColor Page = new(0x11, 0x13, 0x14);
    private static readonly SKColor Ink = new(0xed, 0xed, 0xea);
    private static readonly SKColor InkSoft = new(0xa7, 0xab, 0xa6);
    private static readonly SKColor InkFaint = new(0x8d, 0x91, 0x8c);

    private static readonly Lazy<SKTypeface> Bold = new(() => Face("Inter-Bold.ttf"));
    private static readonly Lazy<SKTypeface> SemiBold = new(() => Face("Inter-SemiBold.ttf"));
    private static readonly Lazy<SKTypeface> Regular = new(() => Face("Inter-Regular.ttf"));

    /// <summary>What the card shows of a book. A null title draws ReadingTracker's own card.</summary>
    public sealed record Content(string? Title, string? Byline, string? RecommendedBy, byte[]? Cover);

    public static byte[] Draw(Content content)
    {
        using var cover = content.Cover is { } bytes ? SKBitmap.Decode(bytes) : null;
        var palette = cover is null ? JacketPalette.Theme : JacketPalette.Of(cover);

        using var surface = SKSurface.Create(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul))
            ?? throw new InvalidOperationException("Skia could not make a surface.");
        var canvas = surface.Canvas;

        Mesh(canvas, palette, cover);

        var card = new SKRect(60, 60, Width - 60, Height - 60);
        Frost(surface, card);

        if (content.Title is { } title)
        {
            Jacket(canvas, new SKRect(110, 105, 110 + 280, 105 + 420), cover, title, palette.Accent);
            Words(canvas, new SKRect(450, 110, 1090, 520), content with { Title = title }, palette.Accent);
        }
        else
        {
            Welcome(canvas, card, palette.Accent);
        }

        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    /// <summary>The page behind: its ground, the washes in the places app.css puts them, and the jacket blurred into it.</summary>
    private static void Mesh(SKCanvas canvas, JacketPalette palette, SKBitmap? cover)
    {
        canvas.Clear(Page);

        if (cover is not null)
        {
            // The jacket itself, very soft, so the card has something to frost.
            using var blur = SKImageFilter.CreateBlur(70, 70);
            using var paint = new SKPaint { ImageFilter = blur, Color = SKColors.White.WithAlpha(70) };
            using var image = SKImage.FromBitmap(cover);
            canvas.DrawImage(image, new SKRect(560, -120, 1320, 760), new SKSamplingOptions(SKFilterMode.Linear), paint);
        }

        (float X, float Y, float R, int Wash)[] fields =
        [
            (0.12f * Width, 0.10f * Height, 760, 0),
            (0.88f * Width, 0.03f * Height, 700, 1),
            (0.76f * Width, 0.96f * Height, 760, 2),
            (0.14f * Width, 1.00f * Height, 640, 0),
        ];

        foreach (var (x, y, r, wash) in fields)
        {
            // Stronger than on the page: a preview is seen small, beside a chat's other colours.
            var colour = palette.Washes[wash].WithAlpha((byte)Math.Min(255, palette.Washes[wash].Alpha * 2.2));
            using var shader = SKShader.CreateRadialGradient(new SKPoint(x, y), r, [colour, colour.WithAlpha(0)], [0, 0.66f], SKShaderTileMode.Clamp);
            using var paint = new SKPaint { Shader = shader, IsAntialias = true };
            canvas.DrawRect(0, 0, Width, Height, paint);
        }
    }

    /// <summary>The card: what is behind it blurred, a sheer fill over that, and a hairline edge, as --card-frosted is.</summary>
    private static void Frost(SKSurface surface, SKRect card)
    {
        var canvas = surface.Canvas;
        var round = new SKRoundRect(card, 32);

        using (var behind = surface.Snapshot())
        using (var blur = SKImageFilter.CreateBlur(28, 28))
        using (var paint = new SKPaint { ImageFilter = blur })
        {
            canvas.Save();
            canvas.ClipRoundRect(round, antialias: true);
            canvas.DrawImage(behind, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), paint);
            canvas.Restore();
        }

        using (var shadow = new SKPaint { Color = SKColors.Black.WithAlpha(90), IsAntialias = true, ImageFilter = SKImageFilter.CreateDropShadowOnly(0, 18, 30, 30, SKColors.Black.WithAlpha(110)) })
        {
            canvas.Save();
            canvas.ClipRoundRect(round, SKClipOperation.Difference, antialias: true);
            canvas.DrawRoundRect(round, shadow);
            canvas.Restore();
        }

        using var fill = new SKPaint { Color = new SKColor(28, 31, 33, 150), IsAntialias = true };
        canvas.DrawRoundRect(round, fill);

        using var edge = new SKPaint { Color = SKColors.White.WithAlpha(30), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f };
        canvas.DrawRoundRect(round, edge);
    }

    private static void Jacket(SKCanvas canvas, SKRect place, SKBitmap? cover, string title, SKColor accent)
    {
        var round = new SKRoundRect(place, 10);

        using (var shadow = new SKPaint { IsAntialias = true, Color = SKColors.Black, ImageFilter = SKImageFilter.CreateDropShadowOnly(0, 16, 22, 22, SKColors.Black.WithAlpha(150)) })
        {
            canvas.DrawRoundRect(round, shadow);
        }

        canvas.Save();
        canvas.ClipRoundRect(round, antialias: true);

        if (cover is not null)
        {
            // Filled as object-fit: cover does: the middle of a jacket of another shape.
            var scale = Math.Max(place.Width / cover.Width, place.Height / cover.Height);
            var w = cover.Width * scale;
            var h = cover.Height * scale;
            using var image = SKImage.FromBitmap(cover);
            canvas.DrawImage(image, new SKRect(place.MidX - w / 2, place.MidY - h / 2, place.MidX + w / 2, place.MidY + h / 2), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        else
        {
            // The initial, as a shelf card draws a book with no picture.
            using var ground = new SKPaint { Color = accent.WithAlpha(40) };
            canvas.DrawRect(place, ground);
            using var font = new SKFont(Bold.Value, 150);
            using var ink = new SKPaint { Color = accent, IsAntialias = true };
            var initial = Initial(title);
            canvas.DrawText(initial, place.MidX, place.MidY + font.Size * 0.36f, SKTextAlign.Center, font, ink);
        }

        canvas.Restore();
    }

    private static void Words(SKCanvas canvas, SKRect column, Content content, SKColor accent)
    {
        var y = column.Top;

        Wordmark(canvas, column.Left, y + 20, 20, InkFaint);
        y += 64;

        if (content.RecommendedBy is { } name)
        {
            y = Recommended(canvas, column, y, name, accent) + 30;
        }
        else
        {
            y += 18;
        }

        // The title as large as fits in three lines, the byline under it on one.
        var size = 44f;
        List<string>? lines = null;

        foreach (var tried in new[] { 66f, 58f, 50f, 44f })
        {
            var wrapped = Wrap(Bold.Value, tried, content.Title!, column.Width);

            if (wrapped.Count <= 3)
            {
                (size, lines) = (tried, wrapped);
                break;
            }
        }

        lines ??= Clip(Wrap(Bold.Value, size, content.Title!, column.Width), 3, Bold.Value, size, column.Width);

        using var titleFont = new SKFont(Bold.Value, size);
        using var titleInk = new SKPaint { Color = Ink, IsAntialias = true };

        foreach (var line in lines)
        {
            y += size * 1.12f;
            canvas.DrawText(line, column.Left, y - size * 0.22f, SKTextAlign.Left, titleFont, titleInk);
        }

        if (content.Byline is { Length: > 0 } byline)
        {
            using var bylineFont = new SKFont(Regular.Value, 30);
            using var bylineInk = new SKPaint { Color = InkSoft, IsAntialias = true };
            y += 24 + 30;
            canvas.DrawText(Ellipsis(byline, Regular.Value, 30, column.Width), column.Left, y, SKTextAlign.Left, bylineFont, bylineInk);
        }
    }

    /// <summary>"Kirill recommends", on the accent's soft pill, the name in the ink: as the public page says it.</summary>
    private static float Recommended(SKCanvas canvas, SKRect column, float top, string name, SKColor accent)
    {
        const float size = 26;
        using var nameFont = new SKFont(SemiBold.Value, size);
        using var restFont = new SKFont(Regular.Value, size);
        var shown = Ellipsis(name, SemiBold.Value, size, column.Width - 260);
        var nameWidth = nameFont.MeasureText(shown);
        var rest = " recommends";
        var width = nameWidth + restFont.MeasureText(rest) + 44;
        var pill = new SKRoundRect(new SKRect(column.Left, top, column.Left + width, top + 54), 27);

        using var ground = new SKPaint { Color = accent.WithAlpha(46), IsAntialias = true };
        canvas.DrawRoundRect(pill, ground);

        using var ink = new SKPaint { Color = Ink, IsAntialias = true };
        using var accentInk = new SKPaint { Color = accent, IsAntialias = true };
        var baseline = top + 27 + size * 0.36f;
        canvas.DrawText(shown, column.Left + 22, baseline, SKTextAlign.Left, nameFont, ink);
        canvas.DrawText(rest, column.Left + 22 + nameWidth, baseline, SKTextAlign.Left, restFont, accentInk);

        return top + 54;
    }

    /// <summary>ReadingTracker's own card, for an address that names no book.</summary>
    private static void Welcome(SKCanvas canvas, SKRect card, SKColor accent)
    {
        Wordmark(canvas, card.Left + 80, card.MidY - 30, 40, Ink);
        using var font = new SKFont(Regular.Value, 32);
        using var ink = new SKPaint { Color = InkSoft, IsAntialias = true };
        canvas.DrawText("Keep track of the books you read, and share the ones you love.", card.Left + 80, card.MidY + 40, SKTextAlign.Left, font, ink);
        using var bar = new SKPaint { Color = accent, IsAntialias = true };
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(card.Left + 80, card.MidY + 80, card.Left + 200, card.MidY + 86), 3), bar);
    }

    /// <summary>READINGTRACKER spaced out, as the header sets it.</summary>
    private static void Wordmark(SKCanvas canvas, float x, float baseline, float size, SKColor colour)
    {
        using var font = new SKFont(SemiBold.Value, size);
        using var ink = new SKPaint { Color = colour, IsAntialias = true };
        var spacing = size * 0.16f;

        foreach (var letter in "READINGTRACKER")
        {
            var text = letter.ToString();
            canvas.DrawText(text, x, baseline, SKTextAlign.Left, font, ink);
            x += font.MeasureText(text) + spacing;
        }
    }

    private static List<string> Wrap(SKTypeface face, float size, string text, float width)
    {
        using var font = new SKFont(face, size);
        var lines = new List<string>();
        var line = "";

        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var tried = line.Length == 0 ? word : $"{line} {word}";

            if (font.MeasureText(tried) <= width)
            {
                line = tried;
                continue;
            }

            if (line.Length > 0)
            {
                lines.Add(line);
            }

            line = word;

            // A word wider than the column is broken where it has to be.
            while (font.MeasureText(line) > width && line.Length > 1)
            {
                var fits = line.Length - 1;

                while (fits > 1 && font.MeasureText(line[..fits]) > width)
                {
                    fits--;
                }

                lines.Add(line[..fits]);
                line = line[fits..];
            }
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return lines;
    }

    private static List<string> Clip(List<string> lines, int most, SKTypeface face, float size, float width)
    {
        if (lines.Count <= most)
        {
            return lines;
        }

        var kept = lines.Take(most).ToList();
        kept[^1] = Ellipsis(kept[^1] + "…", face, size, width, force: true);
        return kept;
    }

    private static string Ellipsis(string text, SKTypeface face, float size, float width, bool force = false)
    {
        using var font = new SKFont(face, size);

        if (!force && font.MeasureText(text) <= width)
        {
            return text;
        }

        var cut = text.TrimEnd('…');

        while (cut.Length > 1 && font.MeasureText(cut.TrimEnd() + "…") > width)
        {
            cut = cut[..^1];
        }

        return cut.TrimEnd() + "…";
    }

    private static string Initial(string title) =>
        title.FirstOrDefault(char.IsLetterOrDigit) is var c and not '\0' ? char.ToUpperInvariant(c).ToString() : "?";

    private static SKTypeface Face(string file)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"ReadingTracker.Gateway.Previews.Fonts.{file}")
            ?? throw new InvalidOperationException($"The font {file} is not built into the Gateway.");

        return SKTypeface.FromStream(stream) ?? throw new InvalidOperationException($"The font {file} could not be read.");
    }
}
