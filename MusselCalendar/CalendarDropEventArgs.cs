namespace MusselCalendar;

public sealed class CalendarDropEventArgs : EventArgs
{
    public CalendarDropEventArgs(string? value, DateTime start, DateTime until, bool allDay, CalendarAnchor anchor, string? resourceId)
    {
        Value = value;
        Start = start;
        End = until;
        AllDay = allDay;
        Anchor = anchor;
        ResourceId = resourceId;
    }

    public string? Value { get; }

    public DateTime Start { get; }

    public DateTime End { get; }

    public bool AllDay { get; }

    public CalendarAnchor Anchor { get; }

    public string? ResourceId { get; }
}
