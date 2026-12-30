using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ReadingTracker.Web.Components;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>A shelf draws itself on every tab chosen and every key typed; a card with nothing new does not (#285).</summary>
public sealed class ShelfEntryTests : IDisposable
{
    private readonly HtmlRenderer _renderer = new(
        new ServiceCollection().AddSingleton(new GatewayLibraryClient(new HttpClient(), new ShelfChanges(), TimeProvider.System)).BuildServiceProvider(),
        NullLoggerFactory.Instance);

    [Fact]
    public Task A_card_is_drawn_again_only_for_something_new() => _renderer.Dispatcher.InvokeAsync(async () =>
    {
        Card.Drawn = 0;
        var shelf = new Shelf();
        await _renderer.RenderComponentAsync<Holder>(ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Holder.Shelf)] = shelf }));
        Assert.Equal(1, Card.Drawn);

        shelf.Draw!();
        Assert.Equal(1, Card.Drawn);

        shelf.Entry = shelf.Entry with { Status = "OnHold" };
        shelf.Draw();
        Assert.Equal(2, Card.Drawn);

        shelf.Big = true;
        shelf.Draw();
        Assert.Equal(3, Card.Drawn);

        // A card with a sheet open closes it when the shelf is left.
        shelf.Showing = false;
        shelf.Draw();
        Assert.Equal(4, Card.Drawn);
    });

    public void Dispose() => _renderer.Dispose();

    private sealed class Shelf
    {
        public LibraryEntry Entry { get; set; } = new(
            Guid.NewGuid(), Guid.NewGuid(), "Reading", "Pages", DateTimeOffset.UnixEpoch, null, null, 300, null,
            LibrarySays.Pages(150, 50), null);

        public bool Big { get; set; }

        public bool Showing { get; set; } = true;

        public Action? Draw { get; set; }
    }

    /// <summary>Holds one card as the shelf's pages do (Home, ShelfCards).</summary>
    private sealed class Holder : ComponentBase
    {
        [Parameter]
        public Shelf Shelf { get; set; } = default!;

        protected override void OnInitialized() => Shelf.Draw = StateHasChanged;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<bool>>(0);
            builder.AddComponentParameter(1, "Name", "ShelfShowing");
            builder.AddComponentParameter(2, "Value", Shelf.Showing);
            builder.AddComponentParameter(3, "ChildContent", (RenderFragment)(inside =>
            {
                inside.OpenComponent<Card>(0);
                inside.AddComponentParameter(1, "Entry", Shelf.Entry);
                inside.AddComponentParameter(2, "Big", Shelf.Big);
                inside.AddComponentParameter(3, "OnRemoved", EventCallback.Factory.Create(this, () => { }));
                inside.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    /// <summary>The card itself, but for what it draws, which is only counted.</summary>
    private sealed class Card : ShelfEntry
    {
        public static int Drawn { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => Drawn++;
    }
}
