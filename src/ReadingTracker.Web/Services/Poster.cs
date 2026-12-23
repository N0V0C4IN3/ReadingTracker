using System.Text.Json.Nodes;

namespace ReadingTracker.Web.Services;

/// <summary>A book on a poster: its title, for where its cover does not come, and its cover.</summary>
public sealed record PosterBook(string Title, string? Cover);

/// <summary>A band of the All in one poster: "Finished", "14 books", in one of the story's colours.</summary>
public sealed record PosterBand(string Colour, string Name, string Figure, PosterBook? Book = null);

/// <summary>
/// The picture one of the story's last three cards is shared as: what it says, for js/poster.js to
/// draw. It is read small, in a chat, by somebody who has never seen the app, so it speaks for the
/// reader ("I finished"), or of them by name, and explains itself.
/// </summary>
public sealed record Poster
{
    /// <summary>The cards that can be shared.</summary>
    public static bool Has(StoryCard card) => card is StoryCard.Finished or StoryCard.Kind or StoryCard.AllInOne;

    /// <summary>More covers than this are too small to tell apart.</summary>
    public const int MostCovers = 30;

    public required StoryCard Card { get; init; }

    public required int Year { get; init; }

    /// <summary>"I finished", "Dana is a", "My 2026 so far".</summary>
    public required string Heading { get; init; }

    /// <summary>The foot of the poster: "2026 so far", or "2026" once it is over.</summary>
    public required string Period { get; init; }

    /// <summary>The largest thing on it: "14", "Weekender". Nothing on All in one, whose bands have their own.</summary>
    public string Figure { get; init; } = "";

    /// <summary>What goes beside or under the figure.</summary>
    public string Says { get; init; } = "";

    public IReadOnlyList<PosterBook> Books { get; init; } = [];

    public IReadOnlyList<PosterBand> Bands { get; init; } = [];

    /// <summary>The days as StoryMarks has them, for the burst, and the pages of its longest ray.</summary>
    public string Marks { get; init; } = "";

    public int Biggest { get; init; }

    /// <param name="name">The reader's, to be named by; null or blank to speak as them.</param>
    public static Poster Of(StoryCard card, YearStory story, string? name)
    {
        var year = story.Year;
        var who = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        var period = year.IsCurrent ? $"{year.Year} so far" : $"{year.Year}";
        var isA = (who, year.IsCurrent) switch
        {
            (null, true) => "I am a",
            (null, false) => "I was a",
            (_, true) => $"{who} is a",
            _ => $"{who} was a",
        };

        return card switch
        {
            StoryCard.Finished => new()
            {
                Card = card,
                Year = year.Year,
                Heading = $"{who ?? "I"} finished",
                Period = period,
                Figure = $"{story.Finished.Count}",
                Says = $"{(story.Finished.Count == 1 ? "book" : "books")}\nin {year.Year}",
                Books = [.. story.Finished.Take(MostCovers).Select(entry => new PosterBook(entry.Book?.Title ?? "A book", entry.Book?.CoverUrl))],
            },
            StoryCard.Kind => new()
            {
                Card = card,
                Year = year.Year,
                Heading = isA,
                Period = period,
                Figure = story.Kind!.Name,
                Says = RaysSaid(story),
                Marks = StoryMarks.Of(year, story.Kind),
                Biggest = (int)Math.Ceiling(year.BigDay),
            },
            StoryCard.AllInOne => new()
            {
                Card = card,
                Year = year.Year,
                Heading = who is null ? $"My {period}" : $"{who}’s {period}",
                Period = period,
                Bands = [.. BandsOf(story, isA)],
            },
            _ => throw new ArgumentOutOfRangeException(nameof(card), card, "Only the last three cards can be shared."),
        };
    }

    /// <summary>In words, for a reader who cannot see the picture.</summary>
    public string Described => $"{string.Join(' ', new[]
    {
        $"{Heading} {Figure}".Trim(),
        Says.Replace('\n', ' '),
        string.Join(", ", Bands.Select(band => $"{band.Name}: {band.Figure}")),
    }.Where(part => part.Length > 0)).TrimEnd('.')}.";

    /// <summary>What the picture is saved as.</summary>
    public string FileName => $"reading-{Year}-{Card switch { StoryCard.Finished => "books", StoryCard.Kind => "kind", _ => "all-in-one" }}.png";

    /// <summary>
    /// For js/poster.js, as one string: a kind of argument not passed to JavaScript before costs a
    /// phone a noticeable wait (StoryMarks).
    /// </summary>
    /// <param name="address">Where a cover is fetched from, given how wide it is wanted: through the Gateway, since a canvas that has drawn another site's image cannot be saved.</param>
    public string ToJson(Func<string, int, IEnumerable<string>> address)
    {
        // Up to four books are drawn half the poster wide; thirty, a sixth of it.
        var width = Books.Count is > 0 and <= 4 ? 800 : 400;

        JsonObject BookOf(PosterBook book) => new()
        {
            ["title"] = book.Title,
            ["covers"] = new JsonArray([.. (book.Cover is null ? [] : address(book.Cover, width)).Select(cover => (JsonNode)cover!)]),
        };

        return new JsonObject
        {
            ["card"] = Card.ToString(),
            ["year"] = Year,
            ["heading"] = Heading,
            ["period"] = Period,
            ["figure"] = Figure,
            ["says"] = Says,
            ["marks"] = Marks,
            ["biggest"] = Biggest,
            ["fileName"] = FileName,
            ["books"] = new JsonArray([.. Books.Select(BookOf)]),
            ["bands"] = new JsonArray([.. Bands.Select(band => new JsonObject
            {
                ["colour"] = band.Colour,
                ["name"] = band.Name,
                ["figure"] = band.Figure,
                ["book"] = band.Book is null ? null : BookOf(band.Book),
            })]),
        }.ToJsonString();
    }

    /// <summary>What the rays are, and which are amber: nothing of that where all of them are.</summary>
    private static string RaysSaid(YearStory story)
    {
        // A title may be a line long, and the share after it is what the sentence is for.
        const int LongestTitle = 42;
        const string Rays = "A ray for every day of reading, longer for more pages";
        var share = story.Kind!.Reasons[0].Figure;

        var title = story.Year.TitleOf(story.Year.Books[0].EntryId);

        if (title.Length > LongestTitle)
        {
            title = $"{title[..(title.LastIndexOf(' ', LongestTitle) is > 0 and var space ? space : LongestTitle)]}…";
        }

        return story.Kind.Type switch
        {
            ReaderType.Weekender => $"{Rays}. The amber ones are weekends: {share} of the pages.",
            ReaderType.Juggler => $"{Rays}. The amber ones are days with two books or more: {share} of them.",
            ReaderType.DeepDiver => $"{Rays}. The amber ones are days with {title}: {share} of the pages.",
            _ => $"{Rays}: {story.Year.DaysRead} of {story.Year.DaysSoFar} days.",
        };
    }

    private static IEnumerable<PosterBand> BandsOf(YearStory story, string isA)
    {
        var year = story.Year;

        if (story.HasPages)
        {
            var pages = Figures.Whole(year.Pages);
            yield return new("mint", "Read", pages == "1" ? "1 page" : $"{pages} pages");
        }

        if (story.Finished.Count > 0)
        {
            yield return new("blue", "Finished", $"{story.Finished.Count} {(story.Finished.Count == 1 ? "book" : "books")}");
        }

        if (story.Favourite is { } genre)
        {
            yield return new("rose", "Favourite genre", genre);
        }

        yield return new("amber", "Longest streak", Figures.Days(StoryWords.RunOf(year).Days));

        if (story.HasMostRead)
        {
            var title = year.TitleOf(year.Books[0].EntryId);
            yield return new("coral", "Most read", title, new(title, story.CoverOf(year.Books[0].EntryId)));
        }

        if (story.Kind is { } kind)
        {
            yield return new("deep", isA, kind.Name);
        }
    }
}
