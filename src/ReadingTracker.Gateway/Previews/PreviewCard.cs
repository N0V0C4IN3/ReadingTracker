using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Text;
using SkiaSharp;

namespace ReadingTracker.Gateway.Previews;

/// <summary>
/// The picture a messenger shows under a shared book's link (ADR-0021), in the app's look on its
/// dark theme: the jacket's colours as the mesh behind (JacketPalette), the frosted card on it,
/// the cover on the card, and the title and author beside it, with the recommender's name above
/// them in the jacket's accent when the link names one. 1200×630, the size Open Graph previewers
/// crop least.
///
/// The title is in Besley where it can be (TitleFace), and everything else in Inter, which has
/// Latin, Greek and Cyrillic. Words in any other script would draw as empty boxes, so they are left
/// off the picture instead: the messenger shows them in the tags beside it anyway.
/// </summary>
public static class PreviewCard
{
    public const int Width = 1200;
    public const int Height = 630;

    /// <summary>
    /// Raised with any change to how the card is drawn. It is part of a card's address
    /// (PreviewEndpoints), so one kept by a messenger in the old look is not shown for the new.
    /// </summary>
    public const int Design = 3;

    /// <summary>What ReadingTracker says of itself, on its own card and wherever a book says nothing.</summary>
    public const string Tagline = "Keep track of the books you read, and share the ones you love.";

    /// <summary>A cover larger than this is not one, whatever its file size: it is not decoded at all.</summary>
    private const long MostCoverPixels = 16_000_000;

    /// <summary>How much closer Besley's letters are set, in ems: KEEP IN STEP with h1 in the web frontend's app.css.</summary>
    private const float BesleySpacing = -0.035f;

    private static readonly Lazy<SKTypeface> Besley = new(() => Face("Besley-Black.ttf"));
    private static readonly Lazy<SKTypeface> Bold = new(() => Face("Inter-Bold.ttf"));
    private static readonly Lazy<SKTypeface> SemiBold = new(() => Face("Inter-SemiBold.ttf"));
    private static readonly Lazy<SKTypeface> Regular = new(() => Face("Inter-Regular.ttf"));

    /// <summary>What the card shows of a book.</summary>
    public sealed record BookContent(string Title, string? Byline, string? RecommendedBy, ReadOnlyMemory<byte>? Cover);

    public static byte[] DrawBook(BookContent content)
    {
        content = content with { Title = Plain(content.Title), Byline = Plain(content.Byline), RecommendedBy = Plain(content.RecommendedBy) };

        using var cover = content.Cover is { } bytes ? Decode(bytes) : null;
        var palette = cover is null ? JacketPalette.Theme : JacketPalette.Of(cover);

        return Draw(palette, cover, (canvas, card) =>
        {
            Jacket(canvas, new SKRect(110, 105, 110 + 280, 105 + 420), cover, content.Title, palette.Accent);
            Words(canvas, new SKRect(450, 110, 1090, 520), content, palette.Accent);
        });
    }

    /// <summary>ReadingTracker's own card, for an address that names no book.</summary>
    public static byte[] DrawWelcome() => Draw(JacketPalette.Theme, cover: null, (canvas, card) =>
    {
        Wordmark(canvas, card.Left + 80, card.MidY - 30, 40, DarkTheme.Ink);
        using var font = new SKFont(Regular.Value, 32);
        using var ink = new SKPaint { Color = DarkTheme.InkSoft, IsAntialias = true };
        canvas.DrawText(Tagline, card.Left + 80, card.MidY + 40, SKTextAlign.Left, font, ink);
        using var bar = new SKPaint { Color = DarkTheme.Accent, IsAntialias = true };
        canvas.DrawRoundRect(new SKRoundRect(new SKRect(card.Left + 80, card.MidY + 80, card.Left + 200, card.MidY + 86), 3), bar);
    });

    private static byte[] Draw(JacketPalette palette, SKBitmap? cover, Action<SKCanvas, SKRect> onCard)
    {
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul))
            ?? throw new InvalidOperationException("Skia could not make a surface.");

        Mesh(surface.Canvas, palette, cover);

        var card = new SKRect(60, 60, Width - 60, Height - 60);
        Frost(surface, card);
        onCard(surface.Canvas, card);

        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    /// <summary>
    /// The cover, read for its size before anything else, and decoded no larger than the card
    /// needs where its format allows. Null for what is not a picture, or is far too large to be a cover.
    /// </summary>
    private static SKBitmap? Decode(ReadOnlyMemory<byte> bytes)
    {
        using var data = SKData.CreateCopy(bytes.Span);
        using var codec = SKCodec.Create(data);

        if (codec is null || (long)codec.Info.Width * codec.Info.Height > MostCoverPixels)
        {
            return null;
        }

        var scale = Math.Min(1f, 840f / Math.Max(1, codec.Info.Height));
        var size = codec.GetScaledDimensions(scale);
        var bitmap = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul));

        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) is SKCodecResult.Success or SKCodecResult.IncompleteInput)
        {
            return bitmap;
        }

        bitmap.Dispose();
        return null;
    }

    /// <summary>The page behind: its ground, the washes in the places app.css puts them, and the jacket blurred into it.</summary>
    private static void Mesh(SKCanvas canvas, JacketPalette palette, SKBitmap? cover)
    {
        canvas.Clear(palette.Ground);

        if (cover is not null)
        {
            // The jacket itself, very soft, so the card has something to frost.
            using var blur = SKImageFilter.CreateBlur(70, 70);
            using var paint = new SKPaint { ImageFilter = blur, Color = SKColors.White.WithAlpha(70) };
            using var image = SKImage.FromBitmap(cover);
            canvas.DrawImage(image, new SKRect(560, -120, 1320, 760), new SKSamplingOptions(SKFilterMode.Linear), paint);
        }

        (float X, float Y, float R, SKColor Wash)[] fields =
        [
            (0.12f * Width, 0.10f * Height, 760, palette.Washes[0]),
            (0.88f * Width, 0.03f * Height, 700, palette.Washes[1]),
            (0.76f * Width, 0.96f * Height, 760, DarkTheme.WashFoot),
            (0.14f * Width, 1.00f * Height, 640, palette.Washes[2]),
        ];

        foreach (var (x, y, r, wash) in fields)
        {
            // Stronger than on the page: a preview is seen small, beside a chat's other colours.
            var colour = wash.WithAlpha((byte)Math.Min(255, wash.Alpha * 1.3));
            using var shader = SKShader.CreateRadialGradient(new SKPoint(x, y), r, [colour, colour.WithAlpha(0)], [0, 0.66f], SKShaderTileMode.Clamp);
            using var paint = new SKPaint { Shader = shader, IsAntialias = true };
            canvas.DrawRect(0, 0, Width, Height, paint);
        }
    }

    /// <summary>The card: what is behind it blurred, --card-frosted over that, and a hairline edge.</summary>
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

        using (var shadowFilter = SKImageFilter.CreateDropShadowOnly(0, 18, 30, 30, SKColors.Black.WithAlpha(110)))
        using (var shadow = new SKPaint { Color = SKColors.Black.WithAlpha(90), IsAntialias = true, ImageFilter = shadowFilter })
        {
            canvas.Save();
            canvas.ClipRoundRect(round, SKClipOperation.Difference, antialias: true);
            canvas.DrawRoundRect(round, shadow);
            canvas.Restore();
        }

        using var fill = new SKPaint { Color = DarkTheme.CardFrosted, IsAntialias = true };
        canvas.DrawRoundRect(round, fill);

        using var edge = new SKPaint { Color = SKColors.White.WithAlpha(30), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f };
        canvas.DrawRoundRect(round, edge);
    }

    private static void Jacket(SKCanvas canvas, SKRect place, SKBitmap? cover, string title, SKColor accent)
    {
        var round = new SKRoundRect(place, 10);

        using (var shadowFilter = SKImageFilter.CreateDropShadowOnly(0, 16, 22, 22, SKColors.Black.WithAlpha(150)))
        using (var shadow = new SKPaint { IsAntialias = true, Color = SKColors.Black, ImageFilter = shadowFilter })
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
            // The initial, as a shelf card draws a book with no picture; just the jacket's colour
            // when the title starts with a letter Inter does not have.
            using var ground = new SKPaint { Color = accent.WithAlpha(40) };
            canvas.DrawRect(place, ground);
            using var font = new SKFont(Bold.Value, 150);

            if (Initial(title) is { } initial && Drawable(Bold.Value, initial))
            {
                using var ink = new SKPaint { Color = accent, IsAntialias = true };
                canvas.DrawText(initial, place.MidX, place.MidY + font.Size * 0.36f, SKTextAlign.Center, font, ink);
            }
        }

        canvas.Restore();
    }

    private static void Words(SKCanvas canvas, SKRect column, BookContent content, SKColor accent)
    {
        var y = column.Top;

        Wordmark(canvas, column.Left, y + 20, 20, DarkTheme.InkFaint);
        y += 64;

        using var nameFont = new SKFont(SemiBold.Value, 26);
        y = content.RecommendedBy is { } name && !string.IsNullOrWhiteSpace(name) && Drawable(SemiBold.Value, name)
            ? Recommended(canvas, column, y, name, nameFont, accent) + 30
            : y + 18;

        // The title as large as fits in three lines, the byline under it on one; each left off
        // on its own when it cannot be drawn.
        if (TitleFace(content.Title) is { } titleFace)
        {
            using var titleFont = new SKFont(titleFace);
            var title = new Lettering(titleFont, titleFace == Besley.Value ? BesleySpacing : 0);
            using var titleInk = new SKPaint { Color = DarkTheme.Ink, IsAntialias = true };

            foreach (var line in TitleLines(title, content.Title, column.Width))
            {
                y += titleFont.Size * 1.12f;
                title.Draw(canvas, line, column.Left, y - titleFont.Size * 0.22f, titleInk);
            }
        }

        using var bylineFont = new SKFont(Regular.Value, 30);

        if (content.Byline is { Length: > 0 } byline && Drawable(Regular.Value, byline))
        {
            using var bylineInk = new SKPaint { Color = DarkTheme.InkSoft, IsAntialias = true };
            y += 24 + 30;
            canvas.DrawText(Fit(byline, new(bylineFont), column.Width), column.Left, y, SKTextAlign.Left, bylineFont, bylineInk);
        }
    }

    /// <summary>
    /// The one font a title is drawn in: Besley when it has every letter and none is Greek or
    /// Cyrillic, else Inter, else none. Never two in one title. The file here has those two
    /// alphabets, but the web frontend's copy does not: in Besley, such a title would not match
    /// the page it opens.
    /// </summary>
    public static SKTypeface? TitleFace(string title) =>
        !title.Any(GreekOrCyrillic) && Drawable(Besley.Value, title) ? Besley.Value
        : Drawable(Bold.Value, title) ? Bold.Value
        : null;

    private static bool GreekOrCyrillic(char letter) => letter is >= '\u0370' and <= '\u052F';

    /// <summary>Sets the font to the largest of the title's sizes at which it wraps to three lines; else to the smallest, the third line shortened.</summary>
    private static List<string> TitleLines(Lettering title, string text, float width)
    {
        List<string> lines = [];

        foreach (var size in new[] { 66f, 58f, 50f, 44f })
        {
            title.Font.Size = size;
            lines = Wrap(title, text, width);

            if (lines.Count <= 3)
            {
                return lines;
            }
        }

        return [.. lines.Take(2), Shorten(lines[2], title, width)];
    }

    /// <summary>"Kirill recommends", on the accent's soft pill, the name in the ink: as the public page says it.</summary>
    private static float Recommended(SKCanvas canvas, SKRect column, float top, string name, SKFont nameFont, SKColor accent)
    {
        using var restFont = new SKFont(Regular.Value, nameFont.Size);
        var shown = Fit(name, new(nameFont), column.Width - 260);
        var nameWidth = nameFont.MeasureText(shown);
        const string rest = " recommends";
        var width = nameWidth + restFont.MeasureText(rest) + 44;
        var pill = new SKRoundRect(new SKRect(column.Left, top, column.Left + width, top + 54), 27);

        using var ground = new SKPaint { Color = accent.WithAlpha(46), IsAntialias = true };
        canvas.DrawRoundRect(pill, ground);

        using var ink = new SKPaint { Color = DarkTheme.Ink, IsAntialias = true };
        using var accentInk = new SKPaint { Color = accent, IsAntialias = true };
        var baseline = top + 27 + nameFont.Size * 0.36f;
        canvas.DrawText(shown, column.Left + 22, baseline, SKTextAlign.Left, nameFont, ink);
        canvas.DrawText(rest, column.Left + 22 + nameWidth, baseline, SKTextAlign.Left, restFont, accentInk);

        return top + 54;
    }

    /// <summary>READINGTRACKER spaced out, as the header sets it.</summary>
    private static void Wordmark(SKCanvas canvas, float x, float baseline, float size, SKColor colour)
    {
        using var font = new SKFont(SemiBold.Value, size);
        using var ink = new SKPaint { Color = colour, IsAntialias = true };
        new Lettering(font, 0.16f).Draw(canvas, "READINGTRACKER", x, baseline, ink);
    }

    /// <summary>
    /// The words as they are drawn: an accent joined to its letter, every space one that all the
    /// fonts here have, and the invisible characters a name may keep (ADR-0020) gone. A font draws
    /// one it lacks as an empty box, like any other.
    /// </summary>
    [return: NotNullIfNotNull(nameof(text))]
    private static string? Plain(string? text) =>
        text is null ? null : string.Concat(text.EnumerateRunes().Select(rune => Rune.GetUnicodeCategory(rune) switch
        {
            UnicodeCategory.Format => "",
            // How the character before is to look, as text or as an emoji.
            _ when rune.Value is >= 0xFE00 and <= 0xFE0F => "",
            // Not a character at all, and Normalize throws at it: as one that no font here has.
            _ when rune.Value is 0xFFFE => "\uFFFD",
            UnicodeCategory.SpaceSeparator when rune.Value is 0x00A0 or 0x2007 or 0x202F => "\u00A0",
            UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.Control => " ",
            _ => rune.ToString(),
        })).Normalize();

    /// <summary>Whether the font has everything in <paramref name="text"/>, once Plain.</summary>
    private static bool Drawable(SKTypeface face, string text)
    {
        using var font = new SKFont(face);
        return font.ContainsGlyphs(text);
    }

    /// <summary>A font with its letters set closer or wider than they come, by <paramref name="Spacing"/> of its size.</summary>
    private readonly record struct Lettering(SKFont Font, float Spacing = 0)
    {
        public float Measure(string text) =>
            Font.MeasureText(text) + Math.Max(0, Font.CountGlyphs(text) - 1) * Spacing * Font.Size;

        public void Draw(SKCanvas canvas, string text, float x, float baseline, SKPaint ink)
        {
            var places = Font.GetGlyphPositions(text, new SKPoint(x, baseline));

            for (var i = 0; i < places.Length; i++)
            {
                places[i].Offset(i * Spacing * Font.Size, 0);
            }

            using var letters = SKTextBlob.CreatePositioned(text, Font, places);

            // Null for a line with nothing in it to draw.
            if (letters is not null)
            {
                canvas.DrawText(letters, 0, 0, ink);
            }
        }
    }

    private static List<string> Wrap(Lettering font, string text, float width)
    {
        var lines = new List<string>();
        var line = "";

        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var tried = line.Length == 0 ? word : $"{line} {word}";

            if (font.Measure(tried) <= width)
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
            while (font.Measure(line) > width && line.Length > 1)
            {
                var fits = line.Length - 1;

                while (fits > 1 && font.Measure(line[..fits]) > width)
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

    /// <summary>The text as it is when it fits; else shortened to fit with "…".</summary>
    private static string Fit(string text, Lettering font, float width) =>
        font.Measure(text) <= width ? text : Shorten(text, font, width);

    /// <summary>The text, cut until it fits with "…" after it: a line that goes on past where the card stops it.</summary>
    private static string Shorten(string text, Lettering font, float width)
    {
        var cut = text;

        while (cut.Length > 1 && font.Measure(cut.TrimEnd() + "…") > width)
        {
            cut = cut[..^1];
        }

        return cut.TrimEnd() + "…";
    }

    private static string? Initial(string title) =>
        title.FirstOrDefault(char.IsLetterOrDigit) is var c and not '\0' ? char.ToUpperInvariant(c).ToString() : null;

    private static SKTypeface Face(string file)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"ReadingTracker.Gateway.Previews.Fonts.{file}")
            ?? throw new InvalidOperationException($"The font {file} is not built into the Gateway.");

        return SKTypeface.FromStream(stream) ?? throw new InvalidOperationException($"The font {file} could not be read.");
    }
}
