namespace MusselCalendar;

public sealed record CalendarPrintOptions
{
    public CalendarExportHours Hours { get; init; }

    public int? StartHour { get; init; }

    public int? EndHour { get; init; }

    public CalendarPrintOrientation Orientation { get; init; }
}
