namespace Example.Client.Models;

public static class Rokuyo
{
    private static readonly JapaneseLunisolarCalendar Calendar = new();

    private static readonly string[] Names = ["大安", "赤口", "先勝", "友引", "先負", "仏滅"];

    public static string? Of(DateOnly day)
    {
        var date = day.ToDateTime(TimeOnly.MinValue);
        if ((date < Calendar.MinSupportedDateTime) || (date > Calendar.MaxSupportedDateTime))
        {
            return null;
        }

        var month = Calendar.GetMonth(date);
        var leap = Calendar.GetLeapMonth(Calendar.GetYear(date));
        if ((leap > 0) && (month >= leap))
        {
            month--;
        }

        return Names[(month + Calendar.GetDayOfMonth(date)) % Names.Length];
    }
}
