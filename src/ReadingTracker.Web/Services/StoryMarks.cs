using System.Globalization;
using System.Text;

namespace ReadingTracker.Web.Services;

/// <summary>
/// A year's days as js/story.js draws them, for the story's two pictures with a mark for each: the
/// dots of Every day and the rays of the burst.
///
/// The browser draws them, from one short string, because .NET here is interpreted: building the
/// same few hundred marks as elements or as markup held a phone's screen for over half a second,
/// just as the card was arriving. The browser's own script does it in a few milliseconds. It
/// reads the string off the element (data-marks) rather than being handed it: the first call to
/// JavaScript with a kind of argument not passed before costs a phone a noticeable wait, too.
/// </summary>
public static class StoryMarks
{
    /// <summary>
    /// The days so far from 1 January, split by commas. A day not read is empty; a day read is its
    /// pages in tenths, then "?" when some of its pages are unknown, then "*" when it is one of
    /// the days that make the reader their kind: ",590,34?*,".
    /// </summary>
    public static string Of(ReadingYear year, ReaderKind? kind)
    {
        var days = new StringBuilder(year.DaysSoFar * 5);
        var first = new DateOnly(year.Year, 1, 1);

        for (var n = 0; n < year.DaysSoFar; n++)
        {
            if (n > 0)
            {
                days.Append(',');
            }

            if (year.Days.GetValueOrDefault(first.AddDays(n)) is { } read)
            {
                // Never 0 for a day with something of a page read: 0 is a day with none known.
                days.Append((read.Pages > 0 ? Math.Max(1, (int)Math.Round(read.Pages * 10)) : 0).ToString(CultureInfo.InvariantCulture));

                if (read.SomePagesUnknown)
                {
                    days.Append('?');
                }

                if (kind?.ShowsIn(read) is true)
                {
                    days.Append('*');
                }
            }
        }

        return days.ToString();
    }
}
