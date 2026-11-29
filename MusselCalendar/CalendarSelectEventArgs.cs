namespace MusselCalendar;

public sealed class CalendarSelectEventArgs : EventArgs
{
    public CalendarSelectEventArgs(DateTime start, DateTime until, bool allDay, CalendarAnchor anchor)
        : this(start, until, allDay, anchor, null)
    {
    }

    public CalendarSelectEventArgs(DateTime start, DateTime until, bool allDay, CalendarAnchor anchor, string? resourceId)
    {
        Start = start;
        End = until;
        AllDay = allDay;
        Anchor = anchor;
        ResourceId = resourceId;
    }

    public DateTime Start { get; }

    public DateTime End { get; }

    public bool AllDay { get; }

    public CalendarAnchor Anchor { get; }

    public string? ResourceId { get; }
}
