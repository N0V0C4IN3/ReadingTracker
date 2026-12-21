using ReadingTracker.Library.Catalog;

namespace ReadingTracker.Library.Entries;

/// <summary>
/// Everything a phone's home screen widget draws, in one answer. The Gateway asks for it on behalf
/// of whoever holds a Reader's WidgetToken (ADR-0018) and passes it on as it is. What it says is
/// <see cref="WidgetFigures"/>; this fetches what that is worked out from.
/// </summary>
public static class WidgetEndpoints
{
    public static void MapWidgetEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/library/widget", async (
            string? timeZone,
            HttpRequest request,
            ReadingLibrary library,
            CatalogClient catalog,
            TimeProvider clock,
            ILoggerFactory loggers,
            CancellationToken cancellationToken) =>
        {
            if (Reader.From(request) is not { } readerId)
            {
                return LibraryProblems.NotSaidWhoIsAsking();
            }

            if (timeZone is null || !TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["timeZone"] = ["Give the reader's timezone, such as Europe/Kyiv."],
                });
            }

            var now = clock.GetUtcNow();
            var shelf = WidgetShelf.Of(
                await library.ListAsync(readerId, withStatus: null, cancellationToken),
                await library.ReadingBetweenAsync(readerId, DateTimeOffset.MinValue, DateTimeOffset.MaxValue, cancellationToken),
                now);

            IReadOnlyDictionary<Guid, CatalogBook> books;

            try
            {
                books = await catalog.FindBooksAsync(shelf.BooksNeeded(now), cancellationToken);
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                // The shelf makes do without Catalog; a widget would show pages that are wrong
                // rather than missing, and keep them for half an hour.
                loggers.CreateLogger(typeof(WidgetEndpoints)).LogWarning(exception, "Could not reach Catalog for a widget's figures");

                return Results.Problem(
                    title: "Catalog could not be reached",
                    detail: "The widget's figures need the lengths of the Books read. Try again shortly.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            var days = shelf.Days(books, now, zone);
            var (goal, finishedThisYear) = await library.GoalAsync(readerId, days.Today.Year, cancellationToken);

            return Results.Ok(WidgetFigures.Of(shelf, books, days, goal, finishedThisYear, now, timeZone));
        })
        .WithName("GetWidget");
    }
}
