using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace ReadingTracker.Web.Tests;

/// <summary>
/// The language changing under a page already drawn: everything on it says itself again, and nothing
/// the reader had open or typed is lost.
/// </summary>
[Collection(nameof(SpokenTests))]
public sealed class SpokenTests : IDisposable
{
    private readonly HtmlRenderer _renderer = new(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance);

    [Fact]
    public Task Everything_drawn_says_itself_again() => _renderer.Dispatcher.InvokeAsync(async () =>
    {
        var page = await _renderer.RenderComponentAsync<Page>();
        Assert.Equal("English, English inside", page.ToHtmlString());

        Spoken.Switch(Language.Ukrainian);

        Assert.Equal("Ukrainian, Ukrainian inside", page.ToHtmlString());
    });

    [Fact]
    public Task Its_parameters_are_not_set_again_so_a_form_keeps_what_is_typed() => _renderer.Dispatcher.InvokeAsync(async () =>
    {
        Form.Opened = 0;
        var form = await _renderer.RenderComponentAsync<Form>();
        Form.Last!.Type("186");

        Spoken.Switch(Language.Ukrainian);

        Assert.Equal("Ukrainian: 186", form.ToHtmlString());
        Assert.Equal(1, Form.Opened);
    });

    /// <summary>One that is not does not hear of a change, and is in the other language only while a parent happens to draw it again.</summary>
    [Fact]
    public void Every_component_hears_of_it()
    {
        var components = typeof(SpokenComponent).Assembly.GetTypes()
            .Where(type => typeof(IComponent).IsAssignableFrom(type) && !typeof(LayoutComponentBase).IsAssignableFrom(type))
            .ToList();

        Assert.True(components.Count > 50, $"only {components.Count} components were found");
        Assert.All(components, component => Assert.True(typeof(SpokenComponent).IsAssignableFrom(component), $"{component.Name} is not a SpokenComponent"));
    }

    [Fact]
    public Task The_language_it_is_already_in_draws_nothing() => _renderer.Dispatcher.InvokeAsync(async () =>
    {
        await _renderer.RenderComponentAsync<Form>();
        var drawn = Form.Last!.Drawn;

        Spoken.Switch(Language.English);

        Assert.Equal(drawn, Form.Last.Drawn);
    });

    [Fact]
    public async Task What_has_left_the_page_is_left_alone()
    {
        await _renderer.Dispatcher.InvokeAsync(() => _renderer.RenderComponentAsync<Page>());
        _renderer.Dispose();

        Spoken.Switch(Language.Ukrainian);
    }

    public void Dispose()
    {
        Spoken.Switch(Language.English);
        _renderer.Dispose();
    }

    private sealed class Page : SpokenComponent
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, $"{Spoken.Now}, ");
            builder.OpenComponent<Inside>(1);
            builder.CloseComponent();
        }
    }

    // With no parameters it is not drawn again just because the page is.
    private sealed class Inside : SpokenComponent
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, $"{Spoken.Now} inside");
    }

    private sealed class Form : SpokenComponent
    {
        private string _typed = "";

        public static Form? Last { get; private set; }

        public static int Opened { get; set; }

        public int Drawn { get; private set; }

        public void Type(string text) => _typed = text;

        protected override void OnParametersSet() => (Last, _typed, Opened) = (this, "", Opened + 1);

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Drawn++;
            builder.AddContent(0, $"{Spoken.Now}: {_typed}");
        }
    }
}

/// <summary>The language is the whole tab's, so while these change it no other test runs.</summary>
[CollectionDefinition(nameof(SpokenTests), DisableParallelization = true)]
public sealed class SpokenTestsAlone;
