using Microsoft.EntityFrameworkCore;
using ReadingTracker.Library.Persistence;

namespace ReadingTracker.Library.Entries;

/// <summary>
/// Recommendations (ADR-0020): a Reader makes one from a book on their shelf, and anybody with a
/// link reads the one it names, which is a Book and a name and nothing more. There is no list of
/// them and no stopping one by one: taking the book off the shelf takes its links with it.
/// </summary>
public static class RecommendationEndpoints
{
    /// <summary>
    /// How many a Reader may have at once: far past anybody sharing their books by hand, and a
    /// ceiling on what a script with their sign-in could pile up. Counted, then added, as two
    /// steps: two made at once at the ceiling may both go through, which a soft ceiling allows.
    /// </summary>
    public const int MostPerReader = 500;

    public static void MapRecommendationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Sharing the same book under the same name again is the link already made: pressing
        // Share twice, or sharing and cancelling, never piles up links nobody sent.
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
                return Refused("name", $"A name is at most {Recommendation.LongestName} characters.");
            }

            var entryId = await database.LibraryEntries.AsNoTracking()
                .Where(e => e.ReaderId == readerId && e.BookId == body.BookId)
                .Select(e => (Guid?)e.Id)
                .SingleOrDefaultAsync(cancellationToken);

            // Only a book on the Reader's own shelf: it is them recommending it.
            if (entryId is not { } entry)
            {
                return Results.NotFound();
            }

            var mine = Of(database, readerId);

            if (await mine.FirstOrDefaultAsync(r => r.LibraryEntryId == entry && r.BookId == body.BookId && r.Name == name, cancellationToken) is { } made)
            {
                return Results.Ok(SharedLinkResponse.From(made));
            }

            if (await mine.CountAsync(cancellationToken) >= MostPerReader)
            {
                return Refused("bookId", $"You have shared {MostPerReader} links already, which is as many as one reader can.");
            }

            var recommendation = new Recommendation
            {
                Id = Guid.CreateVersion7(),
                Code = Recommendation.NewCode(),
                LibraryEntryId = entry,
                BookId = body.BookId,
                Name = name,
                CreatedAt = clock.GetUtcNow(),
            };

            database.Recommendations.Add(recommendation);
            await database.SaveChangesAsync(cancellationToken);

            return Results.Created(
                $"/api/recommendations/{recommendation.Code}",
                SharedLinkResponse.From(recommendation));
        })
        .WithName("Recommend");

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

            var found = await database.Recommendations.AsNoTracking()
                .Where(r => r.Code == code)
                .Select(r => new PublicRecommendation(r.BookId, r.Name))
                .SingleOrDefaultAsync(cancellationToken);

            return found is null ? Results.NotFound() : Results.Ok(found);
        })
        .WithName("ReadRecommendation");
    }

    /// <summary>A Reader's Recommendations: those on entries of their shelf.</summary>
    private static IQueryable<Recommendation> Of(LibraryDbContext database, string readerId) =>
        database.Recommendations.AsNoTracking()
            .Where(r => database.LibraryEntries.Any(e => e.Id == r.LibraryEntryId && e.ReaderId == readerId));

    private static IResult Refused(string field, string reason) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [reason] });
}

public sealed record RecommendRequest(Guid BookId, string? Name);

/// <summary>One of the Reader's own shared links, as Share reads it.</summary>
public sealed record SharedLinkResponse(string Code, Guid BookId, Guid EntryId, string? Name, DateTimeOffset CreatedAt)
{
    public static SharedLinkResponse From(Recommendation recommendation) =>
        new(recommendation.Code, recommendation.BookId, recommendation.LibraryEntryId, recommendation.Name, recommendation.CreatedAt);
}

/// <summary>All a link says, to anybody.</summary>
public sealed record PublicRecommendation(Guid BookId, string? Name);
