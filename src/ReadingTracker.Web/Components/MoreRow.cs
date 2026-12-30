using Microsoft.AspNetCore.Components;

namespace ReadingTracker.Web.Components;

/// <summary>One thing a <see cref="MoreMenu"/> offers.</summary>
/// <param name="Under">What it does, in a line beneath, when the words alone do not say.</param>
/// <param name="Danger">It takes something away, and is in the danger colour.</param>
public sealed record MoreRow(string Words, EventCallback Picked, string? Under = null, bool Danger = false);
