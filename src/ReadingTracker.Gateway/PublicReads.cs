using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace ReadingTracker.Gateway;

/// <summary>
/// What anybody may read, signed in or not: what a Book's public page shows (ADR-0019), which is
/// one Book's details and its cover. Neither belongs to any Reader.
///
/// Open to a reader, and to a caller who presented no credential at all, which authentication
/// answers with no result (asked again here, from its cache: it records only a success). Not to one whose credential did not check out: that is still a 401, as
/// everywhere else, so a device whose token was revoked keeps being told so, and a token that is
/// wrong never passes for having sent none.
/// </summary>
public static class PublicReads
{
    /// <summary>Named in the route configuration, and on the cover endpoint.</summary>
    public const string Policy = "public";

    public static AuthorizationBuilder AddPublicReadsPolicy(this AuthorizationBuilder authorization) =>
        authorization.AddPolicy(Policy, policy => policy.RequireAssertion(async context =>
            GoogleIdentity.ReaderOf(context.User) is not null
            || (context.Resource is HttpContext http && (await http.AuthenticateAsync()).None)));
}
