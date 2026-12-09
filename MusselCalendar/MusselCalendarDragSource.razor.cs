namespace MusselCalendar;

using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselCalendar.Internal;

public sealed partial class MusselCalendarDragSource : IAsyncDisposable
{
    private ElementReference root;

    private IJSObjectReference? module;

    private IJSObjectReference? source;

    private bool disposed;

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Parameter]
    public string? Value { get; set; }

    [Parameter]
    public TimeSpan? Duration { get; set; }

    [Parameter]
    public string? Title { get; set; }

    [Parameter]
    public string? Color { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private string RootClass => AdditionalAttributes?.GetValueOrDefault("class") is { } extra ? $"mussel-calendar-drag-source {extra}" : "mussel-calendar-drag-source";

    private string? DurationText => Duration is { Ticks: > 0 } duration ? duration.Ticks.ToString(CultureInfo.InvariantCulture) : null;

    private string? ColorText => (Color is { } color) && CalendarColor.IsSafe(color) ? color : null;

    public async ValueTask DisposeAsync()
    {
        disposed = true;
        await ReleaseAsync().ConfigureAwait(true);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            module = await Runtime.InvokeAsync<IJSObjectReference>("import", MusselCalendarView.ModulePath).ConfigureAwait(true);
            if (disposed)
            {
                await ReleaseAsync().ConfigureAwait(true);
                return;
            }

            source = await module.InvokeAsync<IJSObjectReference>("attachSource", root).ConfigureAwait(true);
            if (disposed)
            {
                await ReleaseAsync().ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }
    }

    private Task ReleaseAsync()
    {
        var attached = source;
        var loaded = module;
        source = null;
        module = null;
        return ScriptCalls.ReleaseAsync(attached, loaded);
    }
}
