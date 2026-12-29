namespace MusselCalendar.Internal;

using System.Globalization;

internal sealed record BrowserZone(string? Id, int Offset)
{
    private const int MaxOffset = 14 * 60;

    public static TimeZoneInfo Find(string? id, int offsetMinutes)
    {
        if ((id is not null) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var found))
        {
            return found;
        }

        if (Math.Abs((long)offsetMinutes) > MaxOffset)
        {
            return TimeZoneInfo.Local;
        }

        var name = String.Create(CultureInfo.InvariantCulture, $"UTC{offsetMinutes:+0;-0;+0}");
        return TimeZoneInfo.CreateCustomTimeZone(name, TimeSpan.FromMinutes(offsetMinutes), name, name);
    }

    public static DateTime Now(TimeProvider? clock, TimeZoneInfo? zone) =>
        (clock is null) && (zone is not null) ? TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime : (clock ?? TimeProvider.System).GetLocalNow().DateTime;

    public static bool DiffersFromServer(TimeZoneInfo zone)
    {
        var now = DateTimeOffset.UtcNow;
        return zone.GetUtcOffset(now) != TimeZoneInfo.Local.GetUtcOffset(now);
    }
}
