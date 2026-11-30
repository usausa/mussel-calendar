namespace MusselCalendar.Internal;

using System.Globalization;

internal static class CalendarWeekNumber
{
    public static int Of(DateOnly day, DayOfWeek firstDayOfWeek)
    {
        var start = CalendarRange.StartOfWeek(day, firstDayOfWeek);
        var offset = ((int)DayOfWeek.Monday - (int)firstDayOfWeek + 7) % 7;
        var monday = start.DayNumber + offset <= DateOnly.MaxValue.DayNumber ? start.AddDays(offset) : start;
        return ISOWeek.GetWeekOfYear(monday.ToDateTime(TimeOnly.MinValue));
    }
}
