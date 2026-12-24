using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>Where a book stands, in a line, as the phone's search window says it of each one.</summary>
public sealed class StandingTests
{
    [Fact]
    public void A_book_being_read_says_how_far_through_it_is() =>
        Assert.Equal("Reading · 42%", ReadingStatuses.Standing(Entry("Reading", LibrarySays.Pages(126, 42))));

    [Fact]
    public void One_of_unknown_length_says_only_that_it_is_being_read() =>
        Assert.Equal("Reading", ReadingStatuses.Standing(Entry("Reading", LibrarySays.Pages(126, null))));

    [Fact]
    public void One_not_begun_says_nothing_of_how_far() =>
        Assert.Equal("Reading", ReadingStatuses.Standing(Entry("Reading", LibrarySays.Nothing)));

    [Theory]
    [InlineData("Finished", "Finished")]
    [InlineData("OnHold", "On hold")]
    [InlineData("WantToRead", "Want to read")]
    public void Any_other_status_is_the_whole_of_it(string status, string said) =>
        Assert.Equal(said, ReadingStatuses.Standing(Entry(status, LibrarySays.Percent(60, 60))));

    private static LibraryEntry Entry(string status, Progress? progress) =>
        new(Guid.NewGuid(), Guid.NewGuid(), status, "Pages", DateTimeOffset.UtcNow, null, null, null, null, progress, null);
}
