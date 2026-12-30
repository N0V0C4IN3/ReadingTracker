namespace ReadingTracker.Web.Services;

/// <summary>
/// A History day as the reader is restating it: how much, on which day and for how long, starting from
/// what is on the record. The phone's sheet and the wide row are the same correction in two shapes.
/// </summary>
public sealed class StatedDay
{
    private readonly SessionDay _was;

    public StatedDay(SessionDay day, string unit)
    {
        _was = day;
        Unit = unit;
        // Its total in the reader's unit where that can be said. Where it cannot there is no honest
        // number to start from, and they say afresh how much they read.
        Amount = unit == "Pages" ? day.Pages : day.Pages is null ? day.Percent : null;
        On = day.Day;
        Minutes = day.Minutes;
    }

    public string Unit { get; }

    public decimal? Amount { get; set; }

    public DateOnly On { get; set; }

    public int? Minutes { get; set; }

    /// <summary>
    /// Something read, and not on a day to come: a date field lets one be typed whatever its max says. A
    /// day already on the record as one, from a clock set ahead, can still be corrected.
    /// </summary>
    public bool CanSave => Amount > 0 && (On <= DateOnly.FromDateTime(DateTime.Now) || On == _was.Day);

    /// <summary>"Save 5 pages"; with no amount yet, only "Save".</summary>
    public string Asks => Amount is > 0 and { } amount ? LogWords.SaveMuch(amount, Unit) : CommonWords.Save;

    public IReadOnlyList<Guid> Replaces => _was.Sessions.Select(session => session.Id).ToList();

    public NewSession ToSession() => new(Amount ?? 0, Midnight(On), Minutes is > 0 ? Minutes : null);

    /// <summary>
    /// A day as Library is told it: a local-midnight instant with its offset, so "Tuesday" stays Tuesday
    /// rather than sliding a day for readers west of UTC.
    /// </summary>
    public static DateTimeOffset Midnight(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(midnight, TimeZoneInfo.Local.GetUtcOffset(midnight));
    }
}
