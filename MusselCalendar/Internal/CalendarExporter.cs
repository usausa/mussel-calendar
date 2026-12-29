namespace MusselCalendar.Internal;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

internal sealed class CalendarExporter
{
    private const string ModulePath = "./_content/MusselCalendar/MusselCalendarExport.js";

    private const long MaxSize = 1L << 30;

    private const int Empty = 0;

    private const int TooLarge = -1;

    private readonly List<TaskCompletionSource> waiting = [];

    private readonly List<TaskCompletionSource> rendering = [];

    private int exportCount;

    public bool Disposed { get; private set; }

    public bool Building()
    {
        if (waiting.Count == 0)
        {
            return false;
        }

        rendering.AddRange(waiting);
        waiting.Clear();
        return true;
    }

    public void Rendered()
    {
        foreach (var source in rendering)
        {
            source.TrySetResult();
        }

        rendering.Clear();
    }

    public void Dispose()
    {
        Disposed = true;
        Building();
        Rendered();
    }

    public Task<CalendarExportResult> ExportSvgAsync(ExportTarget target, CalendarSvgExportOptions? options, CancellationToken cancellationToken)
    {
        options ??= new CalendarSvgExportOptions();
        return ExportAsync(target, new ScriptOptions("svg", options.Background == CalendarExportBackground.Theme, options.EmbedFonts, 1, 1), new HourChoice(options.Hours, options.StartHour, options.EndHour), cancellationToken);
    }

    public Task<CalendarExportResult> ExportImageAsync(ExportTarget target, CalendarImageExportOptions? options, CancellationToken cancellationToken)
    {
        options ??= new CalendarImageExportOptions();
        var jpeg = options.Format == CalendarImageFormat.Jpeg;
        var scale = Double.IsFinite(options.Scale) && (options.Scale > 0) ? options.Scale : CalendarImageExportOptions.DefaultScale;
        var quality = (options.Quality >= 0) && (options.Quality <= 1) ? options.Quality : CalendarImageExportOptions.DefaultQuality;
        return ExportAsync(target, new ScriptOptions(jpeg ? "jpeg" : "png", jpeg || (options.Background == CalendarExportBackground.Theme), true, scale, quality), new HourChoice(options.Hours, options.StartHour, options.EndHour), cancellationToken);
    }

    public async Task PrintAsync(ExportTarget target, CalendarPrintOptions? options, CancellationToken cancellationToken)
    {
        options ??= new CalendarPrintOptions();
        var element = Check(target.Root);
        var rendered = Wait(target.Render);
        IJSObjectReference? module = null;
        try
        {
            await rendered.Task.WaitAsync(cancellationToken).ConfigureAwait(true);
            if (Disposed)
            {
                return;
            }

            var hours = target.HoursOf(options.Hours, options.StartHour, options.EndHour);
            module = await target.Runtime.InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath).ConfigureAwait(true);
            await module.InvokeVoidAsync("printView", cancellationToken, element, hours?.Start, hours?.End, OrientationText(options.Orientation)).ConfigureAwait(true);
        }
        catch (JSDisconnectedException)
        {
        }
        catch (Exception ex) when (Disposed && (ex is ObjectDisposedException or JSException))
        {
        }
        finally
        {
            await EndAsync(rendered, module).ConfigureAwait(true);
        }
    }

    private static string OrientationText(CalendarPrintOrientation orientation) =>
        orientation switch
        {
            CalendarPrintOrientation.Portrait => "portrait",
            CalendarPrintOrientation.Landscape => "landscape",
            _ => "auto"
        };

    private ElementReference Check(ElementReference? root)
    {
        if (Disposed || (root is not { } element))
        {
            throw new InvalidOperationException(Disposed ? "The view is disposed." : "The view is not shown yet.");
        }

        return element;
    }

    private TaskCompletionSource Wait(Action render)
    {
        var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        waiting.Add(rendered);
        render();
        return rendered;
    }

    private async Task EndAsync(TaskCompletionSource rendered, IJSObjectReference? module)
    {
        waiting.Remove(rendered);
        rendering.Remove(rendered);
        if (module is not null)
        {
            await ScriptCalls.ReleaseAsync(null, module).ConfigureAwait(true);
        }
    }

    private async Task<CalendarExportResult> ExportAsync(ExportTarget target, ScriptOptions options, HourChoice choice, CancellationToken cancellationToken)
    {
        var element = Check(target.Root);
        var rendered = Wait(target.Render);
        IJSObjectReference? module = null;
        var pending = 0;
        try
        {
            await rendered.Task.WaitAsync(cancellationToken).ConfigureAwait(true);
            if (Disposed)
            {
                return new CalendarExportResult(null, null);
            }

            var hours = target.HoursOf(choice.Hours, choice.Start, choice.End);
            module = await target.Runtime.InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath).ConfigureAwait(true);
            pending = ++exportCount;
            var state = await module.InvokeAsync<int>("exportView", cancellationToken, element, pending, options.Format, options.Background, options.Fonts, options.Scale, options.Quality, hours?.Start, hours?.End).ConfigureAwait(true);
            if (Disposed || (state == Empty))
            {
                return new CalendarExportResult(null, null);
            }

            if (state == TooLarge)
            {
                return new CalendarExportResult(null, CalendarExportError.TooLarge);
            }

            if (await ScriptCalls.TakeExportAsync(module, element, pending).ConfigureAwait(true) is not { } reference)
            {
                return new CalendarExportResult(null, null);
            }

            pending = 0;
            await using (reference.ConfigureAwait(true))
            {
                if (Disposed)
                {
                    return new CalendarExportResult(null, null);
                }

                var source = await reference.OpenReadStreamAsync(MaxSize, cancellationToken).ConfigureAwait(true);
                await using (source.ConfigureAwait(true))
                {
                    var content = new MemoryStream();
                    await source.CopyToAsync(content, cancellationToken).ConfigureAwait(true);
                    content.Position = 0;
                    return new CalendarExportResult(content, null);
                }
            }
        }
        catch (JSDisconnectedException)
        {
            return new CalendarExportResult(null, null);
        }
        catch (Exception ex) when (Disposed && (ex is ObjectDisposedException or JSException))
        {
            return new CalendarExportResult(null, null);
        }
        finally
        {
            if ((module is not null) && (pending > 0))
            {
                _ = ScriptCalls.DropExportAsync(module, element, pending);
            }

            await EndAsync(rendered, module).ConfigureAwait(true);
        }
    }

    private readonly record struct ScriptOptions(string Format, bool Background, bool Fonts, double Scale, double Quality);

    private readonly record struct HourChoice(CalendarExportHours Hours, int? Start, int? End);
}
