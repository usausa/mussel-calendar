namespace MusselCalendar;

using MusselCalendar.Internal;

public sealed class CalendarLayoutTests
{
    private static readonly DateOnly Monday = new(2026, 11, 9);

    private static readonly int[] Lengths = [-6, 0, 1, 6, 24, 30, 72];

    private static readonly bool[] Kinds = [false, true];

    [Fact]
    public void TimedItemEndingAtMidnightStaysOnOneDay()
    {
        var item = Timed("a", Monday, 22, 24);

        Assert.Equal(1, CalendarLayout.DayCount(item));
        Assert.False(CalendarLayout.InAllDayLane(item));
    }

    [Fact]
    public void AnAllDayItemEndsAfterItsLastDayAndAReversedItemAtItsStart()
    {
        var start = Monday.ToDateTime(TimeOnly.MinValue);

        Assert.Equal(start.AddHours(10), CalendarLayout.EndTime(Timed("timed", Monday, 9, 10)));
        Assert.Equal(start.AddHours(10), CalendarLayout.EndTime(Timed("reversed", Monday, 10, 9)));
        Assert.Equal(start.AddDays(2), CalendarLayout.EndTime(new CalendarItem { Id = "all", Title = "all", Start = start.AddHours(9), End = start.AddDays(2).AddHours(1), AllDay = true }));
        Assert.Equal(start.AddDays(1), CalendarLayout.EndTime(new CalendarItem { Id = "zero", Title = "zero", Start = start, End = start, AllDay = true }));
    }

    [Fact]
    public void ZeroLengthAndReversedItemsStayOnTheirStartDay()
    {
        var start = Monday.ToDateTime(TimeOnly.MinValue);
        CalendarItem[] items =
        [
            new() { Id = "zero", Title = "zero", Start = start, End = start },
            new() { Id = "reversed", Title = "reversed", Start = start.AddHours(10), End = start.AddHours(-2) }
        ];

        var segments = Segments(items, CalendarLayout.DaysOf(Monday.AddDays(-1), 2));

        Assert.Equal((1, 0, 15), segments.Where(static x => x.Item.Id == "zero").Select(static x => (x.Day, x.StartMinute, x.EndMinute)).Single());
        Assert.Equal((1, 600, 615), segments.Where(static x => x.Item.Id == "reversed").Select(static x => (x.Day, x.StartMinute, x.EndMinute)).Single());
    }

    [Fact]
    public void LongTimedItemGoesToAllDayLane()
    {
        Assert.True(CalendarLayout.InAllDayLane(Timed("a", Monday, 9, 33)));
        Assert.True(CalendarLayout.InAllDayLane(AllDay("b", Monday, 1)));
    }

    [Fact]
    public void ItemsStartingTogetherShareTheWidth()
    {
        var segments = Segments([Timed("a", Monday, 10, 11), Timed("b", Monday, 10, 12)], [Monday]);

        var a = segments.Single(x => x.Item.Id == "a");
        var b = segments.Single(x => x.Item.Id == "b");
        Assert.Equal((0.5, 0.5), (a.Left, a.Width));
        Assert.Equal((0, 0.5), (b.Left, b.Width));
    }

    [Fact]
    public void ItemExpandsToTheRightUntilACollision()
    {
        var segments = Segments([Timed("a", Monday, 10, 11), Timed("b", Monday, 10.5, 11.5), Timed("c", Monday, 11, 12), Timed("d", Monday, 14, 15)], [Monday]);

        Assert.Equal((0, 0.5), Position(segments, "a"));
        Assert.Equal((0.5, 0.5), Position(segments, "b"));
        Assert.Equal((0, 0.5), Position(segments, "c"));
        Assert.Equal((0, 1), Position(segments, "d"));
    }

    [Fact]
    public void StackModeWidensItemsUnderLaterOnes()
    {
        var segments = Segments([Timed("a", Monday, 10, 12), Timed("b", Monday, 10.5, 11)], [Monday], CalendarOverlapMode.Stack);

        var a = segments.Single(x => x.Item.Id == "a");
        var b = segments.Single(x => x.Item.Id == "b");
        Assert.Equal(0.85, a.Width, 3);
        Assert.True(b.Layer > a.Layer);
    }

    [Fact]
    public void ItemCrossingMidnightIsSplitByDay()
    {
        var segments = Segments([Timed("a", Monday, 22, 26)], CalendarLayout.DaysOf(Monday, 2));

        Assert.Collection(
            segments,
            static x => Assert.Equal((0, 1320, 1440, true, false), (x.Day, x.StartMinute, x.EndMinute, x.IsStart, x.IsEnd)),
            static x => Assert.Equal((1, 0, 120, false, true), (x.Day, x.StartMinute, x.EndMinute, x.IsStart, x.IsEnd)));
    }

    [Fact]
    public void ItemsAreCutAtTheEndsOfTheHours()
    {
        CalendarItem[] items =
        [
            Timed("early", Monday, 6, 8),
            Timed("into", Monday, 7, 9),
            Timed("inside", Monday, 8, 18),
            Timed("out-of", Monday, 17, 19.5),
            Timed("over", Monday, 5, 20),
            Timed("late", Monday, 18, 19),
            Timed("night", Monday, 22, 33)
        ];

        var segments = CalendarLayout.BuildTimed(items, CalendarLayout.ColumnsOf([Monday, Monday.AddDays(1)], []), new HourRange(8, 18), 15, CalendarOverlapMode.Columns);

        Assert.Equal(
            [("inside", 0, 480, 1080, true, true), ("into", 0, 480, 540, false, true), ("night", 1, 480, 540, false, true), ("out-of", 0, 1020, 1080, true, false), ("over", 0, 480, 1080, false, false)],
            segments.OrderBy(static x => x.Item.Id, StringComparer.Ordinal).Select(static x => (x.Item.Id, x.Day, x.StartMinute, x.EndMinute, x.IsStart, x.IsEnd)));
    }

    [Fact]
    public void ItemsWhollyOutsideTheHoursAreCountedInTheirColumns()
    {
        CalendarResource[] resources = [new() { Id = "r1", Title = "r1" }, new() { Id = "r2", Title = "r2" }];
        CalendarItem[] items =
        [
            Timed("early", Monday, 6, 8),
            Timed("at", Monday, 0, 0),
            Timed("into", Monday, 7, 9),
            Timed("late", Monday, 18, 19),
            Timed("night", Monday, 22, 26),
            Timed("long", Monday, 20, 44),
            AllDay("day", Monday, 1)
        ];
        var other = Timed("other", Monday, 19, 20);
        foreach (var item in items)
        {
            item.ResourceIds = ["r1"];
        }

        other.ResourceIds = ["r2"];

        Assert.Equal(
            [(2, 2), (0, 1), (1, 0), (0, 0)],
            CalendarLayout.CountOutside([.. items, other], CalendarLayout.ColumnsOf([Monday, Monday.AddDays(1)], resources), new HourRange(8, 18)));
    }

    [Fact]
    public void BarsAreStackedInLanesAndClippedToTheRange()
    {
        var bars = CalendarLayout.BuildBars([AllDay("a", Monday.AddDays(-2), 4), AllDay("b", Monday.AddDays(1), 2), AllDay("c", Monday.AddDays(5), 4)], CalendarLayout.DaysOf(Monday, 7), out var lanes);

        Assert.Equal(2, lanes);
        Assert.Equal((0, 2, 0, false, true), Bar(bars, "a"));
        Assert.Equal((1, 2, 1, true, true), Bar(bars, "b"));
        Assert.Equal((5, 2, 0, true, false), Bar(bars, "c"));
    }

    [Fact]
    public void MonthWeekCollapsesTheLastLaneIntoMore()
    {
        var wednesday = Monday.AddDays(2);
        var week = CalendarLayout.BuildMonthWeek(
            [Timed("a", wednesday, 9, 10), Timed("b", wednesday, 10, 11), Timed("c", wednesday, 11, 12), Timed("d", wednesday, 12, 13), AllDay("e", Monday.AddDays(4), 1)],
            CalendarLayout.DaysOf(Monday.AddDays(-1), 7),
            3);

        Assert.Equal(2, week.Bars.Count(x => x.Column == 3));
        Assert.Equal(2, week.More[3]);
        Assert.Single(week.Bars, x => x.Item.Id == "e");
        Assert.Equal(0, week.More[5]);
    }

    [Fact]
    public void BarAcrossAnOverflowingDayIsHiddenOnAllItsDays()
    {
        var week = CalendarLayout.BuildMonthWeek(
            [AllDay("a1", Monday, 2), AllDay("a2", Monday, 2), AllDay("a3", Monday, 2), AllDay("long", Monday.AddDays(1), 2)],
            CalendarLayout.DaysOf(Monday, 7),
            3);

        Assert.Equal(["a1", "a2"], week.Bars.Select(static x => x.Item.Id).Order(StringComparer.Ordinal));
        Assert.Equal(1, week.More[0]);
        Assert.Equal(2, week.More[1]);
        Assert.Equal(1, week.More[2]);
    }

    [Fact]
    public void HiddenDaysOfTheWeekAreLeftOutUnlessEveryDayIsHidden()
    {
        Assert.Equal([Monday, Monday.AddDays(1), Monday.AddDays(2), Monday.AddDays(3), Monday.AddDays(4)], CalendarLayout.DaysOf(Monday.AddDays(-1), 7, [DayOfWeek.Saturday, DayOfWeek.Sunday]));
        Assert.Equal(7, CalendarLayout.DaysOf(Monday, 7, Enum.GetValues<DayOfWeek>()).Count);
        Assert.Equal(7, CalendarLayout.DaysOf(Monday, 7, []).Count);
    }

    [Fact]
    public void BarsJoinTheShownDaysAcrossHiddenDays()
    {
        var days = CalendarLayout.DaysOf(Monday.AddDays(-1), 14, [DayOfWeek.Saturday, DayOfWeek.Sunday]);
        var bars = CalendarLayout.BuildBars([AllDay("weekend", Monday.AddDays(4), 4), AllDay("saturday", Monday.AddDays(5), 1), AllDay("from-sunday", Monday.AddDays(6), 2)], days, out _);

        Assert.Equal((4, 2, 0, true, true), Bar(bars, "weekend"));
        Assert.DoesNotContain(bars, static x => x.Item.Id == "saturday");
        Assert.Equal((5, 1, 1, false, true), Bar(bars, "from-sunday"));
    }

    [Fact]
    public void CountDaysStaysInRange()
    {
        var range = new CalendarRange(new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1));
        CalendarItem[] items =
        [
            AllDay("trip", new DateOnly(2025, 12, 30), 4),
            Timed("meeting", new DateOnly(2026, 1, 2), 9, 10),
            AllDay("late", new DateOnly(2026, 12, 31), 3)
        ];

        var counts = CalendarLayout.CountDays(items, range);

        Assert.Equal(
            [(new DateOnly(2026, 1, 1), 1), (new DateOnly(2026, 1, 2), 2), (new DateOnly(2026, 12, 31), 1)],
            counts.OrderBy(static x => x.Key).Select(static x => (x.Key, x.Value)));
    }

    [Fact]
    public void ScheduleClipsItemsToTheRangeAndKeepsTheOrderOfEachDay()
    {
        var range = new CalendarRange(Monday, Monday.AddDays(3));
        CalendarItem[] items =
        [
            Timed("late", Monday.AddDays(1), 15, 16),
            AllDay("trip", Monday.AddDays(-2), 10),
            Timed("early", Monday.AddDays(1), 9, 10),
            Timed("same", Monday.AddDays(1), 9, 11),
            Timed("overnight", Monday, 22, 26),
            AllDay("holiday", Monday.AddDays(1), 1),
            Timed("night", Monday.AddDays(2), 22, 26),
            Timed("after", Monday.AddDays(3), 9, 10)
        ];

        var schedule = CalendarLayout.BuildSchedule(items, range);

        Assert.Equal([Monday, Monday.AddDays(1), Monday.AddDays(2)], schedule.Select(static x => x.Date));
        Assert.Equal(["trip", "overnight"], schedule[0].Items.Select(static x => x.Id));
        Assert.Equal(["trip", "holiday", "overnight", "early", "same", "late"], schedule[1].Items.Select(static x => x.Id));
        Assert.Equal(["trip", "night"], schedule[2].Items.Select(static x => x.Id));
    }

    private static List<TimedSegment> Segments(IReadOnlyList<CalendarItem> items, IReadOnlyList<DateOnly> days, CalendarOverlapMode overlapMode = CalendarOverlapMode.Columns) =>
        CalendarLayout.BuildTimed(items, CalendarLayout.ColumnsOf(days, []), HourRange.Whole, 15, overlapMode);

    private static (double Left, double Width) Position(IEnumerable<TimedSegment> segments, string id)
    {
        var segment = segments.Single(x => x.Item.Id == id);
        return (segment.Left, segment.Width);
    }

    private static (int Column, int Span, int Lane, bool IsStart, bool IsEnd) Bar(IEnumerable<BarSegment> bars, string id)
    {
        var bar = bars.Single(x => x.Item.Id == id);
        return (bar.Column, bar.Span, bar.Lane, bar.IsStart, bar.IsEnd);
    }

    [Fact]
    public void ResourceColumnsGoInsideEachDay()
    {
        CalendarResource[] resources = [new() { Id = "r1", Title = "r1" }, new() { Id = "r2", Title = "r2" }];

        var columns = CalendarLayout.ColumnsOf([Monday, Monday.AddDays(1)], resources);

        Assert.Equal([(Monday, "r1"), (Monday, "r2"), (Monday.AddDays(1), "r1"), (Monday.AddDays(1), "r2")], columns.Select(static x => (x.Day, x.Resource?.Id)));
    }

    [Fact]
    public void TimedItemsShowInEveryColumnOfTheirResources()
    {
        CalendarResource[] resources = [new() { Id = "r1", Title = "r1" }, new() { Id = "r2", Title = "r2" }];
        var one = Timed("one", Monday, 9, 10);
        one.ResourceIds = ["r2"];
        var both = Timed("both", Monday, 11, 12);
        both.ResourceIds = ["r1", "r2"];
        var none = Timed("none", Monday, 13, 14);

        var segments = CalendarLayout.BuildTimed([one, both, none], CalendarLayout.ColumnsOf([Monday], resources), HourRange.Whole, 15, CalendarOverlapMode.Columns);

        Assert.Equal([("both", 0), ("one", 1), ("both", 1)], segments.Select(static x => (x.Item.Id, x.Day)));
    }

    [Fact]
    public void ResourceBarsAreCutByDayAndKeepTheirLanes()
    {
        CalendarResource[] resources = [new() { Id = "r1", Title = "r1" }, new() { Id = "r2", Title = "r2" }];
        var trip = AllDay("trip", Monday, 2);
        trip.ResourceIds = ["r2"];
        var single = AllDay("single", Monday.AddDays(1), 1);
        single.ResourceIds = ["r2"];

        var bars = CalendarLayout.BuildResourceBars([trip, single], [Monday, Monday.AddDays(1)], resources, out var lanes);

        Assert.Equal(2, lanes);
        Assert.Equal([("trip", 1, 0, true, false), ("trip", 3, 0, false, true), ("single", 3, 1, true, true)], bars.Select(static x => (x.Item.Id, x.Column, x.Lane, x.IsStart, x.IsEnd)));
        Assert.All(bars, static x => Assert.Equal((1, "r2"), (x.Span, x.Resource?.Id)));
    }

    [Fact]
    public void TheRangeTakesTheItemsThatReachIntoIt()
    {
        CalendarItem[] items =
        [
            Timed("before", Monday, -2, -1),
            Timed("until", Monday, -2, 0),
            Timed("into", Monday, -2, 1),
            Timed("at", Monday, 0, 0),
            Timed("inside", Monday, 9, 10),
            Timed("last", Monday, 23, 26),
            Timed("next", Monday, 24, 25)
        ];

        Assert.Equal(["into", "at", "inside", "last"], CalendarLayout.InRange(items, new CalendarRange(Monday, Monday.AddDays(1))).Select(static x => x.Id));
    }

    [Fact]
    public void ItemsOutOfTheRangeDoNotChangeItsLayout()
    {
        var range = new CalendarRange(Monday, Monday.AddDays(7));
        var days = CalendarLayout.DaysOf(range.Start, range.Days);
        var items = Around(Monday);

        var shown = CalendarLayout.InRange(items, range);

        Assert.InRange(shown.Count, 1, items.Count - 1);
        Assert.Equal(Segments(items, days), Segments(shown, days));
        Assert.Equal(CalendarLayout.BuildMonthWeek(items, days, 3).More, CalendarLayout.BuildMonthWeek(shown, days, 3).More);
        Assert.Equal(CalendarLayout.BuildMonthWeek(items, days, 3).Bars, CalendarLayout.BuildMonthWeek(shown, days, 3).Bars);
        Assert.Equal(CalendarLayout.CountDays(items, range), CalendarLayout.CountDays(shown, range));
        Assert.Equal(CalendarLayout.BuildSchedule(items, range).SelectMany(static x => x.Items, static (day, item) => (day.Date, item.Id)), CalendarLayout.BuildSchedule(shown, range).SelectMany(static x => x.Items, static (day, item) => (day.Date, item.Id)));
    }

    [Fact]
    public void EachBarTakesTheFirstLaneFreeOfTheBarsBeforeIt()
    {
        var bars = CalendarLayout.BuildBars(Around(Monday), CalendarLayout.DaysOf(Monday, 7), out var lanes);

        Assert.Equal(lanes, bars.Max(static x => x.Lane) + 1);
        Assert.All(bars.Index(), x => Assert.Equal(Enumerable.Range(0, lanes).First(lane => !bars.Take(x.Index).Any(y => (y.Lane == lane) && (y.Column < x.Item.Column + x.Item.Span) && (x.Item.Column < y.Column + y.Span))), x.Item.Lane));
    }

    private static List<CalendarItem> Around(DateOnly day)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);
        return
        [
            .. from hour in Enumerable.Range(-12, 52)
               from length in Lengths
               from allDay in Kinds
               select new CalendarItem { Id = $"{hour}/{length}/{allDay}", Title = "item", Start = start.AddHours(6 * hour), End = start.AddHours((6 * hour) + length), AllDay = allDay }
        ];
    }

    private static CalendarItem Timed(string id, DateOnly day, double startHour, double endHour)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);
        return new CalendarItem { Id = id, Title = id, Start = start.AddHours(startHour), End = start.AddHours(endHour) };
    }

    private static CalendarItem AllDay(string id, DateOnly day, int days)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);
        return new CalendarItem { Id = id, Title = id, Start = start, End = start.AddDays(days), AllDay = true };
    }
}
