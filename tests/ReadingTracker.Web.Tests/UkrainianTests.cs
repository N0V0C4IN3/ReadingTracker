using System.Reflection;
using System.Text.RegularExpressions;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>The site in Ukrainian: the forms its nouns take beside a number, its dates and numbers, and that nothing is left in English.</summary>
[Collection(nameof(SpokenTests))]
public sealed partial class UkrainianTests : IDisposable
{
    public UkrainianTests() => Spoken.Switch(Language.Ukrainian);

    public void Dispose() => Spoken.Switch(Language.English);

    private static readonly decimal[] Numbers = [0, 1, 2, 4, 5, 11, 14, 21, 22, 25, 111, 121, 12.5m];

    public static TheoryData<string, string[]> Alone => new()
    {
        { "Book", ["книг", "книга", "книги", "книги", "книг", "книг", "книг", "книга", "книги", "книг", "книг", "книга", "книги"] },
        { "Page", ["сторінок", "сторінка", "сторінки", "сторінки", "сторінок", "сторінок", "сторінок", "сторінка", "сторінки", "сторінок", "сторінок", "сторінка", "сторінки"] },
        { "Day", ["днів", "день", "дні", "дні", "днів", "днів", "днів", "день", "дні", "днів", "днів", "день", "дня"] },
        { "Minute", ["хвилин", "хвилина", "хвилини", "хвилини", "хвилин", "хвилин", "хвилин", "хвилина", "хвилини", "хвилин", "хвилин", "хвилина", "хвилини"] },
        { "Session", ["сеансів", "сеанс", "сеанси", "сеанси", "сеансів", "сеансів", "сеансів", "сеанс", "сеанси", "сеансів", "сеансів", "сеанс", "сеансу"] },
        { "Quote", ["цитат", "цитата", "цитати", "цитати", "цитат", "цитат", "цитат", "цитата", "цитати", "цитат", "цитат", "цитата", "цитати"] },
    };

    /// <summary>"з 1 книги", "з 2 книг", "з 21 книги", "з 12,5 книги".</summary>
    public static TheoryData<string, string, string> AfterOf => new()
    {
        { "Book", "книги", "книг" }, { "Page", "сторінки", "сторінок" }, { "Day", "дня", "днів" },
        { "Minute", "хвилини", "хвилин" }, { "Session", "сеансу", "сеансів" }, { "Quote", "цитати", "цитат" },
    };

    /// <summary>After a verb only one of a thing is said otherwise, and only by the feminine ones.</summary>
    public static TheoryData<string, string> AfterVerb => new()
    {
        { "Book", "книгу" }, { "Page", "сторінку" }, { "Day", "день" }, { "Minute", "хвилину" }, { "Session", "сеанс" }, { "Quote", "цитату" },
    };

    private static Noun Of(string noun) => (Noun)typeof(Noun).GetField(noun)!.GetValue(null)!;

    [Theory, MemberData(nameof(Alone))]
    public void A_noun_goes_by_the_number_beside_it(string noun, string[] forms) =>
        Assert.Equal(forms, Numbers.Select(Of(noun).For));

    [Theory, MemberData(nameof(AfterOf))]
    public void After_of_only_one_and_a_part_of_one_are_singular(string noun, string one, string many) =>
        Assert.Equal(Numbers.Select(number => number is 1 or 21 or 121 or 12.5m ? one : many), Numbers.Select(Of(noun).Of));

    [Theory, MemberData(nameof(AfterVerb))]
    public void After_a_verb_one_is_its_object(string noun, string one) =>
        Assert.Equal(Numbers.Select(number => number is 1 or 21 or 121 ? one : Of(noun).For(number)), Numbers.Select(Of(noun).After));

    [Fact]
    public void Numbers_have_a_comma_and_their_thousands_apart()
    {
        Assert.Equal("12,5", Figures.Trim(12.5m));
        Assert.Equal("10\u00a0886", Figures.Whole(10886));
        Assert.Equal("12,5 сторінки", Figures.Much(12.5m, "Pages"));
        Assert.Equal("46,1%", Figures.Much(46.1m, "Percentage"));
        Assert.Equal("12,25", Figures.InField(12.25m));
    }

    [Fact]
    public void Counts_are_said_in_the_sentences_they_are_in()
    {
        Assert.Equal("224 з 351 сторінки", ProgressWords.PagesReadOf(224, 351));
        Assert.Equal("224 з 352 сторінок", ProgressWords.PagesReadOf(224, 352));
        Assert.Equal(["сторінка залишилася", "сторінки залишилися", "сторінок залишилося"], new decimal[] { 1, 3, 127 }.Select(ProgressWords.PagesLeft));
        Assert.Equal("Записати 21 сторінку", LogWords.Log(21, "Pages"));
        Assert.Equal("Імпортувати 1 книгу", ImportWords.Import(1));
        Assert.Equal("Близько 5 хвилин · цю сторінку можна залишити", ImportWords.About(5));
        Assert.Equal(["Відкрити цитату", "Відкрити обидві цитати", "Усі 3 цитати", "Усі 7 цитат", "Усі цитати (21)"], new[] { 1, 2, 3, 7, 21 }.Select(QuoteWords.OpenAll));
    }

    [Fact]
    public void Days_and_times_are_said_as_they_are_in_a_sentence()
    {
        var day = new DateOnly(2026, 12, 25);

        Assert.Equal("25 груд.", Dates.Short(day));
        Assert.Equal("25 груд. 2026", Dates.WithYear(day));
        Assert.Equal("25 грудня", Dates.Long(day));
        Assert.Equal("Грудень", Dates.Month(12));
        Assert.Equal(("П’ятниця", "п’ятниця", "Пт"), (Dates.Weekday(day.DayOfWeek), Dates.WeekdayWithin(day.DayOfWeek), Dates.ShortWeekday(day.DayOfWeek)));
        Assert.Equal(("у вівторок", "в неділю"), (Ukrainian.On(DayOfWeek.Tuesday), Ukrainian.On(DayOfWeek.Sunday)));
        Assert.Equal(("о 12:44", "об 11:20"), (Ukrainian.At(new(2026, 1, 1, 12, 44, 0)), Ukrainian.At(new(2026, 1, 1, 11, 20, 0))));
        Assert.Equal("Востаннє сьогодні об 11:20", DeviceWords.LastUsedToday(new(2026, 1, 1, 11, 20, 0)));
    }

    /// <summary>Each genre a shelf can be given, or a new one would be shown in English.</summary>
    [Fact]
    public void Every_genre_is_translated()
    {
        var source = File.ReadAllText(Path.Combine(Root(), "src", "ReadingTracker.Web", "Services", "Genre.cs"));
        var genres = GenreName().Matches(source).Select(match => match.Groups[1].Value).Distinct().ToList();

        Assert.True(genres.Count > 20, $"only {genres.Count} genres were found in Genre.cs");
        Assert.All(genres, genre => Assert.Matches(@"\p{IsCyrillic}", GenreWords.Of(genre)));
    }

    [Theory]
    [InlineData("1 з ваших 2 книг. Стільки ж має класика.", "Fantasy", "Classics")]
    [InlineData("1 з ваших 3 книг. Стільки ж мають класика і поезія.", "Fantasy", "Classics", "Poetry")]
    public void One_genre_with_as_many_books_has_them_and_two_have(string said, params string[] genres)
    {
        var finished = genres.Select(genre => new LibraryEntry(
            Guid.NewGuid(), Guid.NewGuid(), "Finished", "Pages", DateTimeOffset.UnixEpoch, new DateOnly(2026, 3, 1), null, null,
            new BookDetails(genre, [], null, null, null, [genre]), null, null));
        var year = ReadingYear.From(2026, new ReadingSpan([], []), new DateOnly(2026, 9, 28), TimeZoneInfo.Utc);

        var words = StoryWords.Of(StoryCard.Genres, new YearStory(year, finished.ToList(), null)).Says;

        // Which of them comes first is the story's affair.
        Assert.Equal(said.Split(". ")[0], words.Split(". ")[0]);
        Assert.Matches(genres.Length == 2 ? @"Стільки ж має \w+\.$" : @"Стільки ж мають \w+ і \w+\.$", words);
    }

    /// <summary>Every text that needs nothing to be said, in both languages: none is empty, and none was given the English twice.</summary>
    [Fact]
    public void Nothing_is_left_in_English()
    {
        // Said alike in both, or for a developer and in English on purpose.
        string[] alike = ["SearchWords.Isbn", "SignInWords.Dev", "SignInWords.SwitchedOff"];
        var texts = typeof(CommonWords).Assembly.GetTypes()
            .Where(type => type.Namespace == "ReadingTracker.Web.Words" && type.Name.EndsWith("Words", StringComparison.Ordinal))
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Static))
            .Where(text => text.PropertyType == typeof(string) && !alike.Contains($"{text.DeclaringType!.Name}.{text.Name}"))
            .ToList();

        Assert.True(texts.Count > 200, $"only {texts.Count} texts were found");
        Assert.All(texts, text => Assert.True(
            HasCyrillic().IsMatch((string)text.GetValue(null)!),
            $"{text.DeclaringType!.Name}.{text.Name} is \"{text.GetValue(null)}\" in Ukrainian"));

        Spoken.Switch(Language.English);
        Assert.All(texts, text => Assert.False(
            HasCyrillic().IsMatch((string)text.GetValue(null)!),
            $"{text.DeclaringType!.Name}.{text.Name} is \"{text.GetValue(null)}\" in English"));
    }

    [Fact]
    public void The_apostrophe_and_the_quotation_marks_are_Ukrainian_ones()
    {
        Assert.Equal("«Emma»", SearchWords.Quoted("Emma"));
        Assert.Equal("Олена рекомендує «Emma»", ShareWords.LinkTitle("Олена", "Emma"));
        Assert.DoesNotContain('\'', DeviceWords.Syncing);
    }

    private static string Root()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (at is not null && !Directory.Exists(Path.Combine(at.FullName, "src", "ReadingTracker.Web")))
        {
            at = at.Parent;
        }

        return at?.FullName ?? throw new DirectoryNotFoundException("The repository is not above the tests.");
    }

    [GeneratedRegex(@"\p{IsCyrillic}")]
    private static partial Regex HasCyrillic();

    [GeneratedRegex("""new\("([^"]+)", \d""")]
    private static partial Regex GenreName();
}
