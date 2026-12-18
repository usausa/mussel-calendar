namespace MusselCalendar.Internal;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal sealed class CalendarNowLine : ComponentBase, IDisposable
{
    [Parameter]
    [EditorRequired]
    public MusselCalendarView View { get; set; } = default!;

    public void Dispose() => View.MinutePassed -= StateHasChanged;

    protected override void OnInitialized() => View.MinutePassed += StateHasChanged;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "mc-now");
        builder.AddAttribute(2, "style", $"top: {View.NowTop()}px");
        builder.CloseElement();
    }
}
