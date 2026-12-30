using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public class DeviceDatesTests
{
    private static readonly DateTime Today = new(2026, 12, 29, 9, 30, 0, DateTimeKind.Local);

    [Fact]
    public void One_used_today_says_the_hour() =>
        Assert.Equal("Last used today at 00:22", DeviceDates.LastUsed(UsedAt(new(2026, 12, 29, 0, 22, 0, DateTimeKind.Local)), Today));

    [Fact]
    public void One_used_yesterday_says_the_day_however_few_hours_ago() =>
        Assert.Equal("Last used 28 Dec 2026", DeviceDates.LastUsed(UsedAt(new(2026, 12, 28, 23, 59, 0, DateTimeKind.Local)), Today));

    [Fact]
    public void One_never_used_has_no_last_use() =>
        Assert.Null(DeviceDates.LastUsed(UsedAt(null), Today));

    [Fact]
    public void When_it_was_added_is_a_day() =>
        Assert.Equal("20 Sep 2026", DeviceDates.Added(UsedAt(null)));

    private static Device UsedAt(DateTime? used) =>
        new(Guid.NewGuid(), "Kindle", new DateTimeOffset(new DateTime(2026, 9, 20, 12, 0, 0, DateTimeKind.Local)), used is { } at ? new DateTimeOffset(at) : null);
}
