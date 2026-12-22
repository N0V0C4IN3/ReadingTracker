using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace ReadingTracker.Catalog.Books;

/// <summary>How gently <see cref="DetailsAhead"/> asks.</summary>
public sealed class DetailsAheadOptions
{
    public const string SectionName = "DetailsAhead";

    /// <summary>Between one Book and the next, so a large import does not flood a provider.</summary>
    public TimeSpan Pause { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>After a lookup that failed, whichever provider it asked (ADR-0022).</summary>
    public TimeSpan Rest { get; set; } = TimeSpan.FromMinutes(1);
}

/// <summary>
/// Looks up the longer details of Books on readers' shelves before anybody opens them, one at a
/// time in the background, so that opening one does not wait for its provider (ADR-0022).
///
/// In memory only. What is lost with a restart, or could not be looked up, is asked for again the
/// next time a shelf with the Book on it is listed; until then opening the Book looks it up.
/// </summary>
public sealed class DetailsAhead(
    IServiceScopeFactory scopes,
    IOptions<DetailsAheadOptions> options,
    ILogger<DetailsAhead> logger) : BackgroundService
{
    /// <summary>More than a few whole shelves. Past it, a Book waits for a later listing.</summary>
    private const int MostWaiting = 2000;

    private readonly Channel<Guid> _queue = Channel.CreateBounded<Guid>(MostWaiting);

    /// <summary>What is in the queue or being looked up: a shelf is listed far more often than it changes.</summary>
    private readonly ConcurrentDictionary<Guid, byte> _waiting = new();

    /// <summary>Queues those of the Books still without their details. Never waits, and never fails the request it is part of.</summary>
    public void LookUp(IEnumerable<ListedBook> books)
    {
        foreach (var book in books.Where(book => book.AwaitsDetails))
        {
            if (_waiting.TryAdd(book.Id, 0) && !_queue.Writer.TryWrite(book.Id))
            {
                _waiting.TryRemove(book.Id, out _);
                return;
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var bookId in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            var reached = await TryLookUpAsync(bookId, stoppingToken);
            _waiting.TryRemove(bookId, out _);

            await Task.Delay(reached ? options.Value.Pause : options.Value.Rest, stoppingToken);
        }
    }

    private async Task<bool> TryLookUpAsync(Guid bookId, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();

            // Opened meanwhile, it has its details already, and this asks nobody.
            var lookup = await scope.ServiceProvider.GetRequiredService<BookCatalog>().FindAsync(bookId, cancellationToken);

            return lookup is not { DetailsUnavailable: true };
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Anything thrown out of here would stop the whole service.
            logger.LogWarning(exception, "Could not look up the details of book {BookId} ahead of time", bookId);
            return false;
        }
    }
}
