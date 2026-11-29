namespace MusselCalendar;

public sealed class CalendarItemEventArgs : EventArgs
{
    public CalendarItemEventArgs(CalendarItem item, CalendarAnchor anchor)
        : this(item, anchor, null)
    {
    }

    public CalendarItemEventArgs(CalendarItem item, CalendarAnchor anchor, string? resourceId)
    {
        Item = item;
        Anchor = anchor;
        ResourceId = resourceId;
    }

    public CalendarItem Item { get; }

    public CalendarAnchor Anchor { get; }

    public string? ResourceId { get; }
}
