using System.Globalization;

namespace ReadingTracker.Web.Services;

/// <summary>
/// What a card of the story says: the question it answers, the answer in the largest type, and
/// what goes under it. <paramref name="Count"/> is the answer when it is a number that counts up.
/// </summary>
public sealed record CardWords(string Question, string Answer, string? Unit = null, string? Says = null, bool Count = false);

/// <summary>The words of each card of Your stats, but Every day's, which are the picked day's.</summary>
public static class StoryWords
{
    /// <summary>What a card is called: on its bar at the top, and to a screen reader as it arrives.</summary>
    public static string NameOf(StoryCard card) => card switch
    {
        StoryCard.Nothing => "Nothing logged",
        StoryCard.Streak => "Streak",
        StoryCard.Pages => "Pages",
        StoryCard.EveryDay => "Every day",
        StoryCard.When => "When you read",
        StoryCard.MostRead => "Most read",
        StoryCard.Genres => "Genres",
        StoryCard.Finished => "Books finished",
        StoryCard.Kind => "Your kind of reader",
        StoryCard.AllInOne => "All in one",
        _ => throw new ArgumentOutOfRangeException(nameof(card), card, null),
    };

    public static CardWords Of(StoryCard card, YearStory story)
    {
        var year = story.Year;
        var now = year.IsCurrent;

        return card switch
        {
            StoryCard.Nothing => new(
                now ? "How is your year going?" : $"How did {year.Year} go?",
                "Nothing logged",
                Says: now ? "Log some reading on any book, and your year starts here." : "Another year may have more to say: the arrows at the top change it."),
            StoryCard.Streak => StreakOf(year),
            StoryCard.Pages => new(
                now ? "How much have you read?" : "How much did you read?",
                Figures.Whole(story.Pages),
                Whole(story.Pages) == 1 ? "page" : "pages",
                PagesSaid(story),
                Count: true),
            StoryCard.When => new(
                now ? "When do you read?" : "When did you read?",
                story.Kind?.Type == ReaderType.Weekender ? "Weekends" : $"{year.BestWeekday.Day}s",
                Says: $"{year.BestWeekday.Day}s {(now ? "are" : "were")} your best day, with {Figures.Pages(year.BestWeekday.Pages)} on average."),
            StoryCard.MostRead => new(
                "Which book took most of you?",
                story.MostRead!.Title,
                Says: $"{Figures.Pages(story.MostRead.Pages)} logged over {Figures.Days(story.MostRead.DaysRead)}."),
            StoryCard.Genres => new(now ? "What do you like to read?" : "What did you like to read?", story.Genres[0].Name, Says: GenresSaid(story)),
            StoryCard.Finished => new(
                now ? "What have you finished?" : "What did you finish?",
                $"{story.Finished.Count}",
                story.Finished.Count == 1 ? "book" : "books",
                FinishedSaid(story),
                Count: true),
            StoryCard.Kind => new(now ? "This year you are a" : $"In {year.Year} you were a", story.Kind!.Name, Says: story.Kind.Meaning),
            StoryCard.AllInOne => new(
                now ? $"Your {year.Year} so far" : $"Your {year.Year}",
                story.Kind?.YearTitle ?? $"{Figures.Days(year.DaysRead)} of reading"),
            _ => throw new ArgumentOutOfRangeException(nameof(card), card, "Every day says what the picked day does."),
        };
    }

    /// <summary>
    /// A date in English, whatever the browser's language: it goes into English sentences, set in
    /// the largest type on the page.
    /// </summary>
    public static string On(DateOnly date, string format) => date.ToString(format, CultureInfo.InvariantCulture);

    /// <summary>
    /// A title of 42 characters at most, with "…" where it was longer: cut after a word, unless that
    /// would leave less than half of it, as with a short word before a very long one.
    /// </summary>
    public static string Shortened(string title)
    {
        const int Longest = 42;

        if (title.Length <= Longest)
        {
            return title;
        }

        var cut = title.LastIndexOf(' ', Longest);

        if (cut < Longest / 2)
        {
            // Between two characters as a reader sees them: an emoji is several to .NET.
            cut = 0;
            while (cut + StringInfo.GetNextTextElementLength(title, cut) is var next && next <= Longest)
            {
                cut = next;
            }
        }

        return $"{title[..cut]}…";
    }

    /// <summary>The run a card shows: the longest of the year, and of two as long the one still going.</summary>
    public static Streak RunOf(ReadingYear year) => year.Current?.Days == year.Longest!.Days ? year.Current : year.Longest;

    /// <summary>The dates of a run: "4 – 28 Mar", "28 Feb – 3 Mar", "4 Mar".</summary>
    public static string DatesOf(Streak run) =>
        run.From == run.To ? On(run.From, "d MMM")
        : run.From.Month == run.To.Month ? $"{run.From.Day} – {On(run.To, "d MMM")}"
        : $"{On(run.From, "d MMM")} – {On(run.To, "d MMM")}";

    /// <summary>What was read on a day: "59 pages", "12 pages and some unknown", "pages unknown".</summary>
    public static string PagesOn(ReadingDay day) => PagesOf(day.Pages, day.SomePagesUnknown);

    public static string PagesOf(decimal known, bool someUnknown) => (known, someUnknown) switch
    {
        (0m, true) => "pages unknown",
        (var pages, true) => $"{Figures.Pages(pages)} and some unknown",
        (var pages, false) => Figures.Pages(pages),
    };

    private static CardWords StreakOf(ReadingYear year)
    {
        var run = RunOf(year);

        return new(
            year.IsCurrent ? "What is your longest streak?" : "What was your longest streak?",
            $"{run.Days}",
            run.Days == 1 ? "day in a row, at best" : "days in a row, at best",
            !year.IsCurrent ? $"{DatesOf(run)}. You read on {Figures.Days(year.DaysRead)} that year."
                : year.Current is not { } now ? $"{DatesOf(run)}. Read today to start a new streak."
                : now == run ? $"Since {On(run.From, "d MMM")}, and still going."
                : $"{DatesOf(run)}. You are on {Figures.Days(now.Days)} now.",
            Count: true);
    }

    /// <summary>What a day's reading comes to; and what of the total no day has, being books finished without a log.</summary>
    private static string PagesSaid(YearStory story)
    {
        var year = story.Year;
        var books = story.Unlogged.Count;

        if (books == 0)
        {
            return year.PagesPerDayRead < 0.5m
                ? $"Under a page on a day you read, over {Figures.Days(year.DaysRead)}."
                : $"About {Figures.Whole(year.PagesPerDayRead)} on a day you read. The most was {Figures.Whole(year.BiggestDay!.Pages)}, on {On(year.BiggestDay.Date, "d MMMM")}.";
        }

        var whole = $"{(story.HasLoggedPages ? Figures.Whole(story.UnloggedPages) : "All")} of them are from {(books == 1 ? "a book" : $"{books} books")} you finished without logging.";

        // Under half a page a day would be said as none.
        return story.HasLoggedPages && year.PagesPerDayRead >= 0.5m ? $"{whole} On a day you logged, about {Figures.Whole(year.PagesPerDayRead)}." : whole;
    }

    /// <summary>"4 of your 15 books. Classics and programming come next, with 3 each."</summary>
    private static string GenresSaid(YearStory story)
    {
        var (first, total) = (story.Genres[0].Books.Count, story.Books.Count);
        var said = first == total ? $"Every one of your {total} books." : $"{first} of your {total} books.";

        if (story.Genres.Count == 1)
        {
            return said;
        }

        var next = story.Genres[1].Books.Count;
        var names = story.Genres.Skip(1).Where(genre => genre.Books.Count == next).Select(genre => genre.Name.ToLowerInvariant()).ToList();
        var who = names.Count > 2 ? $"{names.Count} others" : string.Join(" and ", names);

        if (next == first)
        {
            return names.Count > 2 ? $"{said} {who} have as many." : $"{said} As many were {string.Join(", and as many ", names)}.";
        }

        return $"{said} {char.ToUpperInvariant(who[0])}{who[1..]} {(names.Count == 1 ? "comes" : "come")} next, with {next}{(names.Count == 1 ? null : " each")}.";
    }

    private static string FinishedSaid(YearStory story)
    {
        var open = story.ReadingNow switch
        {
            0 => null,
            1 => "One is open right now.",
            var books => $"{books} are open right now.",
        };
        var latest = story.Finished[0].Book?.Title;

        var said = story.Year.IsCurrent ? $"{story.GoalSaid} {open}".Trim() : story.GoalSaid ?? "";

        return said.Length > 0 ? said : latest is null ? "" : $"The last one was {latest}.";
    }

    private static decimal Whole(decimal pages) => Math.Round(pages, MidpointRounding.AwayFromZero);
}
