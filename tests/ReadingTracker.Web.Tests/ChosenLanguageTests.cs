using Microsoft.JSInterop;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>The app takes its language from the page, which index.html set before anything was drawn, and tells the page of another.</summary>
[Collection(nameof(SpokenTests))]
public sealed class ChosenLanguageTests : IDisposable
{
    public void Dispose() => Spoken.Switch(Language.English);

    [Theory]
    [InlineData("uk", Language.Ukrainian)]
    [InlineData("en", Language.English)]
    public async Task Starts_in_the_language_of_the_page(string page, Language spoken)
    {
        await new ChosenLanguage(new Page { Language = page }).FollowPageAsync();

        Assert.Equal(spoken, Spoken.Now);
    }

    [Fact]
    public async Task A_page_that_cannot_say_stops_nothing()
    {
        await new ChosenLanguage(new Page { Language = null }).FollowPageAsync();

        Assert.Equal(Language.English, Spoken.Now);
    }

    [Fact]
    public void A_pick_changes_the_page_and_the_app()
    {
        var page = new Page { Language = "en" };

        new ChosenLanguage(page).Pick(Language.Ukrainian);

        Assert.Equal(("uk", Language.Ukrainian), (page.Language, Spoken.Now));
    }

    private sealed class Page : IJSInProcessRuntime
    {
        public string? Language { get; set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            if (identifier == "readingTracker.speak")
            {
                Language = (string)args![0]!;
                return default;
            }

            return Language is null
                ? throw new JSException("readingTracker.language is not a function")
                : ValueTask.FromResult((TValue)(object)Language);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);

        public TResult Invoke<TResult>(string identifier, params object?[]? args) =>
            InvokeAsync<TResult>(identifier, args).Result;
    }
}
