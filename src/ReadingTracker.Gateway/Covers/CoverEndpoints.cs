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
/// the rest is so narrow: only the hosts covers come from, only images, only so large. This is
/// not a general proxy and must not become one. Cached by the browser for a day, so a page
/// revisited does not fetch the jacket again.
/// </summary>
public static class CoverEndpoints
{
    public const string ClientName = "covers";

    private static readonly HashSet<string> Hosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "books.google.com",
        "covers.openlibrary.org",
    };

    /// <summary>A cover is a thumbnail. Anything past this is not one, whatever it claims to be.</summary>
    private const int MaxBytes = 2_000_000;

    public static IServiceCollection AddCoverFetching(this IServiceCollection services)
    {
        services.AddHttpClient(ClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ReadingTracker/1.0");
        });

        return services;
    }

    public static IEndpointConventionBuilder MapCoverEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/covers", async (
            string url,
            IHttpClientFactory clients,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            if (!IsFromACoverHost(url, out var cover))
            {
                return Results.BadRequest("Not a cover host.");
            }

            if (await FetchAsync(clients, cover, cancellationToken) is not { } fetched)
            {
                return Results.StatusCode(StatusCodes.Status502BadGateway);
            }

            http.Response.Headers.CacheControl = "private, max-age=86400";

            return Results.Bytes(fetched.Bytes, fetched.MediaType);
        })
        .WithName("GetCover")
        .RequireAuthorization(PublicReads.Policy);

    /// <summary>Whether <paramref name="url"/> is on one of the hosts covers come from, and nowhere else.</summary>
    public static bool IsFromACoverHost(string? url, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Uri? cover) =>
        Uri.TryCreate(url, UriKind.Absolute, out cover)
        && cover.Scheme is "https" or "http"
        && Hosts.Contains(cover.Host);

    /// <summary>
    /// A cover's bytes, held to what a cover is: an image, from a cover host, no larger than a
    /// thumbnail. Null for anything else, or when the host does not answer.
    /// </summary>
    public static async Task<(byte[] Bytes, string MediaType)?> FetchAsync(
        IHttpClientFactory clients,
        Uri cover,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;

        try
        {
            response = await clients.CreateClient(ClientName)
                .GetAsync(cover, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return null;
        }

        using (response)
        {
            var mediaType = response.Content.Headers.ContentType?.MediaType;

            if (!response.IsSuccessStatusCode
                || mediaType is null
                || !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                || response.Content.Headers.ContentLength > MaxBytes)
            {
                return null;
            }

            // Read up to the cap and one byte more, so a cover that sent no length and is
            // larger than any cover is caught rather than streamed.
            var buffer = new byte[MaxBytes + 1];
            var read = 0;

            await using (var stream = await response.Content.ReadAsStreamAsync(cancellationToken))
            {
                int chunk;

                while (read < buffer.Length
                    && (chunk = await stream.ReadAsync(buffer.AsMemory(read), cancellationToken)) > 0)
                {
                    read += chunk;
                }
            }

            return read > MaxBytes ? null : (buffer[..read], mediaType);
        }
    }
}
