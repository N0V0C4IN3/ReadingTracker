using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using ReadingTracker.Gateway.Previews;
using SkiaSharp;

namespace ReadingTracker.Gateway.Tests;

/// <summary>
/// What a messenger shows of a shared book's link (ADR-0021): Open Graph tags naming the Book, and
/// the picture they point at. Anybody may ask, so these also hold it to the Book and the
/// recommender's name: nothing else of the Reader, and only covers from a cover host.
/// </summary>
[Collection(GatewayCollection.Name)]
public sealed class PreviewTests(GatewayFixture fixture)
{
    private const string Code = "AAAAAAAAAAAAAAAAAAAAAA";
    private const string GoogleCover = "https://books.google.com/books/content?id=abc&img=1";

    /// <summary>Catalog knows <paramref name="book"/>; Library says <see cref="Code"/> is <paramref name="name"/> recommending <paramref name="recommends"/>.</summary>
    private IReadOnlyList<HttpRequestMessage> Answer(Guid book, string title, string? coverUrl = null, Guid? recommends = null, string? name = "Ana")
    {
        var seen = fixture.ResetWithOkResponses();
        fixture.Downstream.Respond = request => request.RequestUri!.AbsolutePath switch
        {
            var path when path == $"/api/books/{book}" => StubHttpMessageHandler.Json(System.Text.Json.JsonSerializer.Serialize(new
            {
                id = book,
                title,
                authors = new[] { "Mary Shelley" },
                coverUrl,
                description = "A tale of a creature made and abandoned.",
            })),
            $"/api/recommendations/{Code}" => StubHttpMessageHandler.Json(System.Text.Json.JsonSerializer.Serialize(new
            {
                bookId = recommends ?? book,
                name,
            })),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };

        return seen;
    }

    private static string Tag(string page, string property) =>
        Regex.Match(page, $"""(?:property|name)="{property}" content="([^"]*)" """.TrimEnd()).Groups[1].Value;

    [Fact]
    public async Task Names_the_book_and_who_recommends_it_in_tags_a_messenger_reads()
    {
        var book = Guid.NewGuid();
        var seen = Answer(book, "Frankenstein");
        var nobody = fixture.CreateClient();
        nobody.DefaultRequestHeaders.Add("X-Reader-Id", "someone-else");

        var response = await nobody.GetAsync($"/api/previews/books/{book}?from={Code}");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Ana recommends Frankenstein", Tag(page, "og:title"));
        Assert.Equal("By Mary Shelley. A tale of a creature made and abandoned.", Tag(page, "og:description"));
        Assert.Equal($"{GatewayFixture.PublicOrigin}/books/{book}?from={Code}", Tag(page, "og:url"));
        Assert.StartsWith($"{GatewayFixture.PublicOrigin}/api/previews/books/{book}/card?from={Code}&amp;v=", Tag(page, "og:image"));
        Assert.Equal("summary_large_image", Tag(page, "twitter:card"));
        Assert.Equal("1200", Tag(page, "og:image:width"));
        Assert.All(seen, asked => Assert.False(asked.Headers.Contains("X-Reader-Id")));
        Assert.Equal(
            [$"/api/books/{book}", $"/api/recommendations/{Code}"],
            seen.Select(asked => asked.RequestUri!.AbsolutePath).Order());
    }

    [Fact]
    public async Task Writes_a_title_into_the_page_as_text_and_never_as_markup()
    {
        var book = Guid.NewGuid();
        Answer(book, "\"><script>alert(1)</script> Война и мир", name: "<b>Ana</b>");

        var page = await fixture.CreateClient().GetStringAsync($"/api/previews/books/{book}?from={Code}");

        Assert.DoesNotContain("<script>", page);
        Assert.DoesNotContain("<b>", page);
        Assert.Contains("&lt;b&gt;Ana&lt;/b&gt; recommends &quot;&gt;&lt;script&gt;", Tag(page, "og:title"));
        Assert.Contains("Война и мир", Tag(page, "og:title"));
    }

    [Fact]
    public async Task Believes_a_code_only_for_the_book_it_was_shared_for()
    {
        var book = Guid.NewGuid();
        Answer(book, "Frankenstein", recommends: Guid.NewGuid());

        var page = await fixture.CreateClient().GetStringAsync($"/api/previews/books/{book}?from={Code}");

        Assert.Equal("Frankenstein", Tag(page, "og:title"));
        Assert.DoesNotContain("from=", Tag(page, "og:image"));
    }

    [Theory]
    [InlineData("not-a-book")]
    [InlineData("00000000-0000-0000-0000-000000000001")]
    public async Task Shows_readingtracker_itself_for_a_link_to_no_book(string bookId)
    {
        Answer(Guid.NewGuid(), "Some other book");

        var page = await fixture.CreateClient().GetStringAsync($"/api/previews/books/{bookId}");

        Assert.Equal("ReadingTracker", Tag(page, "og:title"));
        Assert.Equal($"{GatewayFixture.PublicOrigin}/api/previews/card?v={PreviewCard.Design}", Tag(page, "og:image"));
    }

    [Fact]
    public async Task Draws_the_picture_at_the_size_previews_use_and_lets_it_be_kept()
    {
        var book = Guid.NewGuid();
        Answer(book, "Frankenstein");

        var response = await fixture.CreateClient().GetAsync($"/api/previews/books/{book}/card?from={Code}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromDays(1), response.Headers.CacheControl?.MaxAge);
        using var card = SKBitmap.Decode(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal((1200, 630), (card.Width, card.Height));
    }

    [Fact]
    public async Task Draws_a_picture_once_and_fetches_its_cover_once()
    {
        var book = Guid.NewGuid();
        Answer(book, "Frankenstein", coverUrl: GoogleCover);
        fixture.CoverHosts.Requests.Clear();
        fixture.CoverHosts.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(Png(40, 60, SKColors.DarkGreen)) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } },
        };
        var nobody = fixture.CreateClient();

        var first = await nobody.GetByteArrayAsync($"/api/previews/books/{book}/card");
        var again = await nobody.GetByteArrayAsync($"/api/previews/books/{book}/card");

        Assert.Equal(first, again);
        Assert.Equal(GoogleCover, fixture.CoverHosts.Requests.Single().RequestUri!.ToString());
    }

    [Fact]
    public async Task Never_fetches_a_cover_from_anywhere_but_a_cover_host()
    {
        var book = Guid.NewGuid();
        Answer(book, "Frankenstein", coverUrl: "https://internal.example/secret.png");
        fixture.CoverHosts.Requests.Clear();

        var response = await fixture.CreateClient().GetAsync($"/api/previews/books/{book}/card");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(fixture.CoverHosts.Requests);
    }

    [Fact]
    public async Task Hands_a_kept_picture_back_without_asking_catalog_or_library_again()
    {
        var book = Guid.NewGuid();
        var seen = Answer(book, "Frankenstein");
        var nobody = fixture.CreateClient();
        var page = await nobody.GetStringAsync($"/api/previews/books/{book}");
        var card = new Uri(Tag(page, "og:image").Replace("&amp;", "&")).PathAndQuery;

        var first = await nobody.GetByteArrayAsync(card);
        var askedBefore = seen.Count;
        var again = await nobody.GetByteArrayAsync(card);

        Assert.Equal(first, again);
        Assert.Equal(askedBefore, seen.Count);
    }

    [Fact]
    public async Task Says_a_preview_made_while_catalog_was_out_of_reach_is_not_to_be_kept()
    {
        fixture.ResetWithOkResponses();
        fixture.Downstream.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        var book = Guid.NewGuid();
        var nobody = fixture.CreateClient();

        var page = await nobody.GetAsync($"/api/previews/books/{book}");
        var card = await nobody.GetAsync($"/api/previews/books/{book}/card");

        Assert.Equal("ReadingTracker", Tag(await page.Content.ReadAsStringAsync(), "og:title"));
        Assert.True(page.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.OK, card.StatusCode);
        Assert.True(card.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Draws_a_card_for_a_title_and_a_name_in_scripts_its_type_does_not_have()
    {
        var book = Guid.NewGuid();
        Answer(book, "ノルウェイの森", name: "美咲 \U0001F469\u200D\U0001F467");

        var response = await fixture.CreateClient().GetAsync($"/api/previews/books/{book}/card?from={Code}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var card = SKBitmap.Decode(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal((1200, 630), (card.Width, card.Height));
    }

    [Theory]
    [InlineData("Frankenstein", "Besley")]
    [InlineData("Les Misérables", "Besley")]
    [InlineData("Válka s mloky: Čapek", "Besley")]
    [InlineData("“It’s 1984…” — Orwell & co.", "Besley")]
    [InlineData("Преступление и наказание", "Inter")]
    [InlineData("Мастер и Margarita", "Inter")]
    [InlineData("Οδύσσεια", "Inter")]
    [InlineData("ノルウェイの森", null)]
    [InlineData("Frankenstein 森", null)]
    public void Sets_a_title_whole_in_besley_or_in_inter_or_leaves_it_off(string title, string? family) =>
        Assert.Equal(family, PreviewCard.TitleFace(title)?.FamilyName.Split(' ')[0]);

    [Theory]
    [InlineData("It")]
    [InlineData("Frankenstein; or, the Modern Prometheus")]
    [InlineData("The Strange Case of Dr Jekyll and Mr Hyde, with Other Fables, Collected Letters and a Long Afterword by the Editor of the First Edition")]
    [InlineData("Donaudampfschifffahrtselektrizitätenhauptbetriebswerkbauunterbeamtengesellschaft, Donaudampfschifffahrtsgesellschaftskapitän")]
    public void Keeps_a_title_clear_of_the_cover_the_authors_line_and_the_cards_edge(string title)
    {
        using var bare = Card(Undrawn);
        using var titled = Card(title);
        using var signed = Card(title, "Mary Shelley");
        var words = Differing(titled, bare);
        var author = Differing(signed, titled);

        Assert.True(words.Left > 390, $"The title starts at {words.Left}, over the cover.");
        Assert.True(words.Right <= 1100, $"The title runs to {words.Right}, past its column.");
        Assert.True(words.Bottom < author.Top, $"The title reaches down to {words.Bottom}, and the author's line starts at {author.Top}.");
        Assert.True(author.Bottom < 570, $"The author's line reaches down to {author.Bottom}, past the card.");
    }

    [Theory]
    [InlineData("Frankenstein", 500)]
    [InlineData("Мастер", 246)]
    public void Draws_a_title_as_wide_as_its_font_and_spacing_make_it(string title, int width)
    {
        using var bare = Card(Undrawn);
        using var titled = Card(title);

        Assert.InRange(Differing(titled, bare).Width, width - 4, width + 4);
    }

    [Theory]
    [InlineData("Pourquoi\u202F?", "Pourquoi\u00A0?")]
    [InlineData("\uFEFFLes Mise\u0301rables", "Les Misérables")]
    [InlineData("War\tand\u200B Peace", "War and Peace")]
    [InlineData("Word™\uFE0F", "Word™")]
    [InlineData("Broken\uFFFE", Undrawn)]
    public void Draws_a_title_with_no_box_for_what_cannot_be_seen_and_its_accents_in_place(string title, string plain)
    {
        using var one = Card(title);
        using var other = Card(plain);

        Assert.Equal(other.Pixels, one.Pixels);
    }

    [Fact]
    public void Lets_the_card_show_through_the_logo_on_a_books_picture()
    {
        foreach (var cover in new byte[]?[] { null, Png(40, 60, SKColors.DarkGreen), Png(40, 60, SKColors.White), Png(40, 60, SKColors.Crimson) })
        {
            using var card = SKBitmap.Decode(PreviewCard.DrawBook(new("Frankenstein", "Mary Shelley", RecommendedBy: null, cover)));

            // In the stem of the R and of the T, and the bare card just under each.
            Assert.Equal(0.40f, WhiteOver(card.GetPixel(455, 120), card.GetPixel(455, 134)), 0.02f);
            Assert.Equal(0.28f, WhiteOver(card.GetPixel(578, 120), card.GetPixel(578, 134)), 0.02f);
        }
    }

    [Fact]
    public void Has_the_logo_in_its_own_colours_on_readingtrackers_picture()
    {
        using var card = SKBitmap.Decode(PreviewCard.DrawWelcome());

        Assert.Equal(new SKColor(0xf2, 0xb8, 0x4b), card.GetPixel(152, 268));
        Assert.Equal(new SKColor(0xf6, 0xf3, 0xea), card.GetPixel(402, 268));
        Assert.Equal(new SKColor(0x6f, 0xae, 0x8e), card.GetPixel(430, 268));
    }

    [Theory]
    [InlineData("wm-reading", "read")]
    [InlineData("wm-tracker", "left")]
    public void Draws_the_logo_from_the_same_outlines_as_the_web_frontend(string there, string here)
    {
        var src = new DirectoryInfo(AppContext.BaseDirectory);

        while (!Directory.Exists(Path.Combine(src.FullName, "src", "ReadingTracker.Web")))
        {
            src = src.Parent ?? throw new InvalidOperationException("Not run from inside the repository.");
        }

        string Read(params string[] path) => File.ReadAllText(Path.Combine([src.FullName, "src", .. path]));
        var word = Regex.Match(Read("ReadingTracker.Web", "wwwroot", "index.html"), $"""<g id="{there}">(.*?)</g>""", RegexOptions.Singleline).Value;
        var letters = string.Concat(Regex.Matches(word, """ d="([^"]+)" """.TrimEnd()).Select(letter => letter.Groups[1].Value));

        Assert.NotEmpty(letters);
        Assert.Contains($"""id="{here}" """, Read("ReadingTracker.Gateway", "Previews", "Logo.svg"));
        Assert.Contains($"""d="{letters}" """.TrimEnd(), Read("ReadingTracker.Gateway", "Previews", "Logo.svg"));
    }

    /// <summary>How strong a white laid over <paramref name="ground"/> makes <paramref name="seen"/>, from 0 to 1.</summary>
    private static float WhiteOver(SKColor seen, SKColor ground) =>
        (seen.Red + seen.Green + seen.Blue - ground.Red - ground.Green - ground.Blue) / (765f - ground.Red - ground.Green - ground.Blue);

    /// <summary>A title no font here has, which is left off: a card with nothing where the title goes.</summary>
    private const string Undrawn = "森";

    private static SKBitmap Card(string title, string? byline = null) =>
        SKBitmap.Decode(PreviewCard.DrawBook(new(title, byline, RecommendedBy: "Ana", Cover: Png(40, 60, SKColors.DarkGreen))));

    /// <summary>The box round every pixel two pictures of one size do not share.</summary>
    private static SKRectI Differing(SKBitmap one, SKBitmap other)
    {
        var (a, b) = (one.Pixels, other.Pixels);
        var at = Enumerable.Range(0, a.Length).Where(i => a[i] != b[i]).Select(i => (X: i % one.Width, Y: i / one.Width)).ToList();

        return new SKRectI(at.Min(p => p.X), at.Min(p => p.Y), at.Max(p => p.X), at.Max(p => p.Y));
    }

    [Fact]
    public async Task Draws_the_card_without_a_cover_that_broke_off_on_its_way()
    {
        var book = Guid.NewGuid();
        Answer(book, "Frankenstein", coverUrl: GoogleCover);
        fixture.CoverHosts.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new BreaksOff()) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } },
        };

        var response = await fixture.CreateClient().GetAsync($"/api/previews/books/{book}/card");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(TimeSpan.FromMinutes(5), response.Headers.CacheControl?.MaxAge);

        // Kept, still without its cover: still not to be kept for long.
        var again = await fixture.CreateClient().GetAsync($"/api/previews/books/{book}/card");
        Assert.Equal(TimeSpan.FromMinutes(5), again.Headers.CacheControl?.MaxAge);
    }

    [Fact]
    public async Task Stops_putting_a_stopped_links_name_on_its_picture_at_once()
    {
        var book = Guid.NewGuid();
        Answer(book, "Frankenstein");
        var nobody = fixture.CreateClient();
        var page = await nobody.GetStringAsync($"/api/previews/books/{book}?from={Code}");
        var card = new Uri(Tag(page, "og:image").Replace("&amp;", "&")).PathAndQuery;
        var named = await nobody.GetByteArrayAsync(card);

        Answer(book, "Frankenstein", recommends: Guid.NewGuid());
        var stopped = await nobody.GetByteArrayAsync(card);

        Assert.NotEqual(named, stopped);
    }

    [Fact]
    public async Task Says_a_picture_drawn_while_library_was_out_of_reach_is_not_to_be_kept()
    {
        var book = Guid.NewGuid();
        Answer(book, "Frankenstein");
        var answers = fixture.Downstream.Respond;
        fixture.Downstream.Respond = request => request.RequestUri!.AbsolutePath.StartsWith("/api/recommendations/")
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            : answers(request);

        var response = await fixture.CreateClient().GetAsync($"/api/previews/books/{book}/card?from={Code}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    /// <summary>A body that starts, then fails, as a connection reset halfway does.</summary>
    private sealed class BreaksOff : MemoryStream
    {
        public BreaksOff() : base([0x89, 0x50, 0x4E, 0x47]) { }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Position == 0 ? base.ReadAsync(buffer, cancellationToken) : throw new IOException("Connection reset.");
    }

    private static byte[] Png(int width, int height, SKColor colour)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(colour);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }
}
