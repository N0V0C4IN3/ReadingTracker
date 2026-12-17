using Microsoft.EntityFrameworkCore;
using ReadingTracker.Gateway.Devices;
using ReadingTracker.Gateway.Persistence;

namespace ReadingTracker.Gateway.Widget;

/// <summary>
/// The address a home screen widget asks, and where a Reader gets one (ADR-0018). Served by the
/// Gateway itself because it owns the table; the figures are Library's, asked for as the Reader the
/// token stands for and passed on untouched.
/// </summary>
public static class WidgetEndpoints
{
    public const string ClientName = "widget";

    /// <summary>The route value the token arrives in, which the pace is counted by too.</summary>
    public const string TokenRouteValue = "token";

    /// <summary>As long as an answer may be reused: short beside the half hour between a widget's visits.</summary>
    private const string CacheFor = "public, max-age=300";

    public static IServiceCollection AddWidget(this IServiceCollection services, Uri library)
    {
        services.AddHttpClient(ClientName, client =>
        {
            client.BaseAddress = library;
            client.Timeout = TimeSpan.FromSeconds(10);
        });

        return services;
    }

    /// <param name="publicOrigin">Where the world reaches this Gateway, which the caller's own Host header is not trusted to say.</param>
    public static void MapWidgetEndpoints(this IEndpointRouteBuilder endpoints, Uri publicOrigin)
    {
        MapToken(endpoints, publicOrigin);

        // Catch-all, so that no path under here falls through to the 401 an unknown one gets.
        endpoints.MapGet($"/api/widget/{{**{TokenRouteValue}}}", async (
            string? token,
            HttpContext http,
            GatewayDbContext db,
            IHttpClientFactory clients,
            ILoggerFactory loggers,
            CancellationToken cancellationToken) =>
        {
            // Until there is an answer worth keeping. A 404 kept by anything in between would
            // outlive the token being minted, and an error the outage.
            http.Response.Headers.CacheControl = "no-store";

            var hash = WidgetTokenSecret.IsShapedLike(token) ? WidgetTokenSecret.Hash(token!) : null;

            // Only read: no last-used stamp, unlike a DeviceToken.
            var widget = hash is null
                ? null
                : await db.WidgetTokens.AsNoTracking().SingleOrDefaultAsync(t => t.SecretHash == hash, cancellationToken);

            if (widget is null)
            {
                // Never minted, replaced, revoked or nonsense: all the same from here, and never a
                // 401, which would say there was something to be let in to.
                return Results.NotFound();
            }

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"api/library/widget?timeZone={Uri.EscapeDataString(widget.TimeZone)}");
            request.Headers.Add(GoogleIdentity.ReaderHeader, widget.ReaderId);

            try
            {
                using var response = await clients.CreateClient(ClientName).SendAsync(request, cancellationToken);
                response.EnsureSuccessStatusCode();
                var figures = await response.Content.ReadAsByteArrayAsync(cancellationToken);

                http.Response.Headers.CacheControl = CacheFor;
                return Results.Bytes(figures, "application/json");
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                loggers.CreateLogger(typeof(WidgetEndpoints)).LogWarning(exception, "Library could not give a widget its figures");
                return Results.StatusCode(StatusCodes.Status502BadGateway);
            }
        })
        .AllowAnonymous()
        .RequireRateLimiting(ReaderPace.WidgetPolicy)
        .WithName("GetWidget");
    }

    /// <summary>
    /// A Reader's own WidgetToken: whether they have one, a new one, none. In person only, as
    /// minting DeviceTokens is, so a lost device cannot hand out an address that outlives it.
    /// </summary>
    private static void MapToken(IEndpointRouteBuilder endpoints, Uri publicOrigin)
    {
        var mine = endpoints.MapGroup("/api/widget-token").RequireAuthorization(DeviceEndpoints.InPersonPolicy);

        mine.MapGet("/", async (HttpContext http, GatewayDbContext db, CancellationToken cancellationToken) =>
        {
            var reader = ReaderOf(http);
            var widget = await db.WidgetTokens.AsNoTracking().SingleOrDefaultAsync(t => t.ReaderId == reader, cancellationToken);

            return Results.Ok(new WidgetTokenResponse(widget?.CreatedAt, widget?.TimeZone));
        })
        .WithName("DescribeWidgetToken");

        mine.MapPost("/", async (
            MintRequest request,
            HttpContext http,
            GatewayDbContext db,
            TimeProvider clock,
            CancellationToken cancellationToken) =>
        {
            if (request.TimeZone is not { } timeZone
                || !TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone)
                || !zone.HasIanaId)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["timeZone"] = ["Give your timezone by its IANA name, such as Europe/Kyiv."],
                });
            }

            var secret = WidgetTokenSecret.Generate();
            var widget = WidgetToken.Mint(ReaderOf(http), WidgetTokenSecret.Hash(secret), timeZone, clock.GetUtcNow());

            if (!await ReplaceAsync(db, widget, cancellationToken))
            {
                db.WidgetTokens.Add(widget);

                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException)
                {
                    // Two first tokens at once, and the other got there: this one is the newer.
                    await ReplaceAsync(db, widget, cancellationToken);
                }
            }

            // The one and only time the secret leaves the Gateway, as with a DeviceToken.
            return Results.Ok(new MintedResponse(
                new Uri(publicOrigin, $"api/widget/{secret}").AbsoluteUri,
                widget.CreatedAt,
                widget.TimeZone));
        })
        .WithName("MintWidgetToken")
        .RequireRateLimiting(ReaderPace.MintPolicy);

        mine.MapDelete("/", async (HttpContext http, GatewayDbContext db, CancellationToken cancellationToken) =>
        {
            var reader = ReaderOf(http);
            await db.WidgetTokens.Where(t => t.ReaderId == reader).ExecuteDeleteAsync(cancellationToken);

            return Results.NoContent();
        })
        .WithName("RevokeWidgetToken");
    }

    /// <summary>Puts a new token where the Reader's old one was, which stops working. False when they had none.</summary>
    private static async Task<bool> ReplaceAsync(GatewayDbContext db, WidgetToken widget, CancellationToken cancellationToken) =>
        await db.WidgetTokens
            .Where(t => t.ReaderId == widget.ReaderId)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(t => t.SecretHash, widget.SecretHash)
                    .SetProperty(t => t.TimeZone, widget.TimeZone)
                    .SetProperty(t => t.CreatedAt, widget.CreatedAt),
                cancellationToken) > 0;

    private static string ReaderOf(HttpContext http) => http.User.FindFirst(GoogleIdentity.SubjectClaim)!.Value;

    private sealed record MintRequest(string? TimeZone);

    /// <param name="Url">The whole address to paste into the widget, shown once.</param>
    private sealed record MintedResponse(string Url, DateTimeOffset CreatedAt, string TimeZone);

    /// <summary>The Reader's token without its secret; both null when they have none.</summary>
    private sealed record WidgetTokenResponse(DateTimeOffset? CreatedAt, string? TimeZone);
}
