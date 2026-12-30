namespace ReadingTracker.Web.Services;

/// <summary>
/// The colour a book in hand has got to: its figure, bar and Log reading go from the shelf's green to
/// the amber of a finished book as it goes on (--warmth, on a card). The welcome page's line passes
/// through the same five.
/// </summary>
public static class Warmth
{
    /// <summary>The colour at <paramref name="percent"/>; an amount no percent is known for has the first.</summary>
    public static string Of(decimal? percent) => percent switch
    {
        null or < 20 => "#8ec5a4",
        < 45 => "#a6cb92",
        < 65 => "#b7cc86",
        < 80 => "#c8cc7a",
        _ => "#e4c65f",
    };
}
