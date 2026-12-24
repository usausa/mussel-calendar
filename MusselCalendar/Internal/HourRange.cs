namespace MusselCalendar.Internal;

internal readonly record struct HourRange(int Start, int End)
{
    public const int HoursPerDay = 24;

    public static HourRange Whole => new(0, HoursPerDay);

    public bool HidesHours => (Start > 0) || (End < HoursPerDay);

    public int Hours => End - Start;

    public int StartMinute => Start * 60;

    public int EndMinute => End * 60;

    public int Minutes => Hours * 60;

    public static HourRange Of(int start, int end) => (start >= 0) && (end <= HoursPerDay) && (start < end) ? new(start, end) : Whole;

    public long StartTicks(DateOnly day) => TicksOf(day, Start);

    public long EndTicks(DateOnly day) => TicksOf(day, End);

    private static long TicksOf(DateOnly day, int hour) => (day.DayNumber * TimeSpan.TicksPerDay) + (hour * TimeSpan.TicksPerHour);
}
