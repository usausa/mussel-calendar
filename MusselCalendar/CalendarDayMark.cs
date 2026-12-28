namespace MusselCalendar;

public sealed class CalendarDayMark
{
    public string? Label { get; init; }

    public string? Note { get; init; }

    public bool Off { get; init; }

    public string? Color { get; init; }

    public TimeOnly? WorkStart { get; init; }

    public TimeOnly? WorkEnd { get; init; }
}
