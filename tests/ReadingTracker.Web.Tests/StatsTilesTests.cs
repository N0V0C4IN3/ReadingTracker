using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class StatsTilesTests
{
    public static TheoryData<StoryCard[], StoryCard[]> Years => new()
    {
        // Everything there is to say.
        { [StoryCard.Streak, StoryCard.Pages, StoryCard.EveryDay, StoryCard.When, StoryCard.MostRead, StoryCard.Genres, StoryCard.Finished, StoryCard.Kind, StoryCard.AllInOne], [StoryCard.EveryDay, StoryCard.Genres, StoryCard.Finished, StoryCard.Kind] },
        { [StoryCard.Streak, StoryCard.Pages, StoryCard.EveryDay, StoryCard.When, StoryCard.MostRead, StoryCard.Finished, StoryCard.Kind, StoryCard.AllInOne], [StoryCard.EveryDay] },
        // Under ten days read: no kind.
        { [StoryCard.Streak, StoryCard.Pages, StoryCard.EveryDay, StoryCard.When, StoryCard.MostRead, StoryCard.Genres, StoryCard.Finished, StoryCard.AllInOne], [StoryCard.EveryDay] },
        { [StoryCard.Streak, StoryCard.Pages, StoryCard.EveryDay, StoryCard.When, StoryCard.MostRead, StoryCard.Finished, StoryCard.AllInOne], [StoryCard.EveryDay, StoryCard.Finished] },
        { [StoryCard.Streak, StoryCard.Pages, StoryCard.EveryDay, StoryCard.When, StoryCard.MostRead, StoryCard.AllInOne], [StoryCard.EveryDay, StoryCard.When, StoryCard.MostRead] },
        // No pages known, and no sessions at all.
        { [StoryCard.Streak, StoryCard.EveryDay, StoryCard.Finished, StoryCard.Kind, StoryCard.AllInOne], [StoryCard.Streak, StoryCard.EveryDay, StoryCard.Finished, StoryCard.Kind] },
        { [StoryCard.Genres, StoryCard.Finished], [StoryCard.EveryDay, StoryCard.Genres, StoryCard.Finished] },
    };

    [Theory]
    [MemberData(nameof(Years))]
    public void Every_row_of_four_is_full(StoryCard[] cards, StoryCard[] wide)
    {
        var found = StatsTiles.WideOf(cards);

        Assert.Equal(wide, found);
        Assert.Equal(0, cards.Where(card => card != StoryCard.AllInOne).Sum(card => found.Contains(card) ? 2 : 1) % 4);
    }
}
