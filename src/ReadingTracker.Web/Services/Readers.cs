using System.Security.Claims;

namespace ReadingTracker.Web.Services;

/// <summary>Who a sign-in is, as the Gateway knows them (GoogleIdentity.ReaderOf on its side).</summary>
public static class Readers
{
    /// <summary>The reader's id: the token's subject, else the identity's name; null when nobody is signed in.</summary>
    public static string? IdOf(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated is true
            ? user.FindFirst("sub")?.Value ?? user.Identity.Name ?? ""
            : null;
}
