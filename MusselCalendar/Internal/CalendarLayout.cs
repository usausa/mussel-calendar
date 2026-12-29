namespace MusselCalendar.Internal;

internal readonly record struct TimedSegment(CalendarItem Item, int Day, int StartMinute, int EndMinute, bool IsStart, bool IsEnd, double Left, double Width, int Layer);

internal readonly record struct BarSegment(CalendarItem Item, int Column, int Span, int Lane, bool IsStart, bool IsEnd, CalendarResource? Resource = null);

internal readonly record struct TimeColumn(DateOnly Day, CalendarResource? Resource);

internal sealed record MonthWeek(IReadOnlyList<DateOnly> Days, IReadOnlyList<BarSegment> Bars, IReadOnlyList<int> More);

internal sealed record ScheduleDay(DateOnly Date, IReadOnlyList<CalendarItem> Items);

internal static class CalendarLayout
{
    public const int MinutesPerDay = 1440;

    private const double StackWidthFactor = 1.7;

    public static bool InAllDayLane(CalendarItem item) =>
        item.AllDay || ((item.End - item.Start) >= TimeSpan.FromDays(1));

    public static DateOnly FirstDay(CalendarItem item) => DateOnly.FromDateTime(item.Start);

    public static DateOnly EndDay(CalendarItem item)
    {
        var last = DateOnly.FromDateTime(item.End).DayNumber;
        if (!item.AllDay && (item.End.TimeOfDay > TimeSpan.Zero))
        {
            last++;
        }

        var first = FirstDay(item).DayNumber;
        return DateOnly.FromDayNumber(Math.Min(Math.Max(last, first + 1), DateOnly.MaxValue.DayNumber));
    }

    public static DateTime EndTime(CalendarItem item) =>
        item.AllDay ? EndDay(item).ToDateTime(TimeOnly.MinValue) : item.End > item.Start ? item.End : item.Start;

    public static int DayCount(CalendarItem item) => EndDay(item).DayNumber - FirstDay(item).DayNumber;

    public static List<DateOnly> DaysOf(DateOnly first, int count, IReadOnlyCollection<DayOfWeek>? hidden = null)
    {
        var mask = CalendarRange.HiddenMask(hidden);
        var days = new List<DateOnly>(count);
        for (var i = 0; i < count; i++)
        {
            var day = first.AddDays(i);
            if (!CalendarRange.IsHidden(mask, day.DayOfWeek))
            {
                days.Add(day);
            }
        }

        return days;
    }

    public static List<TimeColumn> ColumnsOf(IReadOnlyList<DateOnly> days, IReadOnlyList<CalendarResource> resources)
    {
        var columns = new List<TimeColumn>(days.Count * Math.Max(resources.Count, 1));
        foreach (var day in days)
        {
            if (resources.Count == 0)
            {
                columns.Add(new TimeColumn(day, null));
                continue;
            }

            foreach (var resource in resources)
            {
                columns.Add(new TimeColumn(day, resource));
            }
        }

        return columns;
    }

    public static bool Belongs(CalendarItem item, CalendarResource? resource) => (resource is null) || item.ResourceIds.Contains(resource.Id);

    public static bool CoversDay(CalendarItem item, DateOnly day)
    {
        if (item.AllDay)
        {
            return true;
        }

        var start = day.ToDateTime(TimeOnly.MinValue);
        return (item.Start <= start) && (item.End >= start.AddDays(1));
    }

    public static List<CalendarItem> InRange(IReadOnlyList<CalendarItem> items, CalendarRange range)
    {
        var start = range.Start.ToDateTime(TimeOnly.MinValue);
        var end = range.End.ToDateTime(TimeOnly.MinValue);
        var result = new List<CalendarItem>();
        foreach (var item in items)
        {
            if ((item.Start < end) && ((item.End > start) || (item.Start >= start)))
            {
                result.Add(item);
            }
        }

        return result;
    }

    public static List<ScheduleDay> BuildSchedule(IReadOnlyList<CalendarItem> items, CalendarRange range)
    {
        var days = new List<CalendarItem>?[range.Days];
        foreach (var item in items)
        {
            var first = FirstDay(item);
            var end = EndDay(item);
            for (var day = first < range.Start ? range.Start : first; (day < end) && (day < range.End); day = day.AddDays(1))
            {
                (days[day.DayNumber - range.Start.DayNumber] ??= []).Add(item);
            }
        }

        var result = new List<ScheduleDay>();
        for (var i = 0; i < days.Length; i++)
        {
            if (days[i] is { } found)
            {
                var day = range.Start.AddDays(i);
                result.Add(new ScheduleDay(day, [.. found.OrderBy(x => !CoversDay(x, day)).ThenBy(static x => x.Start)]));
            }
        }

        return result;
    }

    public static int DrawMore(IReadOnlyList<ScheduleDay> days, int drawn, int count)
    {
        var added = 0;
        while ((drawn < days.Count) && (added < count))
        {
            added += days[drawn].Items.Count;
            drawn++;
        }

        return drawn;
    }

    public static int KeepDrawn(IReadOnlyList<ScheduleDay> before, int drawn, IReadOnlyList<ScheduleDay> days, int count)
    {
        var kept = 0;
        if (drawn > 0)
        {
            var last = before[drawn - 1].Date;
            while ((kept < days.Count) && (days[kept].Date <= last))
            {
                kept++;
            }
        }

        return Math.Max(kept, DrawMore(days, drawn < before.Count ? 0 : kept, count));
    }

    public static Dictionary<DateOnly, int> CountDays(IEnumerable<CalendarItem> items, CalendarRange range)
    {
        var counts = new Dictionary<DateOnly, int>();
        foreach (var item in items)
        {
            var first = FirstDay(item);
            var end = EndDay(item);
            for (var day = first < range.Start ? range.Start : first; (day < end) && (day < range.End); day = day.AddDays(1))
            {
                counts[day] = counts.GetValueOrDefault(day) + 1;
            }
        }

        return counts;
    }

    public static List<TimedSegment> BuildTimed(IReadOnlyList<CalendarItem> items, IReadOnlyList<TimeColumn> columns, HourRange hours, int minMinutes, CalendarOverlapMode overlapMode)
    {
        var result = new List<TimedSegment>();
        var pieces = new List<Piece>();
        for (var day = 0; day < columns.Count; day++)
        {
            var dayStart = columns[day].Day.ToDateTime(TimeOnly.MinValue);
            var first = dayStart.AddHours(hours.Start);
            var last = dayStart.AddHours(hours.End);
            var resource = columns[day].Resource;
            pieces.Clear();
            for (var order = 0; order < items.Count; order++)
            {
                var item = items[order];
                var itemEnd = ShownEnd(item);
                if (InAllDayLane(item) || (itemEnd <= first) || (item.Start >= last) || !Belongs(item, resource))
                {
                    continue;
                }

                var start = item.Start < first ? first : item.Start;
                var end = itemEnd > last ? last : itemEnd;
                var startMinute = (int)(start - dayStart).TotalMinutes;
                var endMinute = Math.Min(Math.Max((int)(end - dayStart).TotalMinutes, startMinute + minMinutes), hours.EndMinute);
                pieces.Add(new Piece(item, startMinute, endMinute, item.Start >= first, itemEnd <= last, order));
            }

            Place(pieces, day, overlapMode, result);
        }

        return result;
    }

    public static List<(int Before, int After)> CountOutside(IReadOnlyList<CalendarItem> items, IReadOnlyList<TimeColumn> columns, HourRange hours)
    {
        var counts = new List<(int Before, int After)>(columns.Count);
        foreach (var column in columns)
        {
            var dayStart = column.Day.ToDateTime(TimeOnly.MinValue);
            var dayEnd = dayStart.AddDays(1);
            var first = dayStart.AddHours(hours.Start);
            var last = dayStart.AddHours(hours.End);
            var before = 0;
            var after = 0;
            foreach (var item in items)
            {
                if (InAllDayLane(item) || !Belongs(item, column.Resource))
                {
                    continue;
                }

                var end = ShownEnd(item);
                if ((end > dayStart) && (end <= first))
                {
                    before++;
                }
                else if ((item.Start >= last) && (item.Start < dayEnd))
                {
                    after++;
                }
            }

            counts.Add((before, after));
        }

        return counts;
    }

    public static int EndHour(CalendarItem item, DateOnly day)
    {
        var ticks = ShownEnd(item).Ticks - (day.DayNumber * TimeSpan.TicksPerDay);
        return (int)((ticks + TimeSpan.TicksPerHour - 1) / TimeSpan.TicksPerHour);
    }

    private static DateTime ShownEnd(CalendarItem item) =>
        item.End > item.Start ? item.End : item.Start.AddTicks(item.Start < DateTime.MaxValue ? 1 : 0);

    public static List<BarSegment> BuildBars(IEnumerable<CalendarItem> items, IReadOnlyList<DateOnly> days, out int laneCount)
    {
        var spans = new List<Span>();
        var order = 0;
        foreach (var item in items)
        {
            order++;
            var start = FirstDay(item);
            var end = EndDay(item);
            var column = -1;
            var endColumn = -1;
            for (var i = 0; i < days.Count; i++)
            {
                if ((days[i] >= start) && (days[i] < end))
                {
                    column = column < 0 ? i : column;
                    endColumn = i + 1;
                }
            }

            if (column < 0)
            {
                continue;
            }

            spans.Add(new Span(item, column, endColumn, days[column] == start, days[endColumn - 1].DayNumber + 1 == end.DayNumber, order));
        }

        spans.Sort(CompareSpans);

        var laneEnds = new List<int>();
        var result = new List<BarSegment>();
        foreach (var span in spans)
        {
            var lane = 0;
            while ((lane < laneEnds.Count) && (laneEnds[lane] > span.Column))
            {
                lane++;
            }

            if (lane == laneEnds.Count)
            {
                laneEnds.Add(span.End);
            }
            else
            {
                laneEnds[lane] = span.End;
            }

            result.Add(new BarSegment(span.Item, span.Column, span.End - span.Column, lane, span.IsStart, span.IsEnd));
        }

        laneCount = laneEnds.Count;
        return result;
    }

    public static List<BarSegment> BuildResourceBars(IReadOnlyList<CalendarItem> items, IReadOnlyList<DateOnly> days, IReadOnlyList<CalendarResource> resources, out int laneCount)
    {
        var result = new List<BarSegment>();
        laneCount = 0;
        for (var index = 0; index < resources.Count; index++)
        {
            var resource = resources[index];
            var bars = BuildBars(items.Where(x => Belongs(x, resource)), days, out var lanes);
            laneCount = Math.Max(laneCount, lanes);
            foreach (var bar in bars)
            {
                var last = bar.Column + bar.Span - 1;
                for (var day = bar.Column; day <= last; day++)
                {
                    result.Add(new BarSegment(bar.Item, (day * resources.Count) + index, 1, bar.Lane, bar.IsStart && (day == bar.Column), bar.IsEnd && (day == last), resource));
                }
            }
        }

        return result;
    }

    public static MonthWeek BuildMonthWeek(IEnumerable<CalendarItem> items, IReadOnlyList<DateOnly> days, int maxLanes)
    {
        var bars = BuildBars(items, days, out _);
        var limit = Math.Max(maxLanes, 1);
        var visible = new int[days.Count];
        Array.Fill(visible, limit);
        bool changed;
        do
        {
            changed = false;
            foreach (var bar in bars)
            {
                if (IsShown(bar, visible))
                {
                    continue;
                }

                for (var i = bar.Column; i < bar.Column + bar.Span; i++)
                {
                    if (visible[i] == limit)
                    {
                        visible[i] = limit - 1;
                        changed = true;
                    }
                }
            }
        }
        while (changed);

        var shown = new List<BarSegment>();
        var more = new int[days.Count];
        foreach (var bar in bars)
        {
            if (IsShown(bar, visible))
            {
                shown.Add(bar);
                continue;
            }

            for (var i = bar.Column; i < bar.Column + bar.Span; i++)
            {
                more[i]++;
            }
        }

        return new MonthWeek(days, shown, more);
    }

    private static bool IsShown(BarSegment bar, int[] visible)
    {
        for (var i = bar.Column; i < bar.Column + bar.Span; i++)
        {
            if (bar.Lane >= visible[i])
            {
                return false;
            }
        }

        return true;
    }

    private static int CompareSpans(Span a, Span b)
    {
        var compare = a.Column.CompareTo(b.Column);
        if (compare == 0)
        {
            compare = (b.End - b.Column).CompareTo(a.End - a.Column);
        }

        if (compare == 0)
        {
            compare = b.Item.AllDay.CompareTo(a.Item.AllDay);
        }

        if (compare == 0)
        {
            compare = a.Item.Start.CompareTo(b.Item.Start);
        }

        return compare == 0 ? a.Order.CompareTo(b.Order) : compare;
    }

    private static void Place(List<Piece> pieces, int day, CalendarOverlapMode overlapMode, List<TimedSegment> result)
    {
        pieces.Sort(ComparePieces);
        var index = 0;
        while (index < pieces.Count)
        {
            var last = index;
            var clusterEnd = pieces[index].End;
            while ((last + 1 < pieces.Count) && (pieces[last + 1].Start < clusterEnd))
            {
                last++;
                clusterEnd = Math.Max(clusterEnd, pieces[last].End);
            }

            var columnEnds = new List<int>();
            var columns = new int[last - index + 1];
            for (var i = index; i <= last; i++)
            {
                var start = pieces[i].Start;
                var column = columnEnds.FindIndex(end => end <= start);
                if (column < 0)
                {
                    columnEnds.Add(pieces[i].End);
                    column = columnEnds.Count - 1;
                }
                else
                {
                    columnEnds[column] = pieces[i].End;
                }

                columns[i - index] = column;
            }

            var count = columnEnds.Count;
            for (var i = index; i <= last; i++)
            {
                var column = columns[i - index];
                var span = 1;
                while ((column + span < count) && !Collides(pieces, columns, index, last, i, column + span))
                {
                    span++;
                }

                var left = (double)column / count;
                var width = (double)span / count;
                if ((overlapMode == CalendarOverlapMode.Stack) && (column + span < count))
                {
                    width = Math.Min(1 - left, width * StackWidthFactor);
                }

                var piece = pieces[i];
                result.Add(new TimedSegment(piece.Item, day, piece.Start, piece.End, piece.IsStart, piece.IsEnd, left, width, column));
            }

            index = last + 1;
        }
    }

    private static int ComparePieces(Piece a, Piece b)
    {
        var compare = a.Start.CompareTo(b.Start);
        if (compare == 0)
        {
            compare = (b.End - b.Start).CompareTo(a.End - a.Start);
        }

        return compare == 0 ? a.Order.CompareTo(b.Order) : compare;
    }

    private static bool Collides(List<Piece> pieces, int[] columns, int first, int last, int target, int column)
    {
        for (var i = first; i <= last; i++)
        {
            if ((columns[i - first] == column) && (pieces[i].Start < pieces[target].End) && (pieces[i].End > pieces[target].Start))
            {
                return true;
            }
        }

        return false;
    }

    private readonly record struct Piece(CalendarItem Item, int Start, int End, bool IsStart, bool IsEnd, int Order);

    private readonly record struct Span(CalendarItem Item, int Column, int End, bool IsStart, bool IsEnd, int Order);
}
