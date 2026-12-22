namespace ReadingTracker.Library.Catalog;

/// <summary>
/// A Book as Catalog describes it. Library holds no copy of this: it is fetched when needed,
/// so it can never drift from what Catalog says.
/// </summary>
public sealed record CatalogBook(
    Guid Id,
    string Title,
    IReadOnlyList<string> Authors,
    string? Isbn,
    string? CoverUrl,
    int? TotalPages,
    string? ProviderUrl);

/// <summary>
/// Library's window onto Catalog. Per ADR-0004 this goes over HTTP; Library never reads
/// Catalog's schema.
/// </summary>
public sealed class CatalogClient(HttpClient httpClient, ILogger<CatalogClient> logger)
{
    /// <summary>
    /// Returns null when Catalog has no such Book. Throws when Catalog cannot be reached,
    /// because a caller checking whether a Book exists must not read "unreachable" as "no".
    ///
    /// Asked as a list of one: Catalog answers that from what it has stored, where its page for a
    /// single Book may wait for a provider to describe it, which nobody here needs.
    /// </summary>
    public async Task<CatalogBook?> FindBookAsync(Guid bookId, CancellationToken cancellationToken) =>
        (await FindChunkAsync([bookId], cancellationToken)).SingleOrDefault();

    /// <summary>
    /// Half of what Catalog answers in one request. The ids go in the address, and 200 of them are
    /// longer than the 8 KB a server reads of one: it refuses the request before Catalog sees it.
    /// </summary>
    private const int BooksPerLookup = 100;

    /// <summary>
    /// Looks up many Books, in as few requests as Catalog allows: one for a shelf of up to
    /// <see cref="BooksPerLookup"/>, side by side for a larger one. Best-effort by design: if
    /// Catalog cannot be reached the result is empty rather than an exception, so a reader still
    /// gets their shelf with the book details missing. Losing covers is a degraded shelf; losing
    /// the shelf is a broken application.
    /// </summary>
    public Task<IReadOnlyDictionary<Guid, CatalogBook>> TryFindBooksAsync(
        IReadOnlyCollection<Guid> bookIds,
        CancellationToken cancellationToken) =>
        InChunksAsync(bookIds, chunk => TryFindChunkAsync(chunk, cancellationToken));

    /// <summary>
    /// The same lookup for a caller that must not mistake "unreachable" for "nothing known":
    /// throws when Catalog cannot be reached. A Book Catalog does not have is still simply absent.
    /// </summary>
    public Task<IReadOnlyDictionary<Guid, CatalogBook>> FindBooksAsync(
        IReadOnlyCollection<Guid> bookIds,
        CancellationToken cancellationToken) =>
        InChunksAsync(bookIds, chunk => FindChunkAsync(chunk, cancellationToken));

    private static async Task<IReadOnlyDictionary<Guid, CatalogBook>> InChunksAsync(
        IReadOnlyCollection<Guid> bookIds,
        Func<Guid[], Task<IReadOnlyList<CatalogBook>>> find)
    {
        var lookups = await Task.WhenAll(bookIds.Chunk(BooksPerLookup).Select(find));

        return lookups.SelectMany(books => books).ToDictionary(book => book.Id);
    }

    private async Task<IReadOnlyList<CatalogBook>> FindChunkAsync(Guid[] bookIds, CancellationToken cancellationToken)
    {
        var query = string.Join("&", bookIds.Select(id => $"ids={id}"));
        return await httpClient
            .GetFromJsonAsync<IReadOnlyList<CatalogBook>>($"api/books?{query}", cancellationToken) ?? [];
    }

    private async Task<IReadOnlyList<CatalogBook>> TryFindChunkAsync(Guid[] bookIds, CancellationToken cancellationToken)
    {
        try
        {
            return await FindChunkAsync(bookIds, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Could not reach Catalog for book details; returning entries without them");
            return [];
        }
    }
}

public sealed class CatalogOptions
{
    public const string SectionName = "Catalog";

    public Uri BaseAddress { get; set; } = new("http://localhost:5103/");
}
