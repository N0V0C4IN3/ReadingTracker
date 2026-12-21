using Microsoft.EntityFrameworkCore;
using ReadingTracker.Library.Catalog;
using ReadingTracker.Library.Persistence;

namespace ReadingTracker.Library.Entries;

/// <summary>
/// Recommendations (ADR-0020): a Reader makes one from a book on their shelf, lists the ones they
/// have made and stops one; anybody with a link reads the one it names, which is a Book and a name
/// and nothing more.
/// </summary>
public static class RecommendationEndpoints
{
    /// <summary>
    /// How many a Reader may have at once: far past anybody sharing their books by hand, and a
    /// ceiling on what a script with their sign-in could pile up.
    /// </summary>
    public const int MostPerReader = 500;

    public static void MapRecommendationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/library/recommendations", async (
            RecommendRequest body,
            HttpRequest request,
            LibraryDbContext database,
            TimeProvider clock,
            CancellationToken cancellationToken) =>
        {
            if (Reader.From(request) is not { } readerId)
            {
                return LibraryProblems.NotSaidWhoIsAsking();
            }

            if (!Recommendation.TryTidyName(body.Name, out var name))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["name"] = [$"A name is at most {Recommendation.LongestName} characters."],
                });
            }

            var entry = await database.LibraryEntries.AsNoTracking()
                .Where(e => e.ReaderId == readerId && e.BookId == body.BookId)
                .Select(e => new { e.Id, e.BookId })
                .SingleOrDefaultAsync(cancellationToken);

            // Only a book on the Reader's own shelf: it is them recommending it.
            if (entry is null)
            {
                return Results.NotFound();
            }

            var made = await database.Recommendations
                .CountAsync(r => database.LibraryEntries.Any(e => e.Id == r.LibraryEntryId && e.ReaderId == readerId), cancellationToken);

            if (made >= MostPerReader)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["bookId"] = [$"You have {MostPerReader} shared links already. Stop some you no longer need first."],
                });
            }

            var recommendation = new Recommendation
            {
                Id = Guid.CreateVersion7(),
                Code = Recommendation.NewCode(),
                LibraryEntryId = entry.Id,
                Name = name,
                CreatedAt = clock.GetUtcNow(),
            };

            database.Recommendations.Add(recommendation);
            await database.SaveChangesAsync(cancellationToken);

            return Results.Created(
                $"/api/recommendations/{recommendation.Code}",
                new MyRecommendation(recommendation.Code, entry.BookId, entry.Id, name, recommendation.CreatedAt, null, []));
        })
        .WithName("Recommend");

        // The Reader's own, newest first, with what Catalog says of each book.
        endpoints.MapGet("/api/library/recommendations", async (
            HttpRequest request,
            LibraryDbContext database,
            CatalogClient catalog,
            CancellationToken cancellationToken) =>
        {
            if (Reader.From(request) is not { } readerId)
            {
                return LibraryProblems.NotSaidWhoIsAsking();
            }

            var mine = await (
                    from recommendation in database.Recommendations.AsNoTracking()
                    join entry in database.LibraryEntries.AsNoTracking() on recommendation.LibraryEntryId equals entry.Id
                    where entry.ReaderId == readerId
                    orderby recommendation.CreatedAt descending
                    select new { recommendation.Code, entry.BookId, EntryId = entry.Id, recommendation.Name, recommendation.CreatedAt })
                .ToListAsync(cancellationToken);

            // Best-effort, as the shelf is: Catalog out of reach leaves the links without titles.
            var books = await catalog.TryFindBooksAsync([.. mine.Select(r => r.BookId).Distinct()], cancellationToken);

            return Results.Ok(mine.Select(r =>
            {
                var book = books.GetValueOrDefault(r.BookId);
                return new MyRecommendation(r.Code, r.BookId, r.EntryId, r.Name, r.CreatedAt, book?.Title, book?.Authors ?? []);
            }));
        })
        .WithName("ListRecommendations");

        endpoints.MapDelete("/api/library/recommendations/{code}", async (
            string code,
            HttpRequest request,
            LibraryDbContext database,
            CancellationToken cancellationToken) =>
        {
            if (Reader.From(request) is not { } readerId)
            {
                return LibraryProblems.NotSaidWhoIsAsking();
            }

            // Somebody else's, and none at all, are the same answer.
            var stopped = await database.Recommendations
                .Where(r => r.Code == code && database.LibraryEntries.Any(e => e.Id == r.LibraryEntryId && e.ReaderId == readerId))
                .ExecuteDeleteAsync(cancellationToken);

            return stopped == 0 ? Results.NotFound() : Results.NoContent();
        })
        .WithName("StopRecommendation");

        // What a link says, to anybody: the Book and the name, never the Reader, their entry or
        // anything on it. No reader is asked for, and one sent changes nothing.
        endpoints.MapGet("/api/recommendations/{code}", async (
            string code,
            LibraryDbContext database,
            CancellationToken cancellationToken) =>
        {
            if (!Recommendation.IsShapedLike(code))
            {
                return Results.NotFound();
            }

            var found = await (
                    from recommendation in database.Recommendations.AsNoTracking()
                    join entry in database.LibraryEntries.AsNoTracking() on recommendation.LibraryEntryId equals entry.Id
                    where recommendation.Code == code
                    select new PublicRecommendation(entry.BookId, recommendation.Name))
                .SingleOrDefaultAsync(cancellationToken);

            return found is null ? Results.NotFound() : Results.Ok(found);
        })
        .WithName("ReadRecommendation");
    }
}

public sealed record RecommendRequest(Guid BookId, string? Name);

/// <summary>One of the Reader's own, as the Shared links page lists it.</summary>
public sealed record MyRecommendation(
    string Code,
    Guid BookId,
    Guid EntryId,
    string? Name,
    DateTimeOffset CreatedAt,
    string? Title,
    IReadOnlyList<string> Authors);

/// <summary>All a link says, to anybody.</summary>
public sealed record PublicRecommendation(Guid BookId, string? Name);
