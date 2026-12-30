using Microsoft.JSInterop;

namespace ReadingTracker.Web.Services;

/// <summary>
/// The language of this browser's reader: what they picked before, or else the first of the browser's
/// own that the site speaks. index.html works it out before anything is drawn, the loading screen
/// included, and remembers a pick; signing out does not forget it.
/// </summary>
public sealed class ChosenLanguage(IJSRuntime jsRuntime)
{
    /// <summary>Before the first component is drawn: the page is already in the language, so the app follows it.</summary>
    public async Task FollowPageAsync()
    {
        try
        {
            Spoken.Switch(Of(await jsRuntime.InvokeAsync<string>("readingTracker.language")));
        }
        catch (JSException)
        {
            // The app starts in English rather than not at all.
        }
    }

    /// <summary>
    /// The page first, so that what is drawn again by it (its quotation marks, js/words.js) agrees. Told
    /// synchronously, as <see cref="MatchedMedia"/> asks: within the tap, everything is drawn again in
    /// one go, where after an await each component would be drawn on its own.
    /// </summary>
    public void Pick(Language language)
    {
        ((IJSInProcessRuntime)jsRuntime).InvokeVoid("readingTracker.speak", Spoken.Code(language));
        Spoken.Switch(language);
    }

    private static Language Of(string code) => code == Spoken.Code(Language.Ukrainian) ? Language.Ukrainian : Language.English;
}
