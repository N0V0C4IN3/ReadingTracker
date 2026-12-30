namespace ReadingTracker.Web.Services;

/// <summary>When a device was added and last used, in words and in the reader's own time.</summary>
public static class DeviceDates
{
    /// <summary>
    /// "Last used today at 20:51", or "Last used 20 Sep 2026"; null for one never used. Today gets the
    /// hour, because that is the difference between a device that just reported and one that reported
    /// this morning; any other day, the day is enough.
    /// </summary>
    public static string? LastUsed(Device device, DateTime today) =>
        device.LastUsedAt?.LocalDateTime is not { } used ? null
        : used.Date == today.Date ? DeviceWords.LastUsedToday(used)
        : DeviceWords.LastUsed(Dates.WithYear(used));

    /// <summary>"20 Sep 2026".</summary>
    public static string Added(Device device) => Dates.WithYear(device.CreatedAt.LocalDateTime);
}
