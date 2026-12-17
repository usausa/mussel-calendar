namespace MusselCalendar;

public sealed class CalendarExportResult
{
    internal CalendarExportResult(Stream? content, CalendarExportError? error)
    {
        Content = content;
        Error = error;
    }

    public Stream? Content { get; }

    public CalendarExportError? Error { get; }
}
