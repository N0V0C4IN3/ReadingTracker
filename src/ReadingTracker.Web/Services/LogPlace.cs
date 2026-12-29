namespace ReadingTracker.Web.Services;

/// <summary>
/// How much the reader said they read, in the unit they said it in: to a place in the book, starting
/// from <paramref name="From"/>, or as a plain number, which is from nothing.
/// </summary>
public sealed record Said(decimal Value, string Unit, decimal From = 0)
{
    public decimal Gain => Value - From;
}

/// <summary>
/// The place an open Log reading form stands at: what the reader said, put in the unit the book is
/// tracked by now. That unit can change while the form is open (Track by is in it), so what was said
/// is kept as it was said and only ever read in another unit, never overwritten with it: from pages to
/// percent and back comes to the very same page.
/// </summary>
public sealed record LogPlace(string Unit, int? PageCount, AmountRead Read, Said? Said)
{
    private const string Percentage = "Percentage";

    private bool Pages => Unit != Percentage;

    /// <summary>What can be slid along, or null when how much was read is said as a number (<see cref="StopRange.For"/>).</summary>
    public StopRange? Range { get; } = StopRange.For(Unit, PageCount, Read);

    /// <summary>Where the slider stands.</summary>
    public int Stop
    {
        get
        {
            if (Range is not { } range)
            {
                return 0;
            }

            if (Said is null || InUnit is not { } place)
            {
                return range.Read;
            }

            // Some reading stays some reading: a page is not rounded away to nothing to log because the
            // book is now in percent, nor a place short of the end up to the end.
            var least = Said.Unit != Unit && Said.Gain > 0 && place < range.Total
                ? Math.Min(range.Read + 1, range.Total - 1)
                : range.Read;

            return Math.Clamp((int)decimal.Floor(place), least, range.Total);
        }
    }

    /// <summary>The number in the plain field of a book with nothing to slide along.</summary>
    public decimal? Typed => InUnit;

    /// <summary>How much that is, as the form and its button say it.</summary>
    public decimal Amount => Range is { } range ? Stop - range.Read : Typed ?? 0;

    /// <summary>
    /// The amount to log. A book in percent whose reader said a page is logged to that page, to a tenth of a
    /// percent (ADR-0010 keeps an amount as it was logged), and a stop at the end is the whole of what was left.
    /// </summary>
    public decimal ToLog
    {
        get
        {
            if (Range is not { } range || Amount <= 0)
            {
                return Amount;
            }

            if (Stop == range.Total)
            {
                return Read is AmountRead.InPercent percent && !Pages ? 100 - percent.Exact : Amount;
            }

            return !Pages && Said is { } said && said.Unit != Unit && PageCount is > 0 and { } pages
                ? Math.Max(0.1m, Math.Round(said.Gain / pages * 100, 1, MidpointRounding.AwayFromZero))
                : Amount;
        }
    }

    /// <summary>The slider moved to a stop, or nudged to it.</summary>
    public Said SlidTo(int stop) => new(Range?.Clamp(stop) ?? stop, Unit, Range?.Read ?? 0);

    /// <summary>"36 pages", "1 page", "12%".</summary>
    public static string Much(decimal amount, string unit) =>
        unit == Percentage ? $"{Figures.Trim(amount)}%" : $"{Figures.Trim(amount)} {(amount == 1 ? "page" : "pages")}";

    /// <summary>
    /// What the form's button says: what it will log, and on a phone, where the button is as wide as the
    /// sheet, what to do first while there is nothing to.
    /// </summary>
    public string Asks(bool phone) =>
        Amount > 0 || !phone ? $"Log {Much(Amount, Unit)}"
        : Range is null ? "Say how much you read"
        : "Slide to where you stopped";

    /// <summary>What was said, in the unit the book is in. Null when no page count is there to put it in it with.</summary>
    private decimal? InUnit => Said switch
    {
        null => null,
        { } said when said.Unit == Unit => said.Value,
        { } said when PageCount is > 0 and { } pages => Pages
            ? HeldOff(said.Value * pages / 100, pages)
            : HeldOff(said.Value / pages * 100, 100),
        _ => null,
    };

    /// <summary>Whole, as Library rounds a percent: the end is the whole book and nothing less, and none of it is nothing read.</summary>
    private static decimal HeldOff(decimal value, int end) =>
        value <= 0 ? 0
        : value >= end ? end
        : Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 1, Math.Max(1, end - 1));
}
