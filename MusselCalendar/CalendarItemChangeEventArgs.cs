namespace MusselCalendar;

public sealed class CalendarItemChangeEventArgs : EventArgs
{
    public CalendarItemChangeEventArgs(CalendarItem item, DateTime start, DateTime until, bool allDay)
        : this(item, start, until, allDay, item.ResourceIds)
    {
    }

    public CalendarItemChangeEventArgs(CalendarItem item, DateTime start, DateTime until, bool allDay, IReadOnlyList<string> resourceIds)
    {
        Item = item;
        Start = start;
        End = until;
        AllDay = allDay;
        ResourceIds = resourceIds;
    }

    public CalendarItem Item { get; }

    public DateTime Start { get; }

    public DateTime End { get; }

    public bool AllDay { get; }

    public IReadOnlyList<string> ResourceIds { get; }
}
