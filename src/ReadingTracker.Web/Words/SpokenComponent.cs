using Microsoft.AspNetCore.Components;

namespace ReadingTracker.Web.Words;

/// <summary>
/// What every component here is (_Imports.razor), so that each is drawn again when the language
/// changes. That sets no parameters, but a parent drawn again may hand its own over once more, the
/// same as before, as it may at any time: OnParametersSet fetches nothing and puts no form back to
/// how it opened for what it already has.
/// </summary>
public abstract class SpokenComponent : ComponentBase
{
    private bool _heard;

    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (!_heard)
        {
            _heard = true;
            Spoken.Heard(this);
        }

        return base.SetParametersAsync(parameters);
    }

    internal void SayAgain() => _ = InvokeAsync(StateHasChanged);
}
