namespace ReadingTracker.Web.Services;

/// <summary>How many columns wide each tile of Your stats is, so that its rows come out full: of four columns, or of two on a phone.</summary>
public static class StatsTiles
{
    public const int Columns = 4;

    public static IReadOnlyDictionary<StoryCard, int> WidthsOf(IReadOnlyList<StoryCard> cards)
    {
        var widths = cards.Where(card => card != StoryCard.AllInOne).ToDictionary(card => card, _ => 1);
        // With no day read, Pages is the first of the others: a year of books finished without a log.
        var logged = widths.ContainsKey(StoryCard.EveryDay);
        var tail = widths.Keys.Where(card => card > StoryCard.EveryDay || (card == StoryCard.Pages && !logged)).ToList();

        // Every day's dots are always wide. With no pages known there is no tile for them, and Streak takes its place.
        if (logged)
        {
            widths[StoryCard.EveryDay] = 2;
            widths[StoryCard.Streak] = widths.ContainsKey(StoryCard.Pages) ? 1 : 2;
        }

        // After that, as many of the last as fill the row that is not full: one alone has it all.
        foreach (var card in tail.TakeLast((Columns - tail.Count % Columns) % Columns))
        {
            widths[card] = tail.Count == 1 ? Columns : 2;
        }

        return widths;
    }
}
