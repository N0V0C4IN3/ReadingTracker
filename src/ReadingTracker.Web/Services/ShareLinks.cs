namespace ReadingTracker.Web.Services;

/// <summary>
/// The address a shared book is sent as: its public page (ADR-0019), carrying the code of the
/// recommendation that names who sent it (ADR-0020). Only the code: the name stays with Library,
/// so editing the address cannot make it say someone else recommends the book.
/// </summary>
public static class ShareLinks
{
    /// <summary>The query parameter the code travels in.</summary>
    public const string Parameter = "from";

    /// <param name="baseUri">The app's own address, as NavigationManager.BaseUri gives it.</param>
    public static string For(string baseUri, Guid bookId, string code) =>
        $"{baseUri.TrimEnd('/')}/books/{bookId}?{Parameter}={Uri.EscapeDataString(code)}";
}
