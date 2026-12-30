namespace ReadingTracker.Library.Entries;

/// <summary>One ReadingSession as days are worked out from it: when, how long, and how many pages.</summary>
/// <param name="Pages">Zero for percent of a Book whose length nobody knows.</param>
/// <param name="FromDevice">
/// Whether a device timed it. A session typed in is stamped at the reader's midnight, because they
/// are asked only for the day, so its time of day says nothing about what it overlapped. Nor does
/// a device's once it has been corrected onto another day, which stamps it the same way.
/// </param>
public sealed record Stretch(DateTimeOffset From, int Minutes, decimal Pages, bool FromDevice);

/// <summary>
/// A reader's ReadingSessions as days in their own timezone, midnight to midnight, up to and
/// including today. A session that runs past midnight is shared between its days by the time spent
/// in each, and time two devices both reported is counted once.
/// </summary>
public sealed class ReadingByDay
{
    /// <summary>
    /// The most of one session that is shared out: a week, so a whole audiobook logged at once keeps
    /// its hours. Nothing checks a duration when it is logged, and
    /// walking one that claims to have lasted centuries, a day at a time, would hold up everyone.
    /// </summary>
    private const int LongestMinutes = 7 * 24 * 60;

    /// <summary>Before this a date is a mistake, and near the first one there is, sums on it fail.</summary>
    private static readonly DateTimeOffset Earliest = new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly Dictionary<DateOnly, (int Minutes, decimal Pages)> _days = [];
    private readonly TimeZoneInfo _zone;

    public ReadingByDay(IEnumerable<Stretch> stretches, DateTimeOffset now, TimeZoneInfo zone)
    {
        _zone = zone;
        Today = DayOf(now);

        var coveredUntil = DateTimeOffset.MinValue;

        foreach (var stretch in stretches
            .Where(stretch => stretch.From >= Earliest && stretch.From < now.AddDays(1))
            .OrderBy(stretch => stretch.From))
        {
            var end = stretch.From.AddMinutes(Math.Clamp(stretch.Minutes, 0, LongestMinutes));
            var timed = stretch.FromDevice && stretch.From != StartOf(DayOf(stretch.From));

            // Held to what can be shown before it is shared out: sums on an amount without limit fail.
            foreach (var (day, pages) in Share(stretch.From, end, Math.Min(stretch.Pages, int.MaxValue)))
            {
                // Added even when it comes to nothing: the day was read on, which a Streak counts.
                Add(day, 0, pages);
            }

            // In order of starting, so whatever an earlier device session already covered is the
            // front of this one.
            var from = timed && coveredUntil > stretch.From ? coveredUntil : stretch.From;

            if (end > from)
            {
                foreach (var (day, minutes) in Share(from, end, Math.Round((decimal)(end - from).TotalMinutes, MidpointRounding.AwayFromZero)))
                {
                    Add(day, (int)minutes, 0m);
                }
            }

            if (timed && end > coveredUntil)
            {
                coveredUntil = end;
            }
        }
    }

    public DateOnly Today { get; }

    public int MinutesOn(DateOnly day) => _days.GetValueOrDefault(day).Minutes;

    public int PagesOn(DateOnly day) =>
        UnitConversion.WholePages(_days.GetValueOrDefault(day).Pages);

    /// <summary>The Streak going now: from today, or from yesterday while today is unread.</summary>
    public int CurrentStreak
    {
        get
        {
            var day = _days.ContainsKey(Today) ? Today : Today.AddDays(-1);
            var length = 0;

            for (; _days.ContainsKey(day); day = day.AddDays(-1))
            {
                length++;
            }

            return length;
        }
    }

    /// <summary>The longest Streak there has ever been.</summary>
    public int BestStreak
    {
        get
        {
            var (best, length, previous) = (0, 0, DateOnly.MinValue);

            foreach (var day in _days.Keys.Order())
            {
                length = length > 0 && day == previous.AddDays(1) ? length + 1 : 1;
                best = Math.Max(best, length);
                previous = day;
            }

            return best;
        }
    }

    private void Add(DateOnly day, int minutes, decimal pages)
    {
        var sofar = _days.GetValueOrDefault(day);
        _days[day] = (sofar.Minutes + minutes, sofar.Pages + pages);
    }

    /// <summary>
    /// <paramref name="amount"/> shared between the days from one instant to another, by the time
    /// in each. Cut at whole numbers, with whatever is left going to the last day, so the shares
    /// always add up to the amount. Days after today are left out.
    /// </summary>
    private IEnumerable<(DateOnly Day, decimal Amount)> Share(DateTimeOffset from, DateTimeOffset to, decimal amount)
    {
        var shared = 0m;

        for (var day = DayOf(from); day <= Today; day = day.AddDays(1))
        {
            var midnight = StartOf(day.AddDays(1));

            if (to <= midnight)
            {
                yield return (day, amount - shared);
                yield break;
            }

            var sofar = Math.Round(amount * (midnight - from).Ticks / (to - from).Ticks, MidpointRounding.AwayFromZero);
            yield return (day, sofar - shared);
            shared = sofar;
        }
    }

    private DateOnly DayOf(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, _zone).DateTime);

    /// <summary>The instant a day begins. Where the clocks change at midnight, that is the first moment there is.</summary>
    private DateTimeOffset StartOf(DateOnly day)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);

        while (_zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(15);
        }

        var offset = _zone.IsAmbiguousTime(local)
            ? _zone.GetAmbiguousTimeOffsets(local).Max()
            : _zone.GetUtcOffset(local);

        return new DateTimeOffset(local, offset);
    }
}
