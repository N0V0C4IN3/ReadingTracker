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
    /// The address to keep for a cover typed in by hand, or null when it is not one on a host the
    /// providers' own covers come from. Every reader shown the Book has their browser load it, so any
    /// other address would tell whoever runs it who they are. That goes for one that sends the browser on,
    /// too: Google's way of doing that is not under <c>/books/</c>, and Open Library's is in the query,
    /// which no cover of its own needs.
    ///
    /// The address as it was read here, not as it was typed: a browser drops a tab or a line break
    /// inside one, and so could have gone somewhere other than what was checked.
    ///
    /// The same hosts are the Gateway's CoverEndpoints' and the site's <c>img-src</c> (deploy/pi/web/csp.py).
    /// </summary>
    public static string? TypedIn(string? cover) =>
        Uri.TryCreate(cover?.Trim(), UriKind.Absolute, out var address)
        && address.Scheme == Uri.UriSchemeHttps
        && address.IsDefaultPort
        && address.UserInfo.Length == 0
            ? address.Host switch
            {
                "books.google.com" when address.AbsolutePath.StartsWith("/books/", StringComparison.Ordinal) => address.AbsoluteUri,
                "covers.openlibrary.org" => address.GetLeftPart(UriPartial.Path),
                _ => null,
            }
            : null;
}
