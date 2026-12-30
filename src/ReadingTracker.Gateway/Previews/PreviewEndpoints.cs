using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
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
/// kept in memory under the version its address carries. One that names nobody is handed back by
/// that alone, asking nothing of Catalog or Library; one that names somebody asks Library each
/// time, so that a link taken back (its book off the sharer's shelf) stops saying who sent it at once. At most two are drawn at once.
///
/// A link to no book is shown as ReadingTracker itself. So is one whose Book could not be read
/// because Catalog or Library did not answer, but that is logged and sent to be kept by nobody:
/// messengers keep previews for a long time, and a short outage should not become one.
/// </summary>
public static class PreviewEndpoints
{
    public const string CatalogClient = "previews-catalog";
    public const string LibraryClient = "previews-library";

    private const int MostDescription = 200;

    private static readonly HtmlEncoder Html = HtmlEncoder.Create(UnicodeRanges.All);

    /// <summary>Drawing is the slow part, and the Pi's to share with everything else it does.</summary>
    private static readonly SemaphoreSlim Drawing = new(2);

    /// <summary>ReadingTracker's own card, for every link to no book: the same picture for everybody.</summary>
    private static readonly Lazy<byte[]> Welcome = new(PreviewCard.DrawWelcome);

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
            ILoggerFactory logs,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var (shown, reached) = await ShownAsync(bookId, from, clients, logs, cancellationToken);
            var page = new Uri(publicOrigin, $"books/{Uri.EscapeDataString(bookId)}{(from is { Length: > 0 } ? $"?from={Uri.EscapeDataString(from)}" : "")}");

            http.Response.Headers.CacheControl = reached ? "public, max-age=600" : "no-store";

            return Results.Content(
                shown is null ? WelcomePage(page, new Uri(publicOrigin, $"api/previews/card?v={PreviewCard.Design}")) : BookPage(shown, page, new Uri(publicOrigin, shown.CardPath)),
                "text/html; charset=utf-8");
        })
        .WithName("PreviewBook")
        .RequireAuthorization(PublicReads.Policy);

        // No .png on the end: the Pi's nginx answers any address ending so from the app's files.
        endpoints.MapGet("/api/previews/books/{bookId}/card", async (
            string bookId,
            string? from,
            string? v,
            IHttpClientFactory clients,
            ILoggerFactory logs,
            [FromKeyedServices(nameof(PreviewEndpoints))] IMemoryCache cache,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            // Asked for by the address a page gave out, naming nobody: kept already, with nothing
            // to ask anybody. A name is asked of Library every time, as it may have been stopped.
            if (from is not { Length: > 0 } && v is { Length: > 0 } && cache.TryGetValue(CardKey(bookId, null, v), out Kept? kept) && kept is not null)
            {
                http.Response.Headers.CacheControl = CacheFor(kept.Whole);
                return Results.Bytes(kept.Png, "image/png");
            }

            var (shown, reached) = await ShownAsync(bookId, from, clients, logs, cancellationToken);

            if (shown is null)
            {
                http.Response.Headers.CacheControl = reached ? "public, max-age=86400" : "no-store";
                return Results.Bytes(Welcome.Value, "image/png");
            }

            var card = await CardAsync(shown, clients, cache, cancellationToken);

            // Library out of reach: the picture may lack the name its address carries, so it is
            // for this asking only.
            http.Response.Headers.CacheControl = reached ? CacheFor(card.Whole) : "no-store";

            return Results.Bytes(card.Png, "image/png");
        })
        .WithName("PreviewBookCard")
        .RequireAuthorization(PublicReads.Policy);

        endpoints.MapGet("/api/previews/card", (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "public, max-age=86400";

            return Results.Bytes(Welcome.Value, "image/png");
        })
        .WithName("PreviewCard")
        .RequireAuthorization(PublicReads.Policy);
    }

    /// <summary>A Book as a preview needs it: Catalog's words, nothing of anybody's shelf.</summary>
    public sealed record PreviewBook(Guid Id, string Title, IReadOnlyList<string>? Authors, string? CoverUrl, string? Description);

    /// <summary>
    /// A Book a link shows, and who recommends it: <see cref="Code"/> and <see cref="RecommendedBy"/>
    /// only when Library says the link's code was made for this Book.
    /// </summary>
    private sealed record Shown(PreviewBook Book, string? Code, string? RecommendedBy)
    {
        public string? Byline => Book.Authors is { Count: > 0 } authors ? string.Join(", ", authors) : null;

        /// <summary>Changes with anything the picture shows, and with how it is drawn, so a messenger asks for it again.</summary>
        public string Version => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{Book.Title}\n{Byline}\n{Book.CoverUrl}\n{RecommendedBy}\n{PreviewCard.Design}")))[..12].ToLowerInvariant();

        public string CardPath =>
            $"api/previews/books/{Book.Id}/card?{(Code is null ? "" : $"from={Uri.EscapeDataString(Code)}&")}v={Version}";

        public string CardKey => PreviewEndpoints.CardKey(Book.Id.ToString(), Code, Version);
    }

    /// <summary>A drawn picture, and whether it is whole, with the cover it should have.</summary>
    private sealed record Kept(byte[] Png, bool Whole);

    /// <summary>A cover that did not come is tried again before long rather than kept missing all day.</summary>
    private static string CacheFor(bool whole) => whole ? "public, max-age=86400" : "public, max-age=300";

    private static string CardKey(string bookId, string? code, string version) => $"card:{bookId.ToLowerInvariant()}:{code}:{version}";

    /// <summary>The Book a link shows, if any; and whether everything asked answered, so that "none" can be believed.</summary>
    private static async Task<(Shown? Shown, bool Reached)> ShownAsync(
        string bookId,
        string? from,
        IHttpClientFactory clients,
        ILoggerFactory logs,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(bookId, out var id))
        {
            return (null, true);
        }

        var log = logs.CreateLogger(typeof(PreviewEndpoints));
        var book = GetAsync<PreviewBook>(clients.CreateClient(CatalogClient), $"api/books/{id}", log, cancellationToken);
        var recommendation = from is { Length: > 0 and <= 64 }
            ? GetAsync<Recommendation>(clients.CreateClient(LibraryClient), $"api/recommendations/{Uri.EscapeDataString(from)}", log, cancellationToken)
            : Task.FromResult<(Recommendation?, bool)>((null, true));

        var (found, catalogAnswered) = await book;
        var (said, libraryAnswered) = await recommendation;

        if (found is null)
        {
            return (null, catalogAnswered);
        }

        // A code is believed only for the Book it was made for.
        return said?.BookId == found.Id
            ? (new Shown(found, from, said.Name), true)
            : (new Shown(found, null, null), libraryAnswered);
    }

    private sealed record Recommendation(Guid BookId, string? Name);

    /// <summary>What a service said: a value, or none because there is none (404), or none because it did not answer.</summary>
    private static async Task<(T? Value, bool Answered)> GetAsync<T>(HttpClient client, string path, ILogger log, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            using var response = await client.GetAsync(path, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return (await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web, cancellationToken), true);
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return (null, true);
            }

            log.LogWarning("A preview asked {Service} and was answered {Status}.", client.BaseAddress?.Host, (int)response.StatusCode);
            return (null, false);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException && !cancellationToken.IsCancellationRequested)
        {
            log.LogWarning(exception, "A preview could not ask {Service}.", client.BaseAddress?.Host);
            return (null, false);
        }
    }

    /// <summary>The picture, from the cache or drawn.</summary>
    private static async Task<Kept> CardAsync(Shown shown, IHttpClientFactory clients, IMemoryCache cache, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(shown.CardKey, out Kept? kept) && kept is not null)
        {
            return kept;
        }

        var cover = await CoverEndpoints.TryFetchAsync(clients, shown.Book.CoverUrl, cancellationToken);

        await Drawing.WaitAsync(cancellationToken);
        byte[] png;

        try
        {
            png = PreviewCard.DrawBook(new PreviewCard.BookContent(shown.Book.Title, shown.Byline, shown.RecommendedBy, cover?.Bytes));
        }
        finally
        {
            Drawing.Release();
        }

        var drawn = new Kept(png, Whole: cover is not null || shown.Book.CoverUrl is null);

        cache.Set(shown.CardKey, drawn, new MemoryCacheEntryOptions
        {
            Size = png.Length,
            AbsoluteExpirationRelativeToNow = drawn.Whole ? TimeSpan.FromDays(1) : TimeSpan.FromMinutes(5),
        });

        return drawn;
    }

    private static string BookPage(Shown shown, Uri page, Uri image)
    {
        var title = shown.RecommendedBy is { } name ? $"{name} recommends {shown.Book.Title}" : shown.Book.Title;
        var alt = $"The cover of {shown.Book.Title}{(shown.Byline is { } by ? $" by {by}" : "")}";

        return Page("book", title, Describe(shown), alt, page, image);
    }

    private static string WelcomePage(Uri page, Uri image) =>
        Page("website", "ReadingTracker", PreviewCard.Tagline, "ReadingTracker", page, image);

    private static string Page(string type, string title, string description, string alt, Uri page, Uri image) => $"""
        <!doctype html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <title>{Html.Encode(title)} · ReadingTracker</title>
        <meta name="description" content="{Html.Encode(description)}">
        <link rel="canonical" href="{Html.Encode(page.AbsoluteUri)}">
        <meta property="og:site_name" content="ReadingTracker">
        <meta property="og:type" content="{type}">
        <meta property="og:title" content="{Html.Encode(title)}">
        <meta property="og:description" content="{Html.Encode(description)}">
        <meta property="og:url" content="{Html.Encode(page.AbsoluteUri)}">
        <meta property="og:image" content="{Html.Encode(image.AbsoluteUri)}">
        <meta property="og:image:type" content="image/png">
        <meta property="og:image:width" content="{PreviewCard.Width}">
        <meta property="og:image:height" content="{PreviewCard.Height}">
        <meta property="og:image:alt" content="{Html.Encode(alt)}">
        <meta name="twitter:card" content="summary_large_image">
        <meta name="twitter:title" content="{Html.Encode(title)}">
        <meta name="twitter:description" content="{Html.Encode(description)}">
        <meta name="twitter:image" content="{Html.Encode(image.AbsoluteUri)}">
        </head>
        <body>
        <p><a href="{Html.Encode(page.AbsoluteUri)}">{Html.Encode(title)}</a></p>
        </body>
        </html>
        """;

    /// <summary>"By Mary Shelley. " and the start of what Catalog says of the book, to a sentence's length.</summary>
    private static string Describe(Shown shown)
    {
        var by = shown.Byline is { } byline ? $"By {byline}. " : "";
        var about = shown.Book.Description is { Length: > 0 } text ? string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : "";
        var room = Math.Max(0, MostDescription - by.Length);

        if (about.Length > room)
        {
            var cut = about[..room];
            var space = cut.LastIndexOf(' ');
            about = (space > room / 2 ? cut[..space] : cut).TrimEnd(',', ';', ':', '.', ' ') + "…";
        }

        return (by + about).Trim() is { Length: > 0 } said ? said : PreviewCard.Tagline;
    }
}
