using Microsoft.AspNetCore.Components;

namespace ReadingTracker.Web.Words;

/// <summary>
/// What every component here is (_Imports.razor), so that each is drawn again when the language
/// changes. Drawn again and no more: its parameters are not set again, so nothing is fetched twice
/// and no form is put back to how it opened.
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
