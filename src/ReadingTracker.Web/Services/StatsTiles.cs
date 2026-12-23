namespace ReadingTracker.Web.Services;

/// <summary>Which tiles of Your stats are two columns wide, so that its rows come out full: four columns, or two on a phone.</summary>
public static class StatsTiles
{
    private const int Columns = 4;

    public static IReadOnlyList<StoryCard> WideOf(IReadOnlyList<StoryCard> cards)
    {
        // Streak, Pages and Every day are the first row, and Every day's dots are always wide.
        var head = cards.Where(card => card is StoryCard.Streak or StoryCard.Pages).ToList();
        var tail = cards.Where(card => card > StoryCard.EveryDay && card != StoryCard.AllInOne).ToList();

        return
        [
            // With no pages known there is no tile for them, and Streak takes its place.
            .. head.Count == 1 ? head : [],
            StoryCard.EveryDay,
            // After that as many of the last as fill the row that is not full.
            .. tail.TakeLast((Columns - tail.Count % Columns) % Columns),
        ];
    }
}
