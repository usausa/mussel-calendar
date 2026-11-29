namespace MusselCalendar;

public sealed class CalendarResource
{
    public required string Id { get; init; }

    public required string Title { get; set; }

    public string? Color { get; set; }
}
