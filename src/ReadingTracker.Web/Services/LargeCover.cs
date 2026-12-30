namespace ReadingTracker.Web.Services;

/// <summary>
/// A cover for where it is drawn larger than on the shelf. What Google Books gives a Book as its
/// cover is a thumbnail 128 pixels wide; the same address serves it larger when asked by width.
/// </summary>
/// <remarks>
/// Asked by <c>fife</c>, not by a larger <c>zoom</c>: for a book Google holds no large scan of,
/// <c>zoom</c> answers with a picture saying "image not available", and for some with a page from
/// inside, where <c>fife</c> answers with the cover as large as it has it (300 pixels or more).
/// </remarks>
public static class LargeCover
{
    /// <summary>
    /// The same cover <paramref name="width"/> pixels wide, or as near as there is. Null when the
    /// address given is already the largest: Open Library's are, and one a reader typed in is
    /// whatever it is.
    /// </summary>
    public static string? Of(string? cover, int width)
    {
        if (!Uri.TryCreate(cover, UriKind.Absolute, out var address)
            || !address.Host.Equals("books.google.com", StringComparison.OrdinalIgnoreCase)
            || address.AbsolutePath != "/books/content"
            || address.Query.Contains("fife=", StringComparison.Ordinal))
        {
            return null;
        }

        // The curl is a turned-up corner drawn over the thumbnail.
        var plain = cover!.Split('#')[0].Replace("&edge=curl", "", StringComparison.Ordinal);

        return $"{plain}&fife=w{width}";
    }
}
