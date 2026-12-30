using System.Globalization;
using System.Threading.RateLimiting;
using ReadingTracker.Gateway.Widget;

namespace ReadingTracker.Gateway;

/// <summary>
/// How fast any one caller may go. Nothing behind the Gateway can tell a reader from a loop:
/// a signed-in reader — anyone with a Google account — could search until the Books quota was
/// gone for everyone, or add Books by hand until the shared Catalog was full of them. Each pace
/// is set for a person and would take a script to reach (ADR-0013).
/// </summary>
public sealed class RateLimits
{
    /// <summary>The configuration section; a test lowers these, a deployment could raise them.</summary>
    public const string SectionName = "RateLimits";

    /// <summary>Each search reaches out to two providers and spends shared quota.</summary>
    public int SearchesPerMinute { get; set; } = 10;

    /// <summary>Each Book added by hand is a row in the shared Catalog, for everyone, for good.</summary>
    public int BooksByHandPerMinute { get; set; } = 5;

    /// <summary>
    /// Each DeviceToken minted is a permanent credential (ADR-0014); a session minting them by the
    /// hundred is not a person setting up an e-reader.
    /// </summary>
    public int DeviceTokensPerMinute { get; set; } = 5;

    /// <summary>Everything else a reader does, together — a ceiling nobody reaches by hand.</summary>
    public int RequestsPerMinute { get; set; } = 300;

    /// <summary>
    /// Callers with no verified reader, counted by address. They get a 401, a widget's figures, or
    /// what a Book's public page reads (ADR-0019): a Book's details and a cover, both shared by this
    /// one allowance. It bounds how much token checking a stream of junk can cost, and what a
    /// visitor can draw from Catalog and the cover hosts, and nothing a signed-in reader does.
    /// </summary>
    public int AnonymousRequestsPerMinute { get; set; } = 60;

    /// <summary>
    /// Each WidgetToken's, by the hour: a widget asks about twice in one (ADR-0018), and an address
    /// that has got out should not be worth much to a loop.
    /// </summary>
    public int WidgetRequestsPerHour { get; set; } = 60;
}

/// <summary>
/// The rate limiter, set up so that each reader is counted as themselves and a caller with no
/// reader is counted by address. <see cref="RateLimits"/> says how much; this says of what.
/// </summary>
public static class ReaderPace
{
    /// <summary>Named in the route configuration, so the routes say which pace applies to them.</summary>
    public const string SearchPolicy = "search";

    /// <summary>The pace for adding a Book by hand — see <see cref="SearchPolicy"/>.</summary>
    public const string ByHandPolicy = "by-hand";

    /// <summary>The pace for minting DeviceTokens, applied by the endpoint itself since it is not proxied.</summary>
    public const string MintPolicy = "mint";

    /// <summary>The pace for a widget's address, counted by the token in it.</summary>
    public const string WidgetPolicy = "widget";

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    /// <summary>Registers the limiter; <c>UseRateLimiter</c> in the pipeline is what applies it.</summary>
    public static IServiceCollection AddReaderPace(this IServiceCollection services, RateLimits limits) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Told when to come back rather than left to guess. The limiter knows to the second.
            options.OnRejected = (rejection, _) =>
            {
                var wait = rejection.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? retryAfter
                    : Window;

                rejection.HttpContext.Response.Headers.RetryAfter =
                    Math.Ceiling(wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);

                return ValueTask.CompletedTask;
            };

            // Every request, by whoever is making it. A reader is counted as themselves, whatever
            // address they come from; a caller with no reader is counted by address, so a stream
            // of junk tokens from one place never draws on any reader's allowance.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                ReaderOf(http) is { } reader
                    ? ForReader(reader, limits.RequestsPerMinute)
                    : Partition("address:" + AddressOf(http), limits.AnonymousRequestsPerMinute));

            options.AddPolicy(SearchPolicy, http => PerReader(http, limits.SearchesPerMinute));
            options.AddPolicy(ByHandPolicy, http => PerReader(http, limits.BooksByHandPerMinute));
            options.AddPolicy(MintPolicy, http => PerReader(http, limits.DeviceTokensPerMinute));
            options.AddPolicy(WidgetPolicy, http => PerWidget(http, limits.WidgetRequestsPerHour));
        });

    /// <summary>
    /// A pace for one kind of request, per reader. A caller with no reader is not counted here:
    /// they are about to be turned away with a 401, and the global limiter has already counted
    /// them by address.
    /// </summary>
    private static RateLimitPartition<string> PerReader(HttpContext http, int perMinute) =>
        ReaderOf(http) is { } reader
            ? ForReader(reader, perMinute)
            : RateLimitPartition.GetNoLimiter("anonymous");

    /// <summary>
    /// Counted by whatever token was presented, before anyone has looked whether it is real: if
    /// only real ones ran out, running out would say which are. By its hash, so that a limiter
    /// holds no secrets.
    /// </summary>
    private static RateLimitPartition<string> PerWidget(HttpContext http, int perHour) =>
        Partition(
            "widget:" + WidgetTokenSecret.Hash(http.GetRouteValue(WidgetEndpoints.TokenRouteValue) as string ?? ""),
            perHour,
            TimeSpan.FromHours(1));

    private static RateLimitPartition<string> ForReader(string reader, int perMinute) =>
        Partition("reader:" + reader, perMinute);

    private static RateLimitPartition<string> Partition(string key, int perMinute) =>
        Partition(key, perMinute, Window);

    private static RateLimitPartition<string> Partition(string key, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = window,
            // Refused now rather than held: a reader is better told to wait than left waiting.
            QueueLimit = 0,
        });

    private static string? ReaderOf(HttpContext http) => GoogleIdentity.ReaderOf(http.User);

    private static string AddressOf(HttpContext http) =>
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
