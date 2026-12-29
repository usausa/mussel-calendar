namespace MusselCalendar;

using MusselCalendar.Internal;

public sealed partial class MusselCalendarView
{
    private readonly CalendarExporter exporter = new();

    private ExportTarget Target => new(Runtime, instance is null ? null : element, StateHasChanged, ExportHours);

    public Task<CalendarExportResult> ExportSvgAsync(CalendarSvgExportOptions? options = null, CancellationToken cancellationToken = default) =>
        exporter.ExportSvgAsync(Target, options, cancellationToken);

    public Task<CalendarExportResult> ExportImageAsync(CalendarImageExportOptions? options = null, CancellationToken cancellationToken = default) =>
        exporter.ExportImageAsync(Target, options, cancellationToken);

    public Task PrintAsync(CalendarPrintOptions? options = null, CancellationToken cancellationToken = default) =>
        exporter.PrintAsync(Target, options, cancellationToken);

    protected override void OnAfterRender(bool firstRender) => exporter.Rendered();

    private (double Start, double End)? ExportHours(CalendarExportHours choice, int? startHour, int? endHour)
    {
        if ((startHour is { } start) && (endHour is { } end) && (start >= 0) && (end <= HourRange.HoursPerDay) && (start < end) && (start < hours.End) && (end > hours.Start))
        {
            return (Math.Max(start, hours.Start), Math.Min(end, hours.End));
        }

        if (choice == CalendarExportHours.Visible)
        {
            return null;
        }

        if (timed.Count == 0)
        {
            return (hours.Start, hours.End);
        }

        var first = timed.Min(static x => x.StartMinute) / 60;
        var last = timed.Max(x => CalendarLayout.EndHour(x.Item, columns[x.Day].Day));
        return (first, Math.Min(last, hours.End));
    }
}
