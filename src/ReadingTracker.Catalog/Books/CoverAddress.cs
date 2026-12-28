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
}
