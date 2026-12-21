using Microsoft.AspNetCore.Authorization;

namespace ReadingTracker.Gateway;

/// <summary>
/// What anybody may read, signed in or not: what a Book's public page shows (ADR-0019), which is
/// one Book's details and its cover. Neither belongs to any Reader.
///
/// Open to a caller who sends no token at all, and to a reader, but not to one whose token is
/// wrong: that is still a 401, as everywhere else. A device whose token was revoked keeps being
/// told so, and a token that does not check out never passes for having sent none.
/// </summary>
public static class PublicReads
{
    /// <summary>Named in the route configuration, and on the cover endpoint.</summary>
    public const string Policy = "public";

    public static AuthorizationBuilder AddPublicReadsPolicy(this AuthorizationBuilder authorization) =>
        authorization.AddPolicy(Policy, policy => policy.RequireAssertion(context =>
            context.User.HasClaim(claim => claim.Type == GoogleIdentity.SubjectClaim)
            || context.Resource is HttpContext { Request.Headers.Authorization.Count: 0 }));
}
