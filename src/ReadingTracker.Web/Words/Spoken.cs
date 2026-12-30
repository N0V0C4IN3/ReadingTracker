using System.Runtime.CompilerServices;

namespace ReadingTracker.Web.Words;

/// <summary>
/// The language the page is in, and what makes a page already drawn say itself again in another
/// (ADR-0023). Static, as the words are: a tab has one reader.
/// </summary>
public static class Spoken
{
    // Held weakly, so that a component need not say when it goes: most would forget to, and one that
    // is gone draws nothing when asked (the renderer drops the request).
    private static readonly ConditionalWeakTable<SpokenComponent, object?> Drawn = [];

    public static Language Now { get; private set; } = Language.English;

    /// <summary>
    /// A text in the language the page is in. Every text is written with both, side by side, so one
    /// that has only one of them does not compile.
    /// </summary>
    public static T Say<T>(T english, T ukrainian) => Now == Language.Ukrainian ? ukrainian : english;

    /// <summary>As <c>&lt;html lang&gt;</c>, a <c>lang</c> attribute and the browser's own list have it.</summary>
    public static string Code(Language language) => language == Language.Ukrainian ? "uk" : "en";

    /// <summary>
    /// Changes the language of everything on the page, where it stands: an open menu stays open, and
    /// what is half typed stays typed.
    /// </summary>
    public static void Switch(Language to)
    {
        if (to == Now)
        {
            return;
        }

        Now = to;

        // A copy: drawing one makes others.
        foreach (var (component, _) in Drawn.ToList())
        {
            component.SayAgain();
        }
    }

    internal static void Heard(SpokenComponent component) => Drawn.TryAdd(component, null);
}
