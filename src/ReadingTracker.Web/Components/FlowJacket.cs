using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Components;

/// <summary>
/// A jacket in a cover flow (FlowStage): who it is, what the drawn jacket says, the photograph laid
/// over it if there is one, and which of the stylesheet's drawn jackets it is (cover--0 to 5). The
/// photograph's address is from the site's root or whole: the stylesheet reads it from its own folder.
/// </summary>
public sealed record FlowJacket(string Key, string? Named, string Author, string? Cover, int Tone)
{
    public string Title => Named ?? BookWords.ABook;

    /// <summary>The photograph again, for the stylesheet: the book's spine is coloured from it.</summary>
    public string? CoverStyle { get; } = Cover is { } cover ? $"--art:{CoverCss.Url(cover)}" : null;

    /// <summary>How many jacket designs the stylesheet draws.</summary>
    public const int Tones = 6;
}
