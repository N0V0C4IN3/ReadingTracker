using ReadingTracker.Web.Pages;

namespace ReadingTracker.Web.Tests;

public class SayingsTests
{
    public static TheoryData<Language> Languages => [Language.English, Language.Ukrainian];

    private static IReadOnlyList<Saying> In(Language language) => language == Language.Ukrainian ? Sayings.Ukrainian : Sayings.English;

    [Theory, MemberData(nameof(Languages))]
    public void Every_saying_has_words_and_a_name_to_go_with_them(Language language)
    {
        Assert.NotEmpty(In(language));
        Assert.All(In(language), saying =>
        {
            Assert.False(string.IsNullOrWhiteSpace(saying.Text));
            Assert.False(string.IsNullOrWhiteSpace(saying.Author));
        });
    }

    [Theory, MemberData(nameof(Languages))]
    public void Says_each_thing_once(Language language) =>
        Assert.Equal(In(language).Count, In(language).Select(saying => saying.Text).Distinct().Count());

    [Theory, MemberData(nameof(Languages))]
    public void Picks_differently_from_one_visit_to_the_next(Language language)
    {
        var seen = Enumerable.Range(0, 200).Select(seed => Sayings.Pick(In(language), new Random(seed))).Distinct().Count();

        Assert.True(seen > 1, "two hundred visits saw the same saying every time");
    }
}
