using System.Security.Cryptography;
using DotNetEnv;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using ReadingTracker.Gateway;
using ReadingTracker.Gateway.Covers;
using ReadingTracker.Gateway.Devices;
using ReadingTracker.Gateway.Persistence;
using ReadingTracker.Gateway.Previews;
using ReadingTracker.Gateway.Widget;
using ReadingTracker.Shared;
using Yarp.ReverseProxy.Forwarder;
using Yarp.ReverseProxy.Transforms;

// Load .env before the builder reads environment variables, matching the other services so
// local development keeps its configuration in one gitignored place.
Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// Fail at startup with a clear message rather than proxying to nowhere on the first request.
// A Gateway silently pointed at the wrong address is worse than one that refuses to boot.
// Read from the configured clusters rather than a list in code, so adding a service stays a
// matter of configuration.
var clusters = builder.Configuration.GetSection("ReverseProxy:Clusters").GetChildren().ToList();

if (clusters.Count == 0)
{
    throw new InvalidOperationException(
        "No services are configured behind the gateway. Expected ReverseProxy:Clusters to be populated.");
}

foreach (var destination in clusters.SelectMany(cluster => cluster.GetSection("Destinations").GetChildren()))
{
    if (string.IsNullOrWhiteSpace(destination["Address"]))
    {
        // Derived from the key itself so the message cannot drift from what it is describing.
        var setting = $"{destination.Path}:Address".Replace(":", "__");

        throw new InvalidOperationException(
            $"No address is configured for '{destination.Path}'. Set {setting}.");
    }
}

// Without this the Gateway would accept tokens issued to any Google application at all, so a
// missing value is a security hole rather than an inconvenience. Refuse to start.
var googleClientId = builder.Configuration["Google:ClientId"]
    ?? throw new InvalidOperationException(
        "No Google client id is configured, so tokens could not be checked against this " +
        "application. Set Google__ClientId.");

// Locally the browser calls the Gateway across origins (5200 to 5100), so this is what lets the
// frontend work there. On the Pi the two share an origin (ADR-0016) and it is never consulted.
// Never a wildcard: that would let any site on the internet ride a signed-in reader's browser to
// make requests here. Named origins only, and a missing setting fails startup rather than
// silently accepting everything or nothing.
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>();

if (allowedOrigins is not { Length: > 0 })
{
    throw new InvalidOperationException(
        "No AllowedOrigins are configured, so no browser could call the gateway. Set AllowedOrigins__0.");
}

// A widget's address is handed to a Reader whole (ADR-0018), so the Gateway has to know where the
// world finds it. Not taken from the request, whose Host header is whatever the caller wrote.
if (!Uri.TryCreate(builder.Configuration["PublicOrigin"], UriKind.Absolute, out var publicOrigin)
    // "example.com:443" parses too, with the host for a scheme.
    || publicOrigin.Scheme is not ("https" or "http"))
{
    throw new InvalidOperationException(
        "No PublicOrigin is configured, so no widget could be told where to ask. Set PublicOrigin " +
        "to the address the gateway is reached at, such as https://readingtracker.example.");
}

// The Gateway holds state of its own for the first time — DeviceTokens (ADR-0014) — and so, like
// the services behind it, fails at startup with a clear message rather than deep inside Npgsql on
// the first device that calls.
var gatewayDbConnectionString = builder.Configuration.GetConnectionString("GatewayDb");

if (string.IsNullOrWhiteSpace(gatewayDbConnectionString))
{
    throw new InvalidOperationException(
        "Connection string 'GatewayDb' is not configured. Set ConnectionStrings__GatewayDb.");
}

builder.Services.AddDbContext<GatewayDbContext>(options =>
    options.UseNpgsql(
        gatewayDbConnectionString,
        npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", GatewayDbContext.Schema)));

builder.Services.TryAddSingleton(TimeProvider.System);

// A valid reader identity for local testing, without a real Google account. Both gates are
// required (ADR-0008): configuration alone cannot turn this on in a deployed environment, since
// nothing there runs the Development environment, and the Development environment alone does not
// turn it on either, since nothing defaults DevSignIn:Enabled to true.
var devSignInEnabled = builder.Environment.IsDevelopment()
    && builder.Configuration.GetValue<bool>("DevSignIn:Enabled");

// Held only in this process's memory, freshly generated every start: there is never a secret to
// commit, leak, or reuse across a restart.
var devSigningKey = devSignInEnabled
    ? new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32))
    : null;

// Behind the Pi's nginx (ADR-0016) every request arrives from that one container, so without
// this every signed-out visitor would share one allowance (ReaderPace). Only a proxy on the named
// network is believed: anyone else could write X-Forwarded-For themselves. Unset, as locally,
// the connection's own address is the visitor's.
var trustedProxyNetwork = builder.Configuration["ForwardedHeaders:TrustedNetwork"];

if (trustedProxyNetwork is not null)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(trustedProxyNetwork));
    });
}

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

// How fast any one reader may go. The defaults are for people; configuration can lower them
// for a test, or raise them if a real reader ever meets one.
builder.Services.AddReaderPace(
    builder.Configuration.GetSection(RateLimits.SectionName).Get<RateLimits>() ?? new RateLimits());

// Every request is authenticated under the selector, which reads the shape of the bearer token
// and hands it to the DeviceToken lookup or to Google's verification. The two never mix: a JWT is
// never looked up, and a DeviceToken is never parsed.
builder.Services.AddAuthentication(DeviceTokenAuthentication.SelectorScheme)
    .AddDeviceTokens()
    .AddJwtBearer(options =>
    {
        // Google publishes its signing keys; the handler fetches them through this authority and
        // caches them rather than asking per request, so a slow or rate-limiting Google does not
        // become a slow or failing application.
        options.Authority = GoogleIdentity.Issuer;

        // When a token arrives signed by a key that isn't cached, go and look again — this is
        // what carries the Gateway through Google's key rotations. The refetch is throttled
        // internally, which is what stops a stream of junk tokens becoming a stream of requests
        // to Google.
        options.RefreshOnIssuerKeyNotFound = true;

        // Keep Google's own claim names rather than translating them into the older SOAP-era
        // URIs, so "sub" in the token is "sub" in the code.
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,

            // Google issues tokens under both spellings and treats them as equivalent. The
            // ASP.NET Core JwtBearer handler concatenates whatever issuers/keys Authority
            // discovers onto these at validation time, so adding DevSignIn's issuer and key here
            // (only when enabled — see ADR-0008) never replaces or weakens Google's own.
            ValidIssuers = devSignInEnabled
                ? [GoogleIdentity.Issuer, "accounts.google.com", DevSignIn.Issuer]
                : [GoogleIdentity.Issuer, "accounts.google.com"],
            IssuerSigningKeys = devSigningKey is null ? null : [devSigningKey],

            // The signature only proves Google (or, when enabled, DevSignIn) minted it. Without
            // this, a token issued to any other Google application in the world would be
            // accepted here.
            ValidateAudience = true,
            ValidAudience = googleClientId,

            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        // A token with no subject names no reader, and the Gateway must not be the thing that
        // invents one.
        .RequireClaim(GoogleIdentity.SubjectClaim)
        .Build())
    .AddInPersonPolicy()
    .AddPublicReadsPolicy();

builder.Services.AddCoverFetching();

// The one thing the Gateway asks Library for itself rather than forwarding: the widget's request
// carries no reader for the proxy to pass on.
builder.Services.AddWidget(new Uri(
    builder.Configuration["ReverseProxy:Clusters:library:Destinations:primary:Address"]
        ?? throw new InvalidOperationException(
            "No address is configured for Library. Set ReverseProxy__Clusters__library__Destinations__primary__Address.")));

// What a messenger is shown of a shared book's link (ADR-0021): Catalog asked for the Book,
// Library for who recommends it, as nobody.
builder.Services.AddPreviews(
    new Uri(builder.Configuration["ReverseProxy:Clusters:catalog:Destinations:primary:Address"]
        ?? throw new InvalidOperationException(
            "No address is configured for Catalog. Set ReverseProxy__Clusters__catalog__Destinations__primary__Address.")),
    new Uri(builder.Configuration["ReverseProxy:Clusters:library:Destinations:primary:Address"]!));

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddTransforms(context => context.AddRequestTransform(transform =>
    {
        // Unconditionally, before anything else: whatever the caller claimed about who they are
        // is discarded. ADR-0007 makes this the Gateway's job, and it is the whole difference
        // between a trusted-gateway topology and an open one.
        transform.ProxyRequest.Headers.Remove(GoogleIdentity.ReaderHeader);

        // The token was for us to check, not for the services behind us to hold.
        transform.ProxyRequest.Headers.Authorization = null;

        if (GoogleIdentity.ReaderOf(transform.HttpContext.User) is { } reader)
        {
            transform.ProxyRequest.Headers.Add(GoogleIdentity.ReaderHeader, reader);
        }

        return ValueTask.CompletedTask;
    }));

builder.Services.AddHealthChecks()
    .AddDbContextCheck<GatewayDbContext>("gateway-db");

var app = builder.Build();

// The Gateway owns its schema (ADR-0004), so it brings it up to date on boot, taking a lock so
// concurrent replicas serialise rather than race (ADR-0006).
await GatewaySchema.MigrateAsync(app.Services);

// Answers without a token: the platform has to be able to tell whether the Gateway is up
// without holding a Google account.
app.MapVersionedHealthChecks().AllowAnonymous();

if (devSignInEnabled)
{
    app.Logger.LogWarning(
        "DevSignIn is enabled: this Gateway will mint reader identities for anyone who asks, " +
        "with no Google account required. Development-only, never for a deployed environment.");

    app.MapDevSignIn(devSigningKey!, googleClientId);
}

if (trustedProxyNetwork is not null)
{
    app.UseForwardedHeaders();
}

app.UseCors();
app.UseAuthentication();
// After authentication, so a reader is counted as themselves; before authorization, so a caller
// with no reader is counted by address before being turned away.
app.UseRateLimiter();
app.UseAuthorization();

// Served here, not proxied: the table these read and write is the Gateway's own.
app.MapDeviceEndpoints();

// Served here too: a cover fetched on the browser's behalf, for the book page's colours, or on
// a linked device's, for the plugin's list of books to link to.
app.MapCoverEndpoints();

// And here: the figures a Reader's home screen widget asks for, with its token in the address.
app.MapWidgetEndpoints(publicOrigin);

// And here: a shared book's link as a messenger previews it, for the fetchers nginx sends here.
app.MapPreviewEndpoints(publicOrigin);

app.MapReverseProxy(proxy =>
    proxy.Use(async (context, next) =>
    {
        await next();

        // "The service is down" and "the service said no" are different facts. Both arrive as a
        // 502, so say which one it was in the body — otherwise a downstream that itself answers
        // 502 is indistinguishable from one that could not be reached at all.
        if (context.Features.Get<IForwarderErrorFeature>() is { } failure && !context.Response.HasStarted)
        {
            var service = context.GetReverseProxyFeature().Route.Config.ClusterId ?? "a service";

            await Results.Problem(
                title: "A service behind the gateway could not be reached",
                detail: $"The gateway could not reach {service} ({failure.Error}). This is the gateway " +
                        "reporting a failure to deliver the request, not an answer from the service itself.",
                statusCode: StatusCodes.Status502BadGateway)
                .ExecuteAsync(context);
        }
    }));

app.Run();

// Exposed so the integration tests can boot the real application through WebApplicationFactory.
public partial class Program;
