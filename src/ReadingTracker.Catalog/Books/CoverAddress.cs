namespace ReadingTracker.Catalog.Books;

/// <summary>
/// A cover as the book has it. Every address Google Books hands out says <c>edge=curl</c>, which draws a
/// turned-up corner over the foot of the picture; without it the same address serves the same picture,
/// at the same size, with no corner.
///
/// Taken off here because everything that shows a cover (the app, a link's preview, a widget, the
/// KOReader plugin) has its address from Catalog. A plain address comes out as it went in, so one
/// already stored is put through on its way out as well: see BookEndpoints.
/// </summary>
public static class CoverAddress
{
    public static string? Plain(string? cover) =>
        Uri.TryCreate(cover, UriKind.Absolute, out var address)
        && address.Host.Equals("books.google.com", StringComparison.OrdinalIgnoreCase)
            ? cover!.Replace("&edge=curl", "", StringComparison.Ordinal)
            : cover;

    /// <summary>
    /// Whether a cover typed in by hand may be kept: only one from where the providers' own come from.
    /// Every reader shown the Book has their browser load it, so any other address would tell whoever
    /// runs it who they are. Neither host's way of sending a browser on to an address it is given
    /// is let through either: Google's is not under <c>/books/</c>, and Open Library's is in the query.
    /// Kept in step with the cover endpoint's hosts (the Gateway's CoverEndpoints) and the site's
    /// <c>img-src</c> (deploy/pi/web/csp.py).
    /// </summary>
    public static bool IsFromACoverHost(Uri cover) =>
        cover.Scheme == Uri.UriSchemeHttps
        && cover.IsDefaultPort
        && cover.UserInfo.Length == 0
        && cover.Host switch
        {
            "books.google.com" => cover.AbsolutePath.StartsWith("/books/", StringComparison.Ordinal),
            "covers.openlibrary.org" => cover.Query.Length == 0,
            _ => false,
        };
}
