using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReadingTracker.Catalog.Persistence;

namespace ReadingTracker.Catalog.Books;

/// <summary>
/// Catalog's view of what books exist. Answers searches from what has already been cached
/// where it can, and falls back to external providers otherwise — persisting what they
/// return so every later lookup has a stable BookId to point at.
/// </summary>
public sealed class BookCatalog(
    CatalogDbContext database,
    BookProviderChain providers,
    TimeProvider clock)
{
    /// <summary>
    /// How often a page of new books is saved before settling for the ones already stored. A save
    /// that met another usually goes through the second time; the rest is for a crowd of them.
    /// </summary>
    private const int SaveAttempts = 5;

    public async Task<CatalogSearch> SearchByIsbnAsync(string isbn, CancellationToken cancellationToken)
    {
        var alreadyCached = await database.Books
            .Where(book => book.Isbn == isbn)
            .ToListAsync(cancellationToken);

        if (alreadyCached.Count > 0)
        {
            // Already known, so a provider outage is irrelevant here.
            return CatalogSearch.Completed(alreadyCached);
        }

        var search = await providers.SearchByIsbnAsync(isbn, cancellationToken);

        return search.Status is SearchStatus.ProvidersUnavailable
            ? CatalogSearch.Unavailable
            : CatalogSearch.Completed(await StoreAsync(search.Results, cancellationToken));
    }

    /// <summary>
    /// Unlike an ISBN, a title/author query is fuzzy: there is no reliable way to tell that
    /// the cache already holds everything it would match, so providers are always asked for
    /// the <paramref name="window"/> wanted. What they return is still cached.
    /// </summary>
    public async Task<CatalogSearch> SearchByTitleAndAuthorAsync(
        string? title,
        string? author,
        SearchWindow window,
        CancellationToken cancellationToken)
    {
        var search = await providers.SearchByTitleAndAuthorAsync(title, author, window, cancellationToken);

        return search.Status is SearchStatus.ProvidersUnavailable
            ? CatalogSearch.Unavailable
            : CatalogSearch.Completed(await StoreAsync(search.Results, cancellationToken), search.HasMore);
    }

    /// <summary>
    /// Words with no field named — as fuzzy as a title/author query, and treated the same way:
    /// providers are always asked, and what they return is cached.
    /// </summary>
    public async Task<CatalogSearch> SearchAsync(
        string query,
        SearchWindow window,
        CancellationToken cancellationToken)
    {
        var search = await providers.SearchAsync(query, window, cancellationToken);

        return search.Status is SearchStatus.ProvidersUnavailable
            ? CatalogSearch.Unavailable
            : CatalogSearch.Completed(await StoreAsync(search.Results, cancellationToken), search.HasMore);
    }

    /// <summary>
    /// Records a Book nobody could find, for the times a reader owns something no provider
    /// has heard of. Returns null when its ISBN is already taken, since there is one Book
    /// per ISBN and the caller should be told rather than silently given a duplicate.
    /// </summary>
    public async Task<Book?> AddByHandAsync(
        string title,
        IReadOnlyList<string> authors,
        string? isbn,
        string? coverUrl,
        int? totalPages,
        CancellationToken cancellationToken)
    {
        var book = new Book
        {
            Id = Guid.CreateVersion7(),
            Title = title.Trim(),
            Authors = [.. authors.Select(author => author.Trim())],
            Isbn = isbn,
            CoverUrl = coverUrl,
            TotalPages = totalPages,
            Source = BookSource.Manual,
            ExternalId = null,
            CreatedAt = clock.GetUtcNow(),
        };

        database.Books.Add(book);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            database.Entry(book).State = EntityState.Detached;
            return null;
        }

        return book;
    }

    /// <summary>
    /// Looks up many Books at once. Ids matching nothing are left out rather than reported,
    /// so one stale id doesn't spoil a whole page of results.
    /// </summary>
    public async Task<IReadOnlyList<ListedBook>> FindAllAsync(
        IReadOnlyList<Guid> bookIds,
        CancellationToken cancellationToken) =>
        await database.Books
            .Where(book => bookIds.Contains(book.Id))
            .Select(book => new ListedBook(
                book.Id,
                book.Title,
                book.Authors,
                book.Isbn,
                book.CoverUrl,
                book.TotalPages,
                book.Source,
                book.ExternalId,
                book.DetailsLookedAt,
                book.Categories))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// One Book in full. A Book that came from a provider without its longer details is asked
    /// about here, the first time — by the id the provider gave it — and what came back is
    /// kept, even when it is nothing, so no Book is asked about twice. A provider that cannot
    /// be reached is the one case left unrecorded: the Book is answered as it is, and the next
    /// lookup tries again. A Book entered by hand has no provider to ask.
    /// </summary>
    public async Task<BookLookup?> FindAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var book = await database.Books.FirstOrDefaultAsync(book => book.Id == bookId, cancellationToken);

        if (book is null)
        {
            return null;
        }

        if (!book.AwaitsDetails)
        {
            return new BookLookup(book, PageFor(book), DetailsUnavailable: false);
        }

        var answer = await providers.FindDetailsAsync(book.Source, book.ExternalId, cancellationToken);

        if (answer.Unreachable)
        {
            return new BookLookup(book, PageFor(book), DetailsUnavailable: true);
        }

        // No volume any more is a look that found nothing, not a reason to forget what the Book
        // already had — a Book asked about again keeps its description when its volume has gone.
        if (answer.Details is { } details)
        {
            book.Fill(details, clock.GetUtcNow());
        }
        else
        {
            book.DetailsLookedAt = clock.GetUtcNow();
        }

        await database.SaveChangesAsync(cancellationToken);

        return new BookLookup(book, PageFor(book), DetailsUnavailable: false);
    }

    /// <summary>The Book's page at its provider, worked out without asking it. None for a Book entered by hand.</summary>
    public Uri? PageFor(ListedBook book) => PageFor(book.Source, book.ExternalId);

    private Uri? PageFor(Book book) => PageFor(book.Source, book.ExternalId);

    private Uri? PageFor(BookSource source, string? externalId) =>
        externalId is null ? null : providers.PageFor(source, externalId);

    /// <summary>
    /// Turns provider results into stored Books, reusing any that are already known so the
    /// same title never ends up with two BookIds.
    ///
    /// Another request may store some of the same books between the lookup and the save, and then
    /// none of this one's are saved, the ones only it had included. Theirs are just as good, so it
    /// looks again, finds those, and saves the rest.
    /// </summary>
    private async Task<IReadOnlyList<Book>> StoreAsync(
        IReadOnlyList<BookSearchResult> results,
        CancellationToken cancellationToken)
    {
        if (results.Count == 0)
        {
            return [];
        }

        // A provider can list the same book twice in one response; those are one book to us.
        var distinct = results
            .Select((result, position) => (result, position))
            .GroupBy(entry => IdentityOf(entry.result, entry.position))
            .Select(duplicates => duplicates.First().result)
            .ToList();

        var isbns = distinct.Where(result => result.Isbn is not null).Select(result => result.Isbn!).ToList();
        var externalIds = distinct.Where(result => result.ExternalId is not null).Select(result => result.ExternalId!).ToList();

        for (var attempt = 1; ; attempt++)
        {
            var known = await FindKnownAsync(isbns, externalIds, cancellationToken);

            if (attempt > SaveAttempts)
            {
                return known;
            }

            if (await SaveNewAsync(distinct, known, cancellationToken) is { } books)
            {
                return books;
            }
        }
    }

    /// <summary>
    /// The Books of these results, in their order, with the ones not yet <paramref name="known"/>
    /// saved; null, with nothing saved, when the database turned the save down.
    /// </summary>
    private async Task<IReadOnlyList<Book>?> SaveNewAsync(
        IReadOnlyList<BookSearchResult> results,
        IReadOnlyList<Book> known,
        CancellationToken cancellationToken)
    {
        var books = new List<Book>(results.Count);
        var toInsert = new List<Book>();

        foreach (var result in results)
        {
            var alreadyKnown = known.FirstOrDefault(book => IsSameBook(book, result));

            if (alreadyKnown is not null)
            {
                books.Add(alreadyKnown);
                continue;
            }

            var book = ToBook(result);
            toInsert.Add(book);
            books.Add(book);
        }

        if (toInsert.Count == 0)
        {
            return books;
        }

        database.Books.AddRange(toInsert);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException || IsDeadlock(exception))
        {
            // The unique index means only one request can store a book, and this one lost.
            foreach (var entry in database.ChangeTracker.Entries<Book>().ToList())
            {
                entry.State = EntityState.Detached;
            }

            return null;
        }

        return books;
    }

    /// <summary>
    /// Whether two saves were each waiting for a book the other had just stored, and Postgres ended
    /// this one. Not a DbUpdateException like any other clash: Npgsql counts a deadlock among the
    /// failures worth trying again, and wraps those in an InvalidOperationException that says so.
    /// </summary>
    private static bool IsDeadlock(Exception exception) =>
        exception.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected };

    private Task<List<Book>> FindKnownAsync(
        List<string> isbns,
        List<string> externalIds,
        CancellationToken cancellationToken) =>
        database.Books
            .Where(book =>
                (book.Isbn != null && isbns.Contains(book.Isbn))
                || (book.ExternalId != null && externalIds.Contains(book.ExternalId)))
            .ToListAsync(cancellationToken);

    /// <summary>ISBN identifies a book where there is one; otherwise the provider's own id does.</summary>
    private static string IdentityOf(BookSearchResult result, int position) =>
        result.Isbn
        ?? (result.ExternalId is null ? $"unidentified:{position}" : $"{result.Source}:{result.ExternalId}");

    private static bool IsSameBook(Book book, BookSearchResult result) =>
        result.Isbn is not null
            ? book.Isbn == result.Isbn
            : result.ExternalId is not null
              && book.Source == result.Source
              && book.ExternalId == result.ExternalId;

    private Book ToBook(BookSearchResult result) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Title = result.Title,
            Authors = [.. result.Authors],
            Isbn = result.Isbn,
            CoverUrl = result.CoverUrl,
            TotalPages = result.TotalPages,
            Source = result.Source,
            ExternalId = result.ExternalId,
            CreatedAt = clock.GetUtcNow(),
        };
}

/// <summary>
/// A Book as answered by <see cref="BookCatalog.FindAsync"/>: the Book, where its provider
/// shows it, and whether its details are missing only because the provider could not be
/// reached just now — as opposed to the provider having none, or the Book having no provider.
/// </summary>
public sealed record BookLookup(Book Book, Uri? ProviderUrl, bool DetailsUnavailable);
