using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>Which kind of reader a year shows: each type's mark, the one that wins, and the words for it.</summary>
public class ReaderKindTests
{
    private static readonly Guid Dune = Guid.NewGuid();
    private static readonly Guid Piranesi = Guid.NewGuid();
    private static readonly Guid Circe = Guid.NewGuid();
    private static readonly DateOnly NewYear = new(2026, 1, 1);

    /// <summary>A year up to its <paramref name="days"/>th day; <paramref name="read"/> says what was read on each, counted from 0.</summary>
    private static ReadingYear Year(int days, Func<DateOnly, int, IEnumerable<(Guid Book, decimal? Pages)>> read) =>
        ReadingYear.From(
            2026,
            new ReadingSpan(
                [new(Dune, "Dune"), new(Piranesi, "Piranesi"), new(Circe, "Circe")],
                [.. Enumerable.Range(0, days).SelectMany(n => read(NewYear.AddDays(n), n).Select(book =>
                    new SessionInPages(book.Book, new DateTimeOffset(NewYear.AddDays(n), new TimeOnly(12, 0), TimeSpan.Zero), book.Pages, null, false)))]),
            NewYear.AddDays(days - 1),
            TimeZoneInfo.Utc);

    private static bool Weekend(DateOnly day) => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>One of three books in turn, so that no one book stands out.</summary>
    private static Guid Turn(int n) => new[] { Dune, Piranesi, Circe }[n / 2 % 3];

    [Fact]
    public void Pages_at_the_weekend_make_a_weekender()
    {
        var year = Year(70, (day, n) => Weekend(day) ? [(Turn(n), 60)] : n % 2 == 0 ? [(Turn(n), 20)] : []);
        var kind = ReaderKind.Of(year)!;

        Assert.Equal(ReaderType.Weekender, kind.Type);
        Assert.EndsWith("Saturday or Sunday", kind.Reasons[0].Of);
        Assert.Contains("at least 40% of the pages they log", kind.Meaning);
        Assert.True(kind.ShowsIn(year.Days.Values.First(day => Weekend(day.Date))));
        Assert.False(kind.ShowsIn(year.Days.Values.First(day => !Weekend(day.Date))));
    }

    [Fact]
    public void Four_days_in_five_make_a_daily_reader()
    {
        var kind = ReaderKind.Of(Year(100, (_, n) => n % 5 == 0 ? [] : [(Turn(n), 20)]))!;

        Assert.Equal(ReaderType.DailyReader, kind.Type);
        Assert.Equal(new KindReason("80%", "of days with some reading, 80 of 100"), kind.Reasons[0]);
        Assert.Equal("Somebody who reads nearly every day: on at least 80% of the days in the year.", kind.Meaning);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1.0)]
    public void A_year_of_unknown_pages_or_single_ones_is_worded_as_one(double? pages)
    {
        var steady = ReaderKind.Of(Year(100, (_, n) => n % 4 == 0 ? [(Turn(n), (decimal?)pages)] : []))!;

        Assert.Equal(pages is null ? new("1", "day in a row, your longest") : new KindReason("1", "page on a day you read"), steady.Reasons[2]);
    }

    [Fact]
    public void Two_books_a_day_make_a_juggler()
    {
        var year = Year(100, (_, n) => n % 2 == 1 ? [] : n % 4 == 0 ? [(Dune, 20), (Piranesi, 20)] : [(Circe, 40)]);
        var kind = ReaderKind.Of(year)!;

        Assert.Equal(ReaderType.Juggler, kind.Type);
        Assert.Equal("50%", kind.Reasons[0].Figure);
        Assert.All(year.Days.Values, day => Assert.Equal(day.Books.Count == 2, kind.ShowsIn(day)));
    }

    [Fact]
    public void One_book_over_everything_makes_a_deep_diver()
    {
        var kind = ReaderKind.Of(Year(100, (_, n) => n % 2 == 1 ? [] : [(n % 20 == 0 ? Circe : Dune, 20)]))!;

        Assert.Equal(ReaderType.DeepDiver, kind.Type);
        Assert.Equal(new KindReason("90%", "of the pages you logged were from Dune"), kind.Reasons[0]);
        Assert.Equal("days with Dune", kind.Rays);
    }

    [Fact]
    public void Nothing_standing_out_makes_a_steady_hand()
    {
        Assert.Equal(ReaderType.SteadyHand, ReaderKind.Of(Year(100, (_, n) => n % 2 == 1 ? [] : [(Turn(n), 20)]))!.Type);
    }

    [Fact]
    public void The_one_furthest_past_its_mark_wins()
    {
        // Every day read (1.25 past its mark) with two books on all of them (2.86 past its own).
        Assert.Equal(ReaderType.Juggler, ReaderKind.Of(Year(50, (_, _) => [(Dune, 20), (Piranesi, 20)]))!.Type);
        // Every day read, all of it one book: 1.33 past beats 1.25.
        Assert.Equal(ReaderType.DeepDiver, ReaderKind.Of(Year(50, (_, _) => [(Dune, 20)]))!.Type);
    }

    [Fact]
    public void A_few_days_say_nothing_yet()
    {
        Assert.Null(ReaderKind.Of(Year(ReaderKind.FewestDays - 1, (_, _) => [(Dune, 20)])));
        Assert.NotNull(ReaderKind.Of(Year(ReaderKind.FewestDays, (_, _) => [(Dune, 20)])));
    }

    [Fact]
    public void Reading_in_unknown_pages_is_judged_by_its_days()
    {
        Assert.Equal(ReaderType.DailyReader, ReaderKind.Of(Year(20, (_, _) => [(Dune, null)]))!.Type);
        Assert.Equal(ReaderType.SteadyHand, ReaderKind.Of(Year(40, (_, n) => n % 2 == 0 ? [(Dune, null)] : []))!.Type);
    }
}
