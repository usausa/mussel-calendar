namespace MusselCalendar;

public sealed record CalendarImageExportOptions
{
    internal const double DefaultScale = 1;

    internal const double DefaultQuality = 0.92;

    public CalendarExportBackground Background { get; init; } = CalendarExportBackground.Theme;

    public CalendarImageFormat Format { get; init; }

    public double Scale { get; init; } = DefaultScale;

    public double Quality { get; init; } = DefaultQuality;

    public CalendarExportHours Hours { get; init; }

    public int? StartHour { get; init; }

    public int? EndHour { get; init; }
}
