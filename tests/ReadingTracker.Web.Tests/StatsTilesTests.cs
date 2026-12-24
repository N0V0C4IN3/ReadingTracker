using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class StatsTilesTests
{
    [Theory]
    [InlineData("Streak Pages EveryDay:2 When MostRead Genres:2 Finished:2 Kind:2")] // everything there is to say
    [InlineData("Streak Pages EveryDay:2 When MostRead Finished Kind")]
    [InlineData("Streak Pages EveryDay:2 When MostRead Genres Finished")] // under ten days read
    [InlineData("Streak Pages EveryDay:2 When MostRead Finished:2")]
    [InlineData("Streak Pages EveryDay:2 When:2 MostRead:2")]
    [InlineData("Streak:2 EveryDay:2 Finished:2 Kind:2")] // no pages known
    [InlineData("Streak:2 EveryDay:2 Finished:4")]
    [InlineData("Streak:2 EveryDay:2")]
    [InlineData("Genres:2 Finished:2")] // no sessions, as after an import
    [InlineData("Pages Genres Finished:2")]
    [InlineData("Pages:2 Finished:2")]
    [InlineData("Finished:4")]
    public void Gives_each_tile_its_width(string tiles)
    {
        var expected = tiles.Split(' ').Select(tile => tile.Split(':')).ToDictionary(tile => Enum.Parse<StoryCard>(tile[0]), tile => tile.Length > 1 ? int.Parse(tile[1]) : 1);

        Assert.Equal(expected, StatsTiles.WidthsOf([.. expected.Keys, StoryCard.AllInOne]));
    }

    [Fact]
    public void Every_row_is_full_whatever_the_year_has()
    {
        StoryCard[] optional = [StoryCard.When, StoryCard.MostRead, StoryCard.Genres, StoryCard.Finished, StoryCard.Kind];

        foreach (var head in new StoryCard[][] { [], [StoryCard.Pages], [StoryCard.Streak, StoryCard.EveryDay], [StoryCard.Streak, StoryCard.Pages, StoryCard.EveryDay] })
        {
            for (var some = 0; some < 1 << optional.Length; some++)
            {
                var cards = head.Concat(optional.Where((_, n) => (some >> n & 1) == 1)).ToList();
                var filled = 0;

                foreach (var card in cards)
                {
                    var width = StatsTiles.WidthsOf(cards)[card];
                    Assert.True(filled % StatsTiles.Columns + width <= StatsTiles.Columns, $"{card} does not fit its row in {string.Join(' ', cards)}");
                    filled += width;
                }

                Assert.True(filled % StatsTiles.Columns == 0, string.Join(' ', cards));
            }
        }
    }
}
