namespace MusselCalendar;

using MusselCalendar.Internal;

public sealed partial class MusselCalendarView
{
    private const int HoursPerDay = 24;

    private readonly CalendarExporter exporter = new();

    private ExportTarget Target => new(Runtime, instance is null ? null : element, StateHasChanged, ExportHours);

    public Task<CalendarExportResult> ExportSvgAsync(CalendarSvgExportOptions? options = null, CancellationToken cancellationToken = default) =>
        exporter.ExportSvgAsync(Target, options, cancellationToken);

    public Task<CalendarExportResult> ExportImageAsync(CalendarImageExportOptions? options = null, CancellationToken cancellationToken = default) =>
        exporter.ExportImageAsync(Target, options, cancellationToken);

    public Task PrintAsync(CalendarPrintOptions? options = null, CancellationToken cancellationToken = default) =>
        exporter.PrintAsync(Target, options, cancellationToken);

    protected override void OnAfterRender(bool firstRender) => exporter.Rendered();

    private (double Start, double End)? ExportHours(CalendarExportHours hours, int? startHour, int? endHour)
    {
        if ((startHour is { } start) && (endHour is { } end) && (start >= 0) && (end <= HoursPerDay) && (start < end))
        {
            return (start, end);
        }

        if (hours == CalendarExportHours.Visible)
        {
            return null;
        }

        if (timed.Count == 0)
        {
            return (0, HoursPerDay);
        }

        var first = timed.Min(static x => x.StartMinute) / 60;
        var last = (int)Math.Ceiling(timed.Max(static x => x.EndMinute) / 60.0);
        return (first, last);
    }
}
