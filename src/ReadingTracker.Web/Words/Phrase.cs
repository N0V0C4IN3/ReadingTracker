namespace ReadingTracker.Web.Words;

/// <summary>
/// A sentence with one part of it set apart, as a link or in bold: "Your session has ended. [Sign in
/// again] to add books." One text, so that each language puts the part where it belongs. Drawn by
/// Components/Marked.razor.
/// </summary>
public readonly record struct Phrase(string Before, string Part, string After = "");
