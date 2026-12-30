using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Components;

/// <summary>
/// What the welcome page's cards show: the app's own cards, for a reader who does not exist. Made
/// here and sent nowhere. Dates are taken from today, so the page never looks left behind.
/// </summary>
public static class WelcomeSamples
{
    private static readonly Guid Id = new("00000000-0000-0000-0000-000000000333");

    /// <summary>Put on the shelf today, and not begun.</summary>
    public static LibraryEntry Wanted { get; } = new(
        Id, Id, "WantToRead", "Pages", DateTimeOffset.Now, null, null, 231,
        new BookDetails("Piranesi", ["Susanna Clarke"], null, "/covers/15268930-M.jpg", 231), null, null);

    /// <summary>What Library would answer to a status picked: a finished book has its day, and no other does.</summary>
    public static LibraryEntry WithStatus(LibraryEntry entry, string status) => entry with
    {
        Status = status,
        FinishedOn = status == "Finished" ? DateOnly.FromDateTime(DateTime.Today) : null,
    };

    /// <summary>A book being read: how long it is, how far its reader had got, and where the slider stands.</summary>
    public static class Logging
    {
        public const string Title = "Pachinko";
        public const int Pages = 490;
        public const int StoppedAt = 186;

        public static AmountRead Read { get; } = AmountRead.Of(new Progress(152, "Pages", 31));
    }

    public static QuoteView Quote => new(
        Id, "sample", "I ought to be thy Adam, but I am rather the fallen angel.",
        WelcomeWords.SampleNote, 46.1m, WelcomeWords.SampleChapter, Loaded.AddDays(-5));

    /// <summary>Used a little while ago, and today whatever the hour: just past midnight, a minute ago is yesterday.</summary>
    public static Device Reader => LastUsedToday(Loaded);

    private static readonly DateTimeOffset Loaded = DateTimeOffset.Now;

    /// <summary>Forty minutes ago, or at midnight when today is not that old.</summary>
    public static Device LastUsedToday(DateTimeOffset now) => new(
        Id, WelcomeWords.SampleDevice, now.AddDays(-120), now - TimeSpan.FromTicks(Math.Min(TimeSpan.FromMinutes(40).Ticks, now.TimeOfDay.Ticks)));

    /// <summary>
    /// 231 days read out of 361, whatever day it really is: a year that followed the calendar would be a
    /// tile of three dots, "out of 3", on the third of January. The tile names no date, so none goes stale.
    /// </summary>
    public static YearStory Year { get; } = MakeYear(read: 231, of: 361);

    private static YearStory MakeYear(int read, int of)
    {
        var first = new DateOnly(2026, 1, 1);

        // Scattered as days are, and the same way each time.
        var days = Enumerable.Range(0, of).OrderBy(day => (day * 7919L + day * day * 31L) % 1009).ThenBy(day => day).Take(read);
        var sessions = days
            .Select(day => new SessionInPages(Id, new DateTimeOffset(first.AddDays(day).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), 24, null, false))
            .ToList();
        var year = ReadingYear.From(first.Year, new ReadingSpan([new ReadBook(Id, "Piranesi")], sessions), first.AddDays(of - 1), TimeZoneInfo.Utc);

        return new YearStory(year, [Wanted], null);
    }
}
