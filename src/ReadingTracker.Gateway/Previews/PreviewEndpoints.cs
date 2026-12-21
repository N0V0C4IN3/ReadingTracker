using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using ReadingTracker.Gateway.Covers;

namespace ReadingTracker.Gateway.Previews;

/// <summary>
/// What a messenger is shown of a shared book's link (ADR-0021). Messengers fetch the address
/// but never run the app, so the Pi's nginx sends their fetchers, known by user agent, here
/// instead of to the app: a page of Open Graph and Twitter tags naming the Book, and the picture
/// those tags point at, drawn by <see cref="PreviewCard"/>. A link carrying a recommendation's
/// code (ADR-0020) is said to be recommended by its name, and by nothing else of the Reader.
///
/// Anybody may ask (PublicReads), paced by address like any caller with no reader. A picture is
/// drawn once for what it shows and then kept, so previews of one link cost nothing after the first.
/// </summary>
public static class PreviewEndpoints
{
    public const string CatalogClient = "previews-catalog";
    public const string LibraryClient = "previews-library";

    /// <summary>What a link to no book, or to a book that cannot be read, is shown as.</summary>
    private const string Tagline = "Keep track of the books you read, and share the ones you love.";

    private const int MostDescription = 200;

    private static readonly HtmlEncoder Html = HtmlEncoder.Create(UnicodeRanges.All);

    public static IServiceCollection AddPreviews(this IServiceCollection services, Uri catalog, Uri library)
    {
        services.AddHttpClient(CatalogClient, client =>
        {
            client.BaseAddress = catalog;
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        services.AddHttpClient(LibraryClient, client =>
        {
            client.BaseAddress = library;
            client.Timeout = TimeSpan.FromSeconds(5);
        });

        // About 150 pictures, kept for a day: what a busy evening of sharing comes to.
        services.AddKeyedSingleton<IMemoryCache>(nameof(PreviewEndpoints), (_, _) => new MemoryCache(new MemoryCacheOptions { SizeLimit = 32 * 1024 * 1024 }));

        return services;
    }

    public static void MapPreviewEndpoints(this IEndpointRouteBuilder endpoints, Uri publicOrigin)
    {
        endpoints.MapGet("/api/previews/books/{bookId}", async (
            string bookId,
            string? from,
            IHttpClientFactory clients,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var shown = await ShownAsync(bookId, from, clients, cancellationToken);
            var page = new Uri(publicOrigin, $"books/{Uri.EscapeDataString(bookId)}{(from is { Length: > 0 } ? $"?from={Uri.EscapeDataString(from)}" : "")}");
            var image = new Uri(publicOrigin, shown.Book is null
                ? $"api/previews/card"
                : $"api/previews/books/{shown.Book.Id}/card?{(shown.RecommendedBy is null ? "" : $"from={Uri.EscapeDataString(from!)}&")}v={shown.Version}");

            http.Response.Headers.CacheControl = "public, max-age=600";

            return Results.Content(Page(shown, page, image), "text/html; charset=utf-8");
        })
        .WithName("PreviewBook")
        .RequireAuthorization(PublicReads.Policy);

        // No .png on the end: the Pi's nginx answers any address ending so from the app's files.
        endpoints.MapGet("/api/previews/books/{bookId}/card", async (
            string bookId,
            string? from,
            IHttpClientFactory clients,
            [FromKeyedServices(nameof(PreviewEndpoints))] IMemoryCache cache,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var shown = await ShownAsync(bookId, from, clients, cancellationToken);
            var png = await CardAsync(shown, clients, cache, cancellationToken);

            http.Response.Headers.CacheControl = "public, max-age=86400";

            return Results.Bytes(png, "image/png");
        })
        .WithName("PreviewBookCard")
        .RequireAuthorization(PublicReads.Policy);

        endpoints.MapGet("/api/previews/card", async (
            IHttpClientFactory clients,
            [FromKeyedServices(nameof(PreviewEndpoints))] IMemoryCache cache,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var png = await CardAsync(Shown.Nothing, clients, cache, cancellationToken);

            http.Response.Headers.CacheControl = "public, max-age=86400";

            return Results.Bytes(png, "image/png");
        })
        .WithName("PreviewCard")
        .RequireAuthorization(PublicReads.Policy);
    }

    /// <summary>A Book as a preview needs it: Catalog's words, nothing of anybody's shelf.</summary>
    public sealed record PreviewBook(Guid Id, string Title, IReadOnlyList<string>? Authors, string? CoverUrl, string? Description);

    /// <summary>What a link shows: a Book, or none; and who recommends it, when the link's code says so.</summary>
    private sealed record Shown(PreviewBook? Book, string? RecommendedBy)
    {
        public static Shown Nothing { get; } = new(null, null);

        public string? Byline => Book?.Authors is { Count: > 0 } authors ? string.Join(", ", authors) : null;

        /// <summary>Changes with anything the picture shows, so a messenger asks for it again.</summary>
        public string Version => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{Book?.Title}\n{Byline}\n{Book?.CoverUrl}\n{RecommendedBy}")))[..12].ToLowerInvariant();
    }

    private static async Task<Shown> ShownAsync(string bookId, string? from, IHttpClientFactory clients, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(bookId, out var id))
        {
            return Shown.Nothing;
        }

        var book = GetAsync<PreviewBook>(clients.CreateClient(CatalogClient), $"api/books/{id}", cancellationToken);
        var recommendation = from is { Length: > 0 and <= 64 }
            ? GetAsync<Recommendation>(clients.CreateClient(LibraryClient), $"api/recommendations/{Uri.EscapeDataString(from)}", cancellationToken)
            : Task.FromResult<Recommendation?>(null);

        var found = await book;
        var said = await recommendation;

        // A code is believed only for the Book it was made for.
        return found is null ? Shown.Nothing : new Shown(found, said?.BookId == found.Id ? said.Name : null);
    }

    private sealed record Recommendation(Guid BookId, string? Name);

    private static async Task<T?> GetAsync<T>(HttpClient client, string path, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            using var response = await client.GetAsync(path, cancellationToken);

            return response.IsSuccessStatusCode
                ? await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web, cancellationToken)
                : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException && !cancellationToken.IsCancellationRequested)
        {
            // Out of reach is a link with nothing to say yet: the plain card, not an error.
            return null;
        }
    }

    private static async Task<byte[]> CardAsync(Shown shown, IHttpClientFactory clients, IMemoryCache cache, CancellationToken cancellationToken)
    {
        var key = $"card:{shown.Book?.Id}:{shown.Version}";

        if (cache.TryGetValue(key, out byte[]? kept) && kept is not null)
        {
            return kept;
        }

        byte[]? cover = null;

        if (CoverEndpoints.IsFromACoverHost(shown.Book?.CoverUrl, out var coverUrl))
        {
            cover = (await CoverEndpoints.FetchAsync(clients, coverUrl, cancellationToken))?.Bytes;
        }

        var png = PreviewCard.Draw(new PreviewCard.Content(shown.Book?.Title, shown.Byline, shown.RecommendedBy, cover));

        // A cover that did not come is tried again before long rather than kept missing all day.
        cache.Set(key, png, new MemoryCacheEntryOptions
        {
            Size = png.Length,
            AbsoluteExpirationRelativeToNow = cover is null && shown.Book?.CoverUrl is not null ? TimeSpan.FromMinutes(5) : TimeSpan.FromDays(1),
        });

        return png;
    }

    private static string Page(Shown shown, Uri page, Uri image)
    {
        var title = shown.Book is null ? "ReadingTracker"
            : shown.RecommendedBy is { } name ? $"{name} recommends {shown.Book.Title}"
            : shown.Book.Title;
        var description = shown.Book is null ? Tagline : Describe(shown);
        var alt = shown.Book is null ? "ReadingTracker" : $"The cover of {shown.Book.Title}{(shown.Byline is { } by ? $" by {by}" : "")}";

        // Every script as itself, not as numbered entities: a Russian title reads as one.
        string Attribute(string value) => Html.Encode(value);

        return $"""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <title>{Attribute(title)} · ReadingTracker</title>
            <meta name="description" content="{Attribute(description)}">
            <link rel="canonical" href="{Attribute(page.AbsoluteUri)}">
            <meta property="og:site_name" content="ReadingTracker">
            <meta property="og:type" content="{(shown.Book is null ? "website" : "book")}">
            <meta property="og:title" content="{Attribute(title)}">
            <meta property="og:description" content="{Attribute(description)}">
            <meta property="og:url" content="{Attribute(page.AbsoluteUri)}">
            <meta property="og:image" content="{Attribute(image.AbsoluteUri)}">
            <meta property="og:image:type" content="image/png">
            <meta property="og:image:width" content="{PreviewCard.Width}">
            <meta property="og:image:height" content="{PreviewCard.Height}">
            <meta property="og:image:alt" content="{Attribute(alt)}">
            <meta name="twitter:card" content="summary_large_image">
            <meta name="twitter:title" content="{Attribute(title)}">
            <meta name="twitter:description" content="{Attribute(description)}">
            <meta name="twitter:image" content="{Attribute(image.AbsoluteUri)}">
            </head>
            <body>
            <p><a href="{Attribute(page.AbsoluteUri)}">{Attribute(title)}</a></p>
            </body>
            </html>
            """;
    }

    /// <summary>"By Mary Shelley. " and the start of what Catalog says of the book, to a sentence's length.</summary>
    private static string Describe(Shown shown)
    {
        var by = shown.Byline is { } byline ? $"By {byline}. " : "";
        var about = shown.Book?.Description is { Length: > 0 } text ? string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : "";
        var room = Math.Max(0, MostDescription - by.Length);

        if (about.Length > room)
        {
            var cut = about[..room];
            var space = cut.LastIndexOf(' ');
            about = (space > room / 2 ? cut[..space] : cut).TrimEnd(',', ';', ':', '.', ' ') + "…";
        }

        return (by + about).Trim() is { Length: > 0 } said ? said : Tagline;
    }
}
