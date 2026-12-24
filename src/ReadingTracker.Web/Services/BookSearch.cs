namespace ReadingTracker.Web.Services;

/// <summary>What the boxes that search the library share: the shelf's, a phone's search window and Settings'.</summary>
public static class BookSearch
{
    /// <summary>
    /// The most Catalog will search for, so a box stops where Catalog would refuse rather
    /// than letting a reader type past it and be told afterwards. KEEP IN STEP with Catalog's
    /// SearchWindow.MaxQueryLength: this application does not reference Catalog's code.
    /// </summary>
    public const int MaxQueryLength = 200;
}
