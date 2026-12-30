using System.Text.RegularExpressions;

namespace ReadingTracker.Gateway.Covers;

/// <summary>
/// Fetches a book's cover on the browser's behalf, so the book page can read its colours, and
/// on a linked device's behalf, so the KOReader plugin can show which book is which.
///
/// The page tints itself from the jacket — the mesh behind it, the accent on it — and to do that
/// the browser has to draw the cover on a canvas and look at the pixels. Google Books serves
/// covers without CORS headers, and a canvas that has drawn a cross-origin image without them
/// is tainted: it will show the picture and refuse to say what colours are in it. Fetched from
/// here, on this origin, the same bytes can be read.
///
/// The device fetches here rather than from the cover hosts themselves: this is the one origin
/// the plugin already talks to, and what a cover host answers is held to the same checks before
/// a Kindle tries to draw it.
///
/// A Book's public page (ADR-0019) shows its jacket from here, and wears its colours, so anybody
/// may ask, signed in or not (PublicReads): a reader (in person or through a DeviceToken,
/// ADR-0014) against their own pace, anyone else against their address's (ADR-0013). That is why
/// the rest is so narrow: only the hosts covers come from, and where Open Library keeps its own,
/// only pictures that are nothing but a picture, only so large, and told to the browser as no more
/// than that. This is not a general proxy and must not become one. Cached by the browser for a day, so a page
/// revisited does not fetch the jacket again.
/// </summary>
public static partial class CoverEndpoints
{
    public const string ClientName = "covers";

    /// <summary>
    /// Where covers come from. The same hosts are in Catalog's CoverAddress, for one typed in by hand,
    /// and in the site's <c>img-src</c> (deploy/pi/web/csp.py).
    /// </summary>
    public static readonly IReadOnlySet<string> Hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "books.google.com",
        "covers.openlibrary.org",
    };

    /// <summary>
    /// Where Open Library keeps its covers: it answers every one with an address on the Internet
    /// Archive, which answers with the one of its machines that has it. Followed to, never asked
    /// for, and only into Open Library's own collections: the Archive holds a copy of nearly
    /// anything, and Open Library will send a request on to whatever address it is given
    /// (its <c>default</c>).
    /// </summary>
    [GeneratedRegex(@"^https?://(archive\.org/download|[a-z0-9]+\.(us|ca)\.archive\.org/(view_archive\.php\?archive=/)?[0-9]+/items)/(olcovers[0-9]+|[sml]_covers_[0-9]+)/", RegexOptions.IgnoreCase)]
    private static partial Regex OpenLibrarysOwnCovers();

    /// <summary>How many times one cover may be sent on. Open Library's are, twice.</summary>
    private const int MostHops = 5;

    /// <summary>
    /// What a cover may be: pictures and nothing more. Not any image/*, since an SVG can carry a
    /// script, and this is the app's own origin.
    /// </summary>
    private static readonly HashSet<string> Pictures = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/gif",
        "image/webp",
        "image/avif",
    };

    /// <summary>A cover is a thumbnail. Anything past this is not one, whatever it claims to be.</summary>
    private const int MaxBytes = 2_000_000;

    public static IServiceCollection AddCoverFetching(this IServiceCollection services)
    {
        services.AddHttpClient(ClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ReadingTracker/1.0");
        })
        // Where a host sends a request on to is checked first (SendAsync), so not followed here.
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });

        return services;
    }

    public static IEndpointConventionBuilder MapCoverEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/covers", async (
            string url,
            IHttpClientFactory clients,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            if (!IsFromACoverHost(url, out _))
            {
                return Results.BadRequest("Not a cover host.");
            }

            if (await TryFetchAsync(clients, url, cancellationToken) is not { } cover)
            {
                return Results.StatusCode(StatusCodes.Status502BadGateway);
            }

            http.Response.Headers.CacheControl = "private, max-age=86400";
            // Opened by itself, it is the picture it says it is, and can run nothing.
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";

            return Results.Bytes(cover.Bytes, cover.MediaType);
        })
        .WithName("GetCover")
        .RequireAuthorization(PublicReads.Policy);

    /// <summary>A cover's bytes, as its host sent them, and what kind of image they are.</summary>
    public sealed record Cover(ReadOnlyMemory<byte> Bytes, string MediaType);

    /// <summary>
    /// A cover, held to what a cover is: from a cover host, a picture, no larger than a thumbnail,
    /// and come within the client's time. Null for anything else, or when the host does not
    /// answer, stops answering, or answers too slowly. Throws only when the caller gave up.
    /// </summary>
    public static async Task<Cover?> TryFetchAsync(IHttpClientFactory clients, string? url, CancellationToken cancellationToken)
    {
        if (!IsFromACoverHost(url, out var address))
        {
            return null;
        }

        var client = clients.CreateClient(ClientName);

        // The client's timeout covers only the headers when the body is streamed: this covers the body too.
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        patience.CancelAfter(client.Timeout);

        try
        {
            using var response = await SendAsync(client, address, patience.Token);
            var mediaType = response?.Content.Headers.ContentType?.MediaType;

            if (response is not { IsSuccessStatusCode: true }
                || mediaType is null
                || !Pictures.Contains(mediaType)
                || response.Content.Headers.ContentLength > MaxBytes)
            {
                return null;
            }

            // Read up to the cap and one byte more, so a cover that sent no length and is
            // larger than any cover is caught rather than streamed.
            var buffer = new byte[MaxBytes + 1];
            var read = 0;

            await using (var stream = await response.Content.ReadAsStreamAsync(patience.Token))
            {
                int chunk;

                while (read < buffer.Length
                    && (chunk = await stream.ReadAsync(buffer.AsMemory(read), patience.Token)) > 0)
                {
                    read += chunk;
                }
            }

            return read > MaxBytes ? null : new Cover(buffer.AsMemory(0, read), mediaType);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>
    /// The answer to <paramref name="address"/>, followed to wherever its host sends it on to. Null
    /// when that is not a place covers are kept, or is no longer https, or it is sent on without end.
    /// </summary>
    private static async Task<HttpResponseMessage?> SendAsync(HttpClient client, Uri address, CancellationToken cancellationToken)
    {
        for (var hop = 0; hop <= MostHops; hop++)
        {
            var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308))
            {
                return response;
            }

            var location = response.Headers.Location;
            response.Dispose();

            if (!Uri.TryCreate(address, location, out var next)
                || !IsWhereCoversAreKept(next)
                || (address.Scheme == Uri.UriSchemeHttps && next.Scheme != Uri.UriSchemeHttps))
            {
                return null;
            }

            address = next;
        }

        return null;
    }

    /// <summary>Whether a cover host may send a request on to <paramref name="address"/>.</summary>
    private static bool IsWhereCoversAreKept(Uri address) =>
        address.Scheme is "https" or "http"
        && address.IsDefaultPort
        && (Hosts.Contains(address.Host) || OpenLibrarysOwnCovers().IsMatch(address.AbsoluteUri));

    /// <summary>Whether <paramref name="url"/> is on one of the hosts covers come from, and nowhere else.</summary>
    private static bool IsFromACoverHost(string? url, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Uri? cover) =>
        Uri.TryCreate(url, UriKind.Absolute, out cover)
        && (cover.Scheme is "https" or "http")
        && Hosts.Contains(cover.Host);
}
