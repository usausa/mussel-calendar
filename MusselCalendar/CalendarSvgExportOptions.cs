namespace MusselCalendar;

public sealed record CalendarSvgExportOptions
{
    public CalendarExportBackground Background { get; init; } = CalendarExportBackground.Theme;

    public bool EmbedFonts { get; init; }

    public CalendarExportHours Hours { get; init; }

    public int? StartHour { get; init; }

    public int? EndHour { get; init; }
}
