using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ReadingTracker.Shared;

/// <summary>
/// /health, saying which build answered as well as how it is: {"status":"Healthy","version":"1.2.0+2a90984"}.
/// </summary>
/// <remarks>
/// One file, linked into each service rather than a project of its own: three services need these
/// few lines and nothing else in common. The version is the service's own, stamped in at build time
/// by tools/version.sh (docs/releasing.md), so on the pi `curl …/health` says what is deployed.
/// The status code is the health checks' own, as before, and is all the watchers read.
/// </remarks>
public static class VersionedHealth
{
    // This build's version: the service assembly's, since this file is compiled into it. The SDK
    // always writes the attribute.
    private static readonly string Version =
        typeof(VersionedHealth).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion;

    public static IEndpointConventionBuilder MapVersionedHealthChecks(this IEndpointRouteBuilder app) =>
        app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = Write });

    private static Task Write(HttpContext context, HealthReport report) =>
        context.Response.WriteAsJsonAsync(new { status = report.Status.ToString(), version = Version });
}
