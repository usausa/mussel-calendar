namespace MusselCalendar;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using MusselCalendar.Internal;

public sealed class MusselCalendarViewTests : BunitContext
{
    private static readonly DateOnly Thursday = new(2026, 11, 12);

    private static readonly Dictionary<DateOnly, CalendarDayMark> Marks = new()
    {
        [new DateOnly(2026, 11, 10)] = new() { Label = "Today", Off = true, Color = "#d93025" },
        [new DateOnly(2026, 11, 11)] = new() { Label = "Holiday", Off = true, Color = "#d93025" },
        [new DateOnly(2026, 11, 12)] = new() { Color = "red; position: fixed" },
        [new DateOnly(2026, 12, 5)] = new() { Label = "Outside", Off = true, Color = "#d93025" }
    };

    public MusselCalendarViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void WeekViewStartsOnFirstDayOfWeek()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.FirstDayOfWeek, DayOfWeek.Monday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        var columns = cut.FindAll(".mc-column");
        Assert.Equal(7, columns.Count);
        Assert.Equal("2026-11-09", columns[0].GetAttribute("data-date"));
    }

    [Fact]
    public void WithoutAFirstDayTheWeekStartsAsInTheCulture()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-EG");
        var cut = Render<MusselCalendarView>(static parameters => parameters.Add(static p => p.Date, Thursday));
        Assert.Equal("2026-11-07", FirstColumn(cut));

        cut.Render(static parameters => parameters.Add(static p => p.Culture, CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal("2026-11-09", FirstColumn(cut));

        cut.Render(static parameters => parameters.Add(static p => p.FirstDayOfWeek, DayOfWeek.Wednesday));
        Assert.Equal("2026-11-11", FirstColumn(cut));

        cut.Render(static parameters => parameters.Add(static p => p.FirstDayOfWeek, null).Add(static p => p.Culture, CultureInfo.GetCultureInfo("ja-JP")));
        Assert.Equal("2026-11-08", FirstColumn(cut));

        static string? FirstColumn(IRenderedComponent<MusselCalendarView> cut) => cut.Find(".mc-column").GetAttribute("data-date");
    }

    [Fact]
    public void TheMonthAndTheYearStartTheWeekAsInTheCulture()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.ShowWeekNumbers, true)
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("de-DE")));

        Assert.Equal("2026-10-26", cut.Find(".mc-month-cell").GetAttribute("data-date"));
        Assert.Equal("44", cut.Find(".mc-week-number").TextContent);

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Year));
        var november = cut.FindAll(".mc-year-grid")[10];
        Assert.Equal(("M", "Montag"), (november.QuerySelector("th")?.TextContent, november.QuerySelector("th")?.GetAttribute("abbr")));
        Assert.Equal(6, november.QuerySelectorAll("tbody tr:first-child .mc-year-blank").Length);
    }

    [Fact]
    public void TheWeeksShowTheirRowsWithoutDaysOutsideAMonth()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Weeks)
            .Add(static p => p.Date, new DateOnly(2026, 11, 19))
            .Add(static p => p.DayMark, static day => Marks.GetValueOrDefault(day))
            .Add(static p => p.TimeProvider, new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.Zero) })
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal(2, cut.FindAll(".mc-month .mc-week").Count);
        Assert.Contains("--mc-weeks: 2", cut.Find(".mc-weeks").GetAttribute("style"), StringComparison.Ordinal);
        Assert.Equal("2026-11-15", cut.Find(".mc-month-cell").GetAttribute("data-date"));
        Assert.Equal(["11/15", "16"], cut.FindAll(".mc-month-cell .mc-date").Take(2).Select(static x => x.TextContent));
        Assert.Equal("2026-11-20", cut.Find(".mc-month-cell.mc-today").GetAttribute("data-date"));

        cut.Render(static parameters => parameters.Add(static p => p.WeekCount, 3).Add(static p => p.MonthDayFormat, "MMM d"));
        Assert.Equal(3, cut.FindAll(".mc-week").Count);
        Assert.Equal(["Nov 15", "Dec 1"], cut.FindAll(".mc-month-cell .mc-date").Select(static x => x.TextContent).Where(static x => x.Length > 2));
        Assert.Empty(cut.FindAll(".mc-outside"));
        Assert.Equal((true, "Outside", "color: #d93025"), MonthDay(cut, "2026-12-05"));

        cut.Render(static parameters => parameters.Add(static p => p.WeekCount, 0));
        Assert.Single(cut.FindAll(".mc-week"));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Month));
        Assert.Equal(["Nov 1", "Dec 1"], cut.FindAll(".mc-month-cell .mc-date").Select(static x => x.TextContent).Where(static x => x.Length > 2));

        cut.Render(static parameters => parameters.Add(static p => p.Date, new DateOnly(2026, 12, 19)));
        Assert.Equal(["29", "30", "Dec 1"], cut.FindAll(".mc-month-cell .mc-date").Take(3).Select(static x => x.TextContent));
    }

    [Fact]
    public async Task TheWeeksTakeTheSettingsOfTheMonth()
    {
        CalendarItem[] items = [Item("a", 9, 10), Item("b", 10, 11), Item("c", 11, 12), Item("d", 12, 13), Item("e", 13, 14)];
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Weeks)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.HiddenDays, [DayOfWeek.Friday, DayOfWeek.Sunday])
            .Add(static p => p.ShowWeekNumbers, true)
            .Add(static p => p.Items, items)
            .Add(static p => p.ItemChanged, changes.Add)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        var bridge = new CalendarScriptBridge(cut.Instance);

        Assert.Equal(["Mon", "Tue", "Wed", "Thu", "Sat"], cut.FindAll(".mc-month-head .mc-weekday").Select(static x => x.TextContent));
        Assert.Equal(["11/9", "10", "11", "12", "14"], cut.FindAll(".mc-month-cell .mc-date").Take(5).Select(static x => x.TextContent));
        Assert.Equal(["46", "47"], cut.FindAll(".mc-week-number").Select(static x => x.TextContent));
        Assert.Equal("+3", cut.Find(".mc-more").TextContent);

        await cut.InvokeAsync(() => bridge.OnMonthLanes(6));
        Assert.Equal(5, cut.FindAll(".mc-bar").Count);
        Assert.Empty(cut.FindAll(".mc-more"));

        await cut.InvokeAsync(() => bridge.OnStepAsync("a", 1));
        Assert.Equal(Thursday.AddDays(2).ToDateTime(new TimeOnly(9, 0)), Assert.Single(changes).Start);
    }

    [Fact]
    public async Task TheLanesAreFittedAgainWhenTheNumberOfWeeksChanges()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarView>(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Weeks).Add(static p => p.Date, Thursday));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("ready", instance.Calls));

        cut.Render(static parameters => parameters.Add(static p => p.WeekCount, 4));

        await cut.WaitForAssertionAsync(() => Assert.Contains("fit", instance.Calls));
    }

    [Fact]
    public void TheWeekdayFormatWritesTheHeadsOfTheTimeGridButNotOfTheMonth()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.FirstDayOfWeek, DayOfWeek.Monday)
            .Add(static p => p.HiddenDays, [DayOfWeek.Saturday, DayOfWeek.Sunday])
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal(["Mon", "Tue", "Wed", "Thu", "Fri"], cut.FindAll(".mc-day-head .mc-weekday").Select(static x => x.TextContent));

        cut.Render(static parameters => parameters.Add(static p => p.WeekdayFormat, "dddd"));
        Assert.Equal(["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"], cut.FindAll(".mc-day-head .mc-weekday").Select(static x => x.TextContent));

        cut.Render(static parameters => parameters.Add(static p => p.WeekdayFormat, "(ddd)").Add(static p => p.Culture, CultureInfo.GetCultureInfo("ja-JP")));
        Assert.Equal(["(月)", "(火)", "(水)", "(木)", "(金)"], cut.FindAll(".mc-day-head .mc-weekday").Select(static x => x.TextContent));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Month));
        Assert.Equal(["月", "火", "水", "木", "金"], cut.FindAll(".mc-month-head .mc-weekday").Select(static x => x.TextContent));
    }

    [Fact]
    public void HiddenDaysLeaveTheWeekAndTheMonthButNotTheOtherViews()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.HiddenDays, [DayOfWeek.Saturday, DayOfWeek.Sunday])
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal(["2026-11-09", "2026-11-10", "2026-11-11", "2026-11-12", "2026-11-13"], cut.FindAll(".mc-column").Select(static x => x.GetAttribute("data-date")));
        Assert.Contains("--mc-days: 5", cut.Find(".mc-timegrid").GetAttribute("style"), StringComparison.Ordinal);
        Assert.Equal(5, cut.FindAll(".mc-allday-cell").Count);

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Month));
        Assert.Equal(["Mon", "Tue", "Wed", "Thu", "Fri"], cut.FindAll(".mc-month-head .mc-weekday").Select(static x => x.TextContent));
        Assert.Contains("--mc-days: 5", cut.Find(".mc-month").GetAttribute("style"), StringComparison.Ordinal);
        Assert.All(cut.FindAll(".mc-week"), static week => Assert.Equal(5, week.QuerySelectorAll(".mc-cell").Length));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Days).Add(static p => p.Date, Thursday));
        Assert.Equal(["2026-11-12", "2026-11-13", "2026-11-16", "2026-11-17"], cut.FindAll(".mc-column").Select(static x => x.GetAttribute("data-date")));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Days).Add(static p => p.Date, Thursday.AddDays(2)));
        Assert.Equal(["2026-11-16", "2026-11-17", "2026-11-18", "2026-11-19"], cut.FindAll(".mc-column").Select(static x => x.GetAttribute("data-date")));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Day).Add(static p => p.Date, Thursday.AddDays(2)));
        Assert.Equal(["2026-11-14"], cut.FindAll(".mc-column").Select(static x => x.GetAttribute("data-date")));
    }

    [Fact]
    public async Task AFailedCallBeforeTheScriptIsAttachedDoesNotStopTheRest()
    {
        var runtime = new LateRuntime { Module = { Hold = "attach", Fail = "fit" } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Week)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("attach", runtime.Module.Calls));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Month));
        await cut.InvokeAsync(runtime.Module.Resume.SetResult);

        await cut.WaitForAssertionAsync(() => Assert.Contains("ready", runtime.Module.Calls));
        Assert.Equal(["attach", "fit", "ready"], runtime.Module.Calls);
        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public async Task AFitAskedForWhileTheScriptIsAttachingRunsAfterIt()
    {
        var runtime = new LateRuntime { Module = { Hold = "attach" } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("attach", runtime.Module.Calls));

        cut.Render(static parameters => parameters.Add(static p => p.Date, new DateOnly(2026, 2, 12)));
        await cut.InvokeAsync(runtime.Module.Resume.SetResult);

        await cut.WaitForAssertionAsync(() => Assert.Contains("fit", runtime.Module.Calls));
    }

    [Fact]
    public async Task DisposingTellsTheScriptAndReleasesIt()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarView>(static parameters => parameters.Add(static p => p.Date, Thursday));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("ready", instance.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        Assert.Equal(["attach"], runtime.Module.Calls);
        Assert.Contains("dispose", instance.Calls);
        Assert.True(instance.Released);
        Assert.True(runtime.Module.Released);
    }

    [Fact]
    public async Task AFailedDisposeStillReleasesTheScript()
    {
        var instance = new LateModule { Fail = "dispose" };
        var runtime = new LateRuntime { Module = { Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarView>(static parameters => parameters.Add(static p => p.Date, Thursday));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("ready", instance.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        Assert.Contains("dispose", instance.Calls);
        Assert.True(instance.Released);
        Assert.True(runtime.Module.Released);
    }

    [Fact]
    public async Task TheScriptThatArrivesAfterTheViewIsGoneIsReleased()
    {
        var runtime = new LateRuntime();
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarView>(static parameters => parameters.Add(static p => p.Date, Thursday));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));

        await cut.WaitForAssertionAsync(() => Assert.True(runtime.Module.Released));
        Assert.DoesNotContain("attach", runtime.Module.Calls);
    }

    [Fact]
    public async Task DisposingWhileTheScriptIsAttachingReleasesWhatAttachReturns()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Hold = "attach", Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarView>(static parameters => parameters.Add(static p => p.Date, Thursday));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Equal(["attach"], runtime.Module.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        await cut.InvokeAsync(runtime.Module.Resume.SetResult);

        await cut.WaitForAssertionAsync(() => Assert.True(instance.Released));
        Assert.False(Renderer.UnhandledException.IsCompleted);
        Assert.Equal(["dispose"], instance.Calls);
        Assert.True(runtime.Module.Released);
    }

    [Fact]
    public async Task DisposingWhileACallThatWaitedRunsStopsTheRest()
    {
        var runtime = new LateRuntime { Module = { Hold = "fit" } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Week)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Month));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("fit", runtime.Module.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        await cut.InvokeAsync(runtime.Module.Resume.SetResult);

        Assert.DoesNotContain("ready", runtime.Module.Calls);
        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public void MonthViewRendersWholeWeeks()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal(5, cut.FindAll(".mc-week").Count);
        Assert.Equal(35, cut.FindAll(".mc-month-cell").Count);
    }

    [Fact]
    public void MonthViewShowsMoreForHiddenItems()
    {
        CalendarItem[] items = [Item("a", 9, 10), Item("b", 10, 11), Item("c", 11, 12), Item("d", 12, 13)];

        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal("+2", cut.Find(".mc-more").TextContent);
        Assert.Equal(2, cut.FindAll(".mc-bar").Count);
    }

    [Fact]
    public void ColorsThatAreNotSafeInStylesAreLeftOut()
    {
        var plain = Item("a", 9, 10);
        plain.Color = "#5794f2";
        var hostile = Item("b", 11, 12);
        hostile.Color = "red; position: fixed; inset: 0; z-index: 9999";

        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, [plain, hostile]));

        var styles = cut.FindAll(".mc-event").Select(static x => x.GetAttribute("style") ?? string.Empty).ToList();
        Assert.Contains(styles, static x => x.Contains("--mc-color: #5794f2;", StringComparison.Ordinal));
        Assert.DoesNotContain(styles, static x => x.Contains("position", StringComparison.Ordinal));
    }

    [Fact]
    public void MarksShadeDaysOffAndColorDatesButNotTodayOrOtherMonths()
    {
        var cut = RenderWithMarks(CalendarViewKind.Month, Thursday);

        Assert.Equal((true, "Holiday", "color: #d93025"), MonthDay(cut, "2026-11-11"));
        Assert.Equal((true, "Today", null), MonthDay(cut, "2026-11-10"));
        Assert.Equal((false, "Outside", null), MonthDay(cut, "2026-12-05"));
        Assert.Equal((false, null, null), MonthDay(cut, "2026-11-12"));
        Assert.Equal((false, null, null), MonthDay(cut, "2026-11-13"));
    }

    [Fact]
    public void DaysOffShadeTheirColumnsAndAllDayCells()
    {
        var cut = RenderWithMarks(CalendarViewKind.Week, Thursday);

        Assert.Equal(["2026-11-10", "2026-11-11"], cut.FindAll(".mc-column.mc-off").Select(static x => x.GetAttribute("data-date")));
        Assert.Equal(["2026-11-10", "2026-11-11"], cut.FindAll(".mc-allday-cell.mc-off").Select(static x => x.GetAttribute("data-date")));
        Assert.Empty(cut.FindAll(".mc-day-head.mc-off"));
        var dates = cut.FindAll(".mc-head .mc-date");
        Assert.Equal(("Today", null), (dates[2].GetAttribute("title"), dates[2].GetAttribute("style")));
        Assert.Equal(("Holiday", "color: #d93025"), (dates[3].GetAttribute("title"), dates[3].GetAttribute("style")));
        Assert.Equal((null, null), (dates[4].GetAttribute("title"), dates[4].GetAttribute("style")));
    }

    [Fact]
    public void MarksNameAndColorTheDatesOfTheScheduleAndTheYear()
    {
        CalendarItem[] items =
        [
            new() { Id = "a", Title = "a", Start = new DateOnly(2026, 11, 10).ToDateTime(new TimeOnly(9, 0)), End = new DateOnly(2026, 11, 10).ToDateTime(new TimeOnly(10, 0)) },
            new() { Id = "b", Title = "b", Start = new DateOnly(2026, 11, 11).ToDateTime(new TimeOnly(9, 0)), End = new DateOnly(2026, 11, 11).ToDateTime(new TimeOnly(10, 0)) }
        ];

        var schedule = RenderWithMarks(CalendarViewKind.Schedule, new DateOnly(2026, 11, 10), items);
        var year = RenderWithMarks(CalendarViewKind.Year, Thursday);

        var dates = schedule.FindAll(".mc-schedule-date .mc-date");
        Assert.Equal(("Today", null), (dates[0].GetAttribute("title"), dates[0].GetAttribute("style")));
        Assert.Equal(("Holiday", "color: #d93025"), (dates[1].GetAttribute("title"), dates[1].GetAttribute("style")));
        Assert.Empty(schedule.FindAll(".mc-off"));
        var today = year.Find("td[data-date='2026-11-10']");
        var holiday = year.Find("td[data-date='2026-11-11']");
        Assert.Equal(("Today", null), (today.GetAttribute("title"), today.QuerySelector("span")?.GetAttribute("style")));
        Assert.Equal(("Holiday", "color: #d93025"), (holiday.GetAttribute("title"), holiday.QuerySelector("span")?.GetAttribute("style")));
        Assert.Empty(year.FindAll(".mc-off"));
    }

    [Fact]
    public void TitlesOfItemsShowAsTooltips()
    {
        CalendarItem[] items =
        [
            Item("timed", 9, 10),
            new() { Id = "allDay", Title = "allDay", Start = Thursday.ToDateTime(TimeOnly.MinValue), End = Thursday.AddDays(1).ToDateTime(TimeOnly.MinValue), AllDay = true }
        ];

        var week = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));
        var month = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));

        Assert.Equal(["timed"], week.FindAll(".mc-event-title").Select(static x => x.GetAttribute("title")));
        Assert.Equal(["allDay"], week.FindAll(".mc-bar-title").Select(static x => x.GetAttribute("title")));
        Assert.Equal(["allDay", "timed"], month.FindAll(".mc-bar-title").Select(static x => x.GetAttribute("title")).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void BarsOfTimedItemsInTheAllDayLaneCarryTheirTimes()
    {
        CalendarItem[] items =
        [
            new() { Id = "long", Title = "long", Start = Thursday.ToDateTime(new TimeOnly(9, 0)), End = Thursday.AddDays(1).ToDateTime(new TimeOnly(9, 0)) },
            new() { Id = "allDay", Title = "allDay", Start = Thursday.ToDateTime(TimeOnly.MinValue), End = Thursday.AddDays(1).ToDateTime(TimeOnly.MinValue), AllDay = true }
        ];

        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));
        var timed = cut.Find(".mc-bar[data-id='long']");
        var allDay = cut.Find(".mc-bar[data-id='allDay']");

        Assert.Equal("2026-11-12T09:00:00", timed.GetAttribute("data-start"));
        Assert.Equal("2026-11-13T09:00:00", timed.GetAttribute("data-end"));
        Assert.Null(allDay.GetAttribute("data-start"));
        Assert.Null(allDay.GetAttribute("data-end"));
    }

    [Fact]
    public void OnlyBarsOfTimedItemsCarryTheirTimesInTheMonth()
    {
        CalendarItem[] items =
        [
            Item("night", 22, 26),
            Item("chip", 9, 10),
            new() { Id = "allDay", Title = "allDay", Start = Thursday.ToDateTime(TimeOnly.MinValue), End = Thursday.AddDays(2).ToDateTime(TimeOnly.MinValue), AllDay = true }
        ];

        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));

        Assert.Equal(
            [("allDay", null, null), ("chip", null, null), ("night", "2026-11-12T22:00:00", "2026-11-13T02:00:00")],
            cut.FindAll(".mc-bar").Select(static x => (x.GetAttribute("data-id"), x.GetAttribute("data-start"), x.GetAttribute("data-end"))).Order());
    }

    [Fact]
    public void TheMonthWritesTheIsoWeekOfTheThursdayOfEachRow()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.ShowWeekNumbers, true)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Single(cut.FindAll(".mc-month.mc-week-numbers .mc-month-head .mc-week-number-head"));
        var numbers = cut.FindAll(".mc-weeks > .mc-week-number").Select(static x => x.TextContent).ToList();
        Assert.Equal(cut.FindAll(".mc-week").Count, numbers.Count);
        Assert.Equal(["45", "46", "47", "48", "49"], numbers.Take(5));

        cut.Render(static parameters => parameters.Add(static p => p.HiddenDays, [DayOfWeek.Monday]));
        Assert.Equal(["45", "46", "47", "48", "49"], cut.FindAll(".mc-week-number").Select(static x => x.TextContent).Take(5));

        cut.Render(static parameters => parameters.Add(static p => p.HiddenDays, []).Add(static p => p.Date, new DateOnly(2027, 1, 15)));
        Assert.Equal(["53", "1", "2"], cut.FindAll(".mc-week-number").Select(static x => x.TextContent).Take(3));

        cut.Render(static parameters => parameters.Add(static p => p.ShowWeekNumbers, false));
        Assert.Empty(cut.FindAll(".mc-week-numbers, .mc-week-number, .mc-week-number-head"));
    }

    [Fact]
    public void ShortItemUsesOneLine()
    {
        CalendarItem[] items = [Item("a", 9, 9.25)];

        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));

        Assert.Single(cut.FindAll(".mc-event.mc-short"));
    }

    [Fact]
    public void TheLocationOfATimedItemGoesUnderItsTimeUnlessTheItemIsShort()
    {
        var tall = Item("tall", 9, 10);
        tall.Location = "Room 1";
        var low = Item("low", 11, 11.25);
        low.Location = "Room 2";
        var empty = Item("empty", 15, 16);
        empty.Location = string.Empty;
        CalendarItem[] items = [tall, low, Item("none", 13, 14), empty];

        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));

        var location = cut.Find(".mc-event[data-id='tall'] .mc-event-location");
        Assert.Equal("Room 1", location.TextContent);
        Assert.Equal("Room 1", location.GetAttribute("title"));
        Assert.Equal("mc-event-time", location.PreviousElementSibling!.ClassName);
        Assert.Empty(cut.FindAll(".mc-event[data-id='low'] .mc-event-location"));
        Assert.Empty(cut.FindAll(".mc-event[data-id='none'] .mc-event-location"));
        Assert.Empty(cut.FindAll(".mc-event[data-id='empty'] .mc-event-location"));
        Assert.EndsWith(", Room 1", cut.Find(".mc-event[data-id='tall']").GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.EndsWith(", Room 2", cut.Find(".mc-event[data-id='low']").GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.All(cut.FindAll(".mc-event[data-id='none'], .mc-event[data-id='empty']"), static x => Assert.False(x.GetAttribute("aria-label")!.EndsWith(", ", StringComparison.Ordinal)));
    }

    [Fact]
    public void TheLocationIsReadButNotWrittenOutsideTheTimeGrid()
    {
        var allDay = new CalendarItem { Id = "allDay", Title = "Trip", Location = "Osaka", Start = Thursday.ToDateTime(TimeOnly.MinValue), End = Thursday.AddDays(1).ToDateTime(TimeOnly.MinValue), AllDay = true };
        var timed = Item("timed", 9, 10);
        timed.Location = "Room 1";
        CalendarItem[] items = [allDay, timed];

        var week = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));
        var month = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));
        var schedule = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));

        Assert.EndsWith(", Osaka", week.Find(".mc-bar[data-id='allDay']").GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.DoesNotContain("Osaka", week.Find(".mc-bar[data-id='allDay']").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Osaka", month.Find(".mc-month").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Room 1", month.Find(".mc-month").TextContent, StringComparison.Ordinal);
        Assert.All(schedule.FindAll(".mc-schedule-item"), static x => Assert.DoesNotContain("Room 1", x.TextContent, StringComparison.Ordinal));
        Assert.EndsWith(", Room 1", schedule.Find(".mc-schedule-item[data-id='timed']").GetAttribute("aria-label"), StringComparison.Ordinal);
    }

    [Fact]
    public void EveryKindOfItemCarriesItsResponseButAnAcceptedOne()
    {
        var declined = Item("declined", 9, 10);
        declined.Response = CalendarResponse.Declined;
        var waiting = Item("waiting", 11, 12);
        waiting.Response = CalendarResponse.NeedsAction;
        var trip = new CalendarItem { Id = "trip", Title = "Trip", Start = Thursday.ToDateTime(TimeOnly.MinValue), End = Thursday.AddDays(2).ToDateTime(TimeOnly.MinValue), AllDay = true, Response = CalendarResponse.Tentative };
        var accepted = Item("accepted", 13, 14);
        CalendarItem[] items = [declined, waiting, trip, accepted];

        var week = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));
        var month = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.MonthLanes, 6)
            .Add(static p => p.Items, items));
        var schedule = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));

        Assert.Equal("declined", week.Find(".mc-event[data-id='declined']").GetAttribute("data-response"));
        Assert.Equal("needs-action", week.Find(".mc-event[data-id='waiting']").GetAttribute("data-response"));
        Assert.Equal("tentative", week.Find(".mc-allday .mc-bar[data-id='trip']").GetAttribute("data-response"));
        Assert.Null(week.Find(".mc-event[data-id='accepted']").GetAttribute("data-response"));
        Assert.Equal("declined", month.Find(".mc-bar.mc-chip[data-id='declined']").GetAttribute("data-response"));
        Assert.Equal("tentative", month.Find(".mc-bar[data-id='trip']").GetAttribute("data-response"));
        Assert.Null(month.Find(".mc-bar[data-id='accepted']").GetAttribute("data-response"));
        Assert.Equal("needs-action", schedule.Find(".mc-schedule-item[data-id='waiting']").GetAttribute("data-response"));
        Assert.All(schedule.FindAll(".mc-schedule-item[data-id='trip']"), static x => Assert.Equal("tentative", x.GetAttribute("data-response")));
        Assert.Null(schedule.Find(".mc-schedule-item[data-id='accepted']").GetAttribute("data-response"));
    }

    [Fact]
    public void TheResponseIsReadLastAndAnAcceptedOneIsNotRead()
    {
        var waiting = Item("waiting", 9, 10);
        waiting.Response = CalendarResponse.NeedsAction;
        waiting.Location = "Room 1";
        var maybe = Item("maybe", 11, 12);
        maybe.Response = CalendarResponse.Tentative;
        var declined = Item("declined", 13, 14);
        declined.Response = CalendarResponse.Declined;
        var accepted = Item("accepted", 15, 16);
        CalendarItem[] items = [waiting, maybe, declined, accepted];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        string LabelOf(string id) => cut.Find($".mc-event[data-id='{id}']").GetAttribute("aria-label") ?? string.Empty;

        Assert.EndsWith(", Room 1, Not responded", LabelOf("waiting"), StringComparison.Ordinal);
        Assert.EndsWith("12:00, Maybe", LabelOf("maybe"), StringComparison.Ordinal);
        Assert.EndsWith("14:00, Declined", LabelOf("declined"), StringComparison.Ordinal);
        Assert.EndsWith("16:00", LabelOf("accepted"), StringComparison.Ordinal);

        cut.Render(static parameters => parameters
            .Add(static p => p.NeedsActionText, "Awaiting")
            .Add(static p => p.TentativeText, "Perhaps")
            .Add(static p => p.DeclinedText, string.Empty));

        Assert.EndsWith(", Room 1, Awaiting", LabelOf("waiting"), StringComparison.Ordinal);
        Assert.EndsWith("12:00, Perhaps", LabelOf("maybe"), StringComparison.Ordinal);
        Assert.EndsWith("14:00", LabelOf("declined"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MoveRaisesItemChanged()
    {
        var item = Item("a", 9, 10);
        CalendarItemChangeEventArgs? changed = null;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { item })
            .Add(static p => p.ItemChanged, e => changed = e));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnMoveAsync("a", "2026-11-13T12:00:00", "2026-11-13T13:00:00", false, null, null));

        Assert.NotNull(changed);
        Assert.Same(item, changed.Item);
        Assert.Equal((new DateTime(2026, 11, 13, 12, 0, 0), new DateTime(2026, 11, 13, 13, 0, 0), false), (changed.Start, changed.End, changed.AllDay));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnMoveAsync("a", "2026-11-14T00:00:00", "2026-11-15T00:00:00", true, null, null));
        Assert.Equal((new DateTime(2026, 11, 14), new DateTime(2026, 11, 15), true), (changed.Start, changed.End, changed.AllDay));
    }

    [Fact]
    public async Task MoveKeepsTheKindOfTheTimes()
    {
        var item = Item("a", 9, 10);
        item.Start = DateTime.SpecifyKind(item.Start, DateTimeKind.Local);
        item.End = DateTime.SpecifyKind(item.End, DateTimeKind.Local);
        CalendarItemChangeEventArgs? changed = null;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { item })
            .Add(static p => p.ItemChanged, e => changed = e));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnMoveAsync("a", "2026-11-13T12:00:00", "2026-11-13T13:00:00", false, null, null));

        Assert.Equal((DateTimeKind.Local, DateTimeKind.Local), (changed?.Start.Kind, changed?.End.Kind));
    }

    [Fact]
    public async Task AMoveInTheTimeGridKeepsTheLengthToTheTick()
    {
        var item = Item("a", 9, 10);
        item.Start = item.Start.AddSeconds(30);
        item.End = item.End.AddSeconds(45).AddTicks(5);
        CalendarItemChangeEventArgs? changed = null;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { item })
            .Add(static p => p.ItemChanged, e => changed = e));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnMoveAsync("a", "2026-11-13T12:00:00", null, false, null, null));

        var start = new DateTime(2026, 11, 13, 12, 0, 0);
        Assert.Equal((start, start + (item.End - item.Start), false), (changed?.Start, changed?.End, changed?.AllDay));
    }

    [Fact]
    public async Task AResizeKeepsTheOtherEndToTheTick()
    {
        var item = Item("a", 9, 10);
        item.Start = DateTime.SpecifyKind(item.Start.AddSeconds(30).AddTicks(5), DateTimeKind.Utc);
        item.End = DateTime.SpecifyKind(item.End.AddTicks(7), DateTimeKind.Local);
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { item })
            .Add(static p => p.ItemChanged, changes.Add));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", null, "2026-11-12T10:30:00"));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", null, "2026-11-12T09:00:00"));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", "2026-11-12T08:15:00", null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", "2026-11-12T10:15:00", null));

        Assert.Equal(
            [(item.Start, new DateTime(2026, 11, 12, 10, 30, 0), false), (new DateTime(2026, 11, 12, 8, 15, 0), item.End, false)],
            changes.Select(static x => (x.Start, x.End, x.AllDay)));
        Assert.All(changes, static x => Assert.Equal((DateTimeKind.Utc, DateTimeKind.Local), (x.Start.Kind, x.End.Kind)));
    }

    [Fact]
    public async Task TheEndsOfAnAllDayItemMoveByDaysAndLeaveOneDay()
    {
        var day = Thursday.ToDateTime(TimeOnly.MinValue);
        var item = new CalendarItem { Id = "a", Title = "a", Start = DateTime.SpecifyKind(day, DateTimeKind.Utc), End = DateTime.SpecifyKind(day.AddDays(3), DateTimeKind.Local), AllDay = true };
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { item })
            .Add(static p => p.ItemChanged, changes.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", false, 2));
        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", false, -2));
        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", false, -3));
        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", true, -7));
        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", true, 2));
        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", true, 3));

        Assert.Equal([(day, day.AddDays(5)), (day, day.AddDays(1)), (day.AddDays(-7), day.AddDays(3)), (day.AddDays(2), day.AddDays(3))], changes.Select(static x => (x.Start, x.End)));
        Assert.All(changes, static x => Assert.Equal((DateTimeKind.Utc, DateTimeKind.Local, true), (x.Start.Kind, x.End.Kind, x.AllDay)));
    }

    [Fact]
    public async Task AnAllDayItemWithoutALengthIsResizedFromTheDayItShows()
    {
        var day = Thursday.ToDateTime(TimeOnly.MinValue);
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { new CalendarItem { Id = "a", Title = "a", Start = day, End = day, AllDay = true } })
            .Add(static p => p.ItemChanged, changes.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", true, -1));
        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", false, 1));

        Assert.Equal([(day.AddDays(-1), day.AddDays(1)), (day, day.AddDays(2))], changes.Select(static x => (x.Start, x.End)));
    }

    [Fact]
    public async Task TheEndsOfATimedItemMoveByDaysAndKeepTheirTimes()
    {
        var start = Thursday.ToDateTime(new TimeOnly(15, 0)).AddTicks(3);
        var end = Thursday.AddDays(2).ToDateTime(new TimeOnly(9, 0)).AddTicks(5);
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { new CalendarItem { Id = "a", Title = "a", Start = start, End = end } })
            .Add(static p => p.ItemChanged, changes.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", false, 2));
        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", false, -1));
        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", false, -2));
        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", true, 1));
        await cut.InvokeAsync(() => bridge.OnResizeDaysAsync("a", true, 2));

        Assert.Equal([(start, end.AddDays(2), false), (start, end.AddDays(-1), false), (start.AddDays(1), end, false)], changes.Select(static x => (x.Start, x.End, x.AllDay)));
    }

    [Fact]
    public async Task KeysMoveTheEndOfABarByShownDays()
    {
        var thursday = Thursday.ToDateTime(TimeOnly.MinValue);
        var allDay = new CalendarItem { Id = "a", Title = "a", Start = thursday, End = thursday.AddDays(2), AllDay = true };
        var timed = new CalendarItem { Id = "b", Title = "b", Start = thursday.AddHours(10), End = thursday.AddDays(4).AddHours(15) };
        var day = new CalendarItem { Id = "c", Title = "c", Start = thursday, End = thursday.AddDays(1), AllDay = true };
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.HiddenDays, [DayOfWeek.Saturday, DayOfWeek.Sunday])
            .Add(static p => p.Items, new[] { allDay, timed, day })
            .Add(static p => p.ItemChanged, changes.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(() => bridge.OnExtendDaysAsync("a", 1));
        await cut.InvokeAsync(() => bridge.OnExtendDaysAsync("a", -1));
        await cut.InvokeAsync(() => bridge.OnExtendDaysAsync("b", 1));
        await cut.InvokeAsync(() => bridge.OnExtendDaysAsync("b", -1));
        await cut.InvokeAsync(() => bridge.OnExtendDaysAsync("c", -1));

        Assert.Equal(
            [("a", thursday, thursday.AddDays(5)), ("a", thursday, thursday.AddDays(1)), ("b", timed.Start, timed.End.AddDays(1)), ("b", timed.Start, timed.End.AddDays(-3))],
            changes.Select(static x => (x.Item.Id, x.Start, x.End)));
    }

    [Fact]
    public void ItemsContinueOnTheSideCutAtMidnight()
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { Item("whole", 9, 10), Item("midnight", 22, 24), Item("night", 23.75, 25) }));

        Assert.Equal(["mc-event"], cut.FindAll(".mc-event[data-id='whole']").Select(static x => x.ClassName));
        Assert.Equal(["mc-event"], cut.FindAll(".mc-event[data-id='midnight']").Select(static x => x.ClassName));
        Assert.Equal(["mc-event mc-short mc-continues-down", "mc-event mc-continues-up"], cut.FindAll(".mc-event[data-id='night']").Select(static x => x.ClassName));
    }

    [Fact]
    public async Task KeysMoveATimedItemOrItsEndByASlot()
    {
        var item = Item("a", 9, 10);
        var small = Item("small", 9, 9.4);
        var night = Item("night", 23.75, 24.5);
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { item, small, night })
            .Add(static p => p.ItemChanged, changes.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(() => bridge.OnStepTimeAsync("a", "2026-11-12", 1));
        await cut.InvokeAsync(() => bridge.OnStepTimeAsync("a", "2026-11-12", -1));
        await cut.InvokeAsync(() => bridge.OnExtendAsync("a", "2026-11-12", 1));
        await cut.InvokeAsync(() => bridge.OnExtendAsync("a", "2026-11-12", -1));
        await cut.InvokeAsync(() => bridge.OnExtendAsync("small", "2026-11-12", -1));
        await cut.InvokeAsync(() => bridge.OnExtendAsync("small", "2026-11-12", 1));
        await cut.InvokeAsync(() => bridge.OnStepTimeAsync("night", "2026-11-12", 1));
        await cut.InvokeAsync(() => bridge.OnExtendAsync("night", "2026-11-13", -1));
        cut.Render(static parameters => parameters.Add(static p => p.SlotMinutes, 30));
        await cut.InvokeAsync(() => bridge.OnExtendAsync("a", "2026-11-12", -1));

        Assert.Equal(
            [
                (item.Start.AddMinutes(15), item.End.AddMinutes(15)),
                (item.Start.AddMinutes(-15), item.End.AddMinutes(-15)),
                (item.Start, item.End.AddMinutes(15)),
                (item.Start, item.End.AddMinutes(-15)),
                (small.Start, small.End.AddMinutes(15)),
                (night.Start.AddMinutes(15), night.End.AddMinutes(15)),
                (night.Start, night.End.AddMinutes(-15)),
                (item.Start, item.End.AddMinutes(-30))
            ],
            changes.Select(static x => (x.Start, x.End)));
        Assert.DoesNotContain(changes, static x => x.AllDay);
    }

    [Theory]
    [InlineData("first", 0, 0, 0.5, 0.5, 0, 0.5, 0, -0.5)]
    [InlineData("near", -0.25, -0.25, 0.5, 0.5, 0, 0.5, 0, -0.5)]
    [InlineData("last", -0.5, -0.5, 0, 0, 0, 0, 0, -0.5)]
    [InlineData("late", -0.5, -0.5, 0.25, 0.25, 0, 0.25, 0, -0.5)]
    [InlineData("before", 0, 0, 0.5, 0.5, 0, 0.5, 0, -0.5)]
    [InlineData("head", 0, 0, 0.5, 0.5, 0, 0.5, 0, -0.25)]
    [InlineData("tail", 0, 0, 0.5, 0.5, 0, 0.5, 0, 0)]
    [InlineData("after", -0.5, -0.5, 0, 0, 0, 0, 0, -0.5)]
    [InlineData("over", 0, 0, 0, 0, 0, 0, 0, -0.5)]
    [InlineData("point", -0.5, -0.5, 0, 0, 0, 0.25, 0, 0)]
    [InlineData("night", 0, 0, 0.5, 0.5, 0, 0.5, 0, -0.5)]
    public async Task KeysStopAtTheEndsOfTheHours(string id, double upStart, double upEnd, double downStart, double downEnd, double longerStart, double longerEnd, double shorterStart, double shorterEnd)
    {
        CalendarItem[] items =
        [
            Item("first", 8, 10),
            Item("near", 8.25, 9.5),
            Item("last", 16, 18),
            Item("late", 16.75, 17.75),
            Item("before", 7, 9.5),
            Item("head", 7, 8.75),
            Item("tail", 7, 8.25),
            Item("after", 17, 19),
            Item("over", 7, 19),
            Item("point", 17.75, 17.75),
            Item("night", -2, 9.5)
        ];
        var item = items.Single(x => x.Id == id);
        var moved = (item.Start, item.End);
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.StartHour, 8)
            .Add(static p => p.EndHour, 18)
            .Add(static p => p.SlotMinutes, 30)
            .Add(static p => p.Items, items)
            .Add(static p => p.ItemChanged, e => moved = (e.Start, e.End)));
        var bridge = new CalendarScriptBridge(cut.Instance);

        Assert.Equal((upStart, upEnd), await MoveAsync(() => bridge.OnStepTimeAsync(id, "2026-11-12", -1)));
        Assert.Equal((downStart, downEnd), await MoveAsync(() => bridge.OnStepTimeAsync(id, "2026-11-12", 1)));
        Assert.Equal((longerStart, longerEnd), await MoveAsync(() => bridge.OnExtendAsync(id, "2026-11-12", 1)));
        Assert.Equal((shorterStart, shorterEnd), await MoveAsync(() => bridge.OnExtendAsync(id, "2026-11-12", -1)));

        async Task<(double Start, double End)> MoveAsync(Func<Task> press)
        {
            moved = (item.Start, item.End);
            await cut.InvokeAsync(press).ConfigureAwait(true);
            return ((moved.Start - item.Start).TotalHours, (moved.End - item.End).TotalHours);
        }
    }

    [Fact]
    public async Task AllDayItemsStayAllDayWhenShiftedAndDoNotExtend()
    {
        var day = Thursday.ToDateTime(TimeOnly.MinValue);
        var item = new CalendarItem { Id = "a", Title = "a", Start = day, End = day.AddDays(1), AllDay = true };
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { item })
            .Add(static p => p.ItemChanged, changes.Add));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnShiftAsync("a", 1, null, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnExtendAsync("a", "2026-11-12", 1));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", null, "2026-11-14T12:00:00"));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", "2026-11-11T12:00:00", null));

        var changed = Assert.Single(changes);
        Assert.Equal((day.AddDays(1), day.AddDays(2), true), (changed.Start, changed.End, changed.AllDay));
    }

    [Fact]
    public async Task StepsSkipTheHiddenDaysInTheViewsThatLeaveThemOut()
    {
        var friday = Thursday.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var timed = new CalendarItem { Id = "a", Title = "a", Start = friday.AddHours(9), End = friday.AddHours(10) };
        var weekend = new CalendarItem { Id = "b", Title = "b", Start = friday.AddDays(1), End = friday.AddDays(4), AllDay = true };
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.HiddenDays, [DayOfWeek.Saturday, DayOfWeek.Sunday])
            .Add(static p => p.Items, new[] { timed, weekend })
            .Add(static p => p.ItemChanged, changes.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(() => bridge.OnStepAsync("a", 1));
        await cut.InvokeAsync(() => bridge.OnStepAsync("a", -1));
        await cut.InvokeAsync(() => bridge.OnStepAsync("b", 1));
        await cut.InvokeAsync(() => bridge.OnStepAsync("b", -1));
        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Day));
        await cut.InvokeAsync(() => bridge.OnStepAsync("a", 1));

        Assert.Equal([friday.AddDays(3).AddHours(9), friday.AddDays(-1).AddHours(9), friday.AddDays(3), friday, friday.AddDays(1).AddHours(9)], changes.Select(static x => x.Start));
        Assert.All(changes, static x => Assert.Equal(x.Item.End - x.Item.Start, x.End - x.Start));
    }

    [Fact]
    public async Task ReadOnlyItemIsNotChanged()
    {
        var item = Item("a", 9, 10);
        item.ReadOnly = true;
        var raised = false;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { item })
            .Add(static p => p.ItemChanged, _ => raised = true));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnMoveAsync("a", "2026-11-13T12:00:00", "2026-11-13T13:00:00", false, null, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnShiftAsync("a", 1, null, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnStepAsync("a", 1));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", null, "2026-11-13T11:00:00"));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", "2026-11-12T08:00:00", null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeDaysAsync("a", false, 1));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnExtendDaysAsync("a", 1));

        Assert.False(raised);
    }

    [Fact]
    public async Task SelectRaisesRangeSelected()
    {
        var selections = new List<CalendarSelectEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.RangeSelected, selections.Add));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnSelectAsync("2026-11-12T00:00:00", "2026-11-14T00:00:00", true, 10, 20, 30, 40, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnSelectAsync("2026-11-12T09:00:00", "2026-11-12T10:30:00", false, 1, 2, 3, 4, null));

        Assert.Equal(2, selections.Count);
        Assert.Equal((new DateTime(2026, 11, 12), new DateTime(2026, 11, 14), true), (selections[0].Start, selections[0].End, selections[0].AllDay));
        Assert.Equal(new CalendarAnchor(10, 20, 30, 40), selections[0].Anchor);
        Assert.Equal((new DateTime(2026, 11, 12, 9, 0, 0), new DateTime(2026, 11, 12, 10, 30, 0), false), (selections[1].Start, selections[1].End, selections[1].AllDay));
        Assert.Equal(new CalendarAnchor(1, 2, 3, 4), selections[1].Anchor);
    }

    [Fact]
    public void RootKeepsOwnClassAndStyle()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.HourHeight, 60)
            .AddUnmatched("class", "schedule")
            .AddUnmatched("style", "--mussel-calendar-today: #e8710a"));

        var root = cut.Find("div");
        Assert.Equal("mussel-calendar schedule", root.GetAttribute("class"));
        Assert.Equal("--mussel-calendar-hour-height: 60px; --mussel-calendar-today: #e8710a", root.GetAttribute("style"));
    }

    [Fact]
    public void FormatsChangeLabels()
    {
        CalendarItem[] items = [Item("a", 13.5, 14.5)];

        var week = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("en-US"))
            .Add(static p => p.HourFormat, "h tt")
            .Add(static p => p.TimeFormat, "h:mm tt"));
        var month = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("en-US"))
            .Add(static p => p.MonthDayFormat, "MMM d"));

        Assert.Equal("1 PM", week.FindAll(".mc-time")[12].TextContent);
        Assert.Equal("1:30 PM – 2:30 PM", week.Find(".mc-event-time").TextContent);
        Assert.Contains(month.FindAll(".mc-month-cell .mc-date"), static x => x.TextContent == "Nov 1");
    }

    [Fact]
    public async Task FittedLanesRebuildMonth()
    {
        CalendarItem[] items = [Item("a", 9, 10), Item("b", 10, 11), Item("c", 11, 12), Item("d", 12, 13), Item("e", 13, 14)];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnMonthLanes(6));

        Assert.Equal("true", cut.Find("div").GetAttribute("data-fit-lanes"));
        Assert.Contains("--mc-lanes: 6", cut.Find(".mc-week").GetAttribute("style"), StringComparison.Ordinal);
        Assert.Equal(5, cut.FindAll(".mc-bar").Count);
        Assert.Empty(cut.FindAll(".mc-more"));
    }

    [Fact]
    public async Task MoreClickReportsTheItemsOfTheDay()
    {
        var thursday = Thursday.ToDateTime(TimeOnly.MinValue);
        CalendarItem[] items =
        [
            Item("a", 9, 10),
            new() { Id = "midnight", Title = "midnight", Start = thursday.AddHours(-2), End = thursday },
            new() { Id = "empty", Title = "empty", Start = thursday, End = thursday, AllDay = true }
        ];
        CalendarMoreEventArgs? more = null;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.MoreClicked, e => more = e));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnMoreClickAsync("2026-11-12", 10, 20, 30, 40));

        Assert.NotNull(more);
        Assert.Equal(Thursday, more.Day);
        Assert.Equal(new CalendarAnchor(10, 20, 30, 40), more.Anchor);
        Assert.Equal(["empty", "a"], more.Items.Select(static x => x.Id));
    }

    [Fact]
    public void TodayMovesAtMidnight()
    {
        var clock = new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 12, 23, 59, 30, TimeSpan.Zero) };
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.TimeProvider, clock));
        Assert.Equal("2026-11-12", cut.Find(".mc-now").ParentElement?.GetAttribute("data-date"));
        Assert.Equal((TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1)), Assert.Single(clock.Timings));

        clock.Now = clock.Now.AddSeconds(30);
        clock.Fire();

        cut.WaitForAssertion(() => Assert.Equal("2026-11-13", cut.Find(".mc-now").ParentElement?.GetAttribute("data-date")));
        Assert.Equal(5, cut.FindAll(".mc-day-head").ToList().FindIndex(static x => x.ClassList.Contains("mc-today")));
    }

    [Fact]
    public void NotesAreWrittenBesideTheDatesButNotInTheYear()
    {
        var notes = new Dictionary<DateOnly, CalendarDayMark>
        {
            [new DateOnly(2026, 11, 10)] = new() { Label = "Closing day", Note = "Closing" },
            [new DateOnly(2026, 11, 11)] = new() { Note = string.Empty },
            [new DateOnly(2026, 12, 5)] = new() { Note = "Outside" }
        };
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, [OnDay("a", new DateOnly(2026, 11, 11)), OnDay("b", new DateOnly(2026, 12, 5))])
            .Add(static p => p.DayMark, notes.GetValueOrDefault)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        (string?, string?, string)[] expected = [("2026-11-10", "Closing", "Closing"), ("2026-12-05", "Outside", "Outside")];
        Assert.Equal(expected, Notes(cut));
        Assert.Equal(["2026-11-10", "2026-12-05"], cut.FindAll(".mc-noted").Select(static x => x.GetAttribute("data-date")));
        Assert.Equal("Closing day", cut.Find(".mc-month-cell[data-date='2026-11-10'] .mc-date").GetAttribute("title"));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Weeks).Add(static p => p.WeekCount, 4));
        Assert.Equal(expected, Notes(cut));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Week));
        var note = Assert.Single(cut.FindAll(".mc-note"));
        Assert.Equal(("Closing", "Closing", "10"), (note.TextContent, note.GetAttribute("title"), note.ParentElement?.QuerySelector(".mc-date")?.TextContent));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Schedule).Add(static p => p.Date, new DateOnly(2026, 11, 11)));
        Assert.Equal(2, cut.FindAll(".mc-schedule-day").Count);
        note = Assert.Single(cut.FindAll(".mc-schedule-day-text .mc-note"));
        Assert.Equal(("Outside", "Outside", "5"), (note.TextContent, note.GetAttribute("title"), note.Closest(".mc-schedule-date")?.QuerySelector(".mc-date")?.TextContent));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Year));
        Assert.Empty(cut.FindAll(".mc-note"));
        Assert.DoesNotContain("Outside", cut.Markup, StringComparison.Ordinal);

        static IEnumerable<(string?, string?, string)> Notes(IRenderedComponent<MusselCalendarView> cut) =>
            cut.FindAll(".mc-month-cell .mc-note").Select(static x => (x.ParentElement?.GetAttribute("data-date"), x.GetAttribute("title"), x.TextContent));
    }

    [Theory]
    [InlineData(CalendarViewKind.Week, "all,ended,long")]
    [InlineData(CalendarViewKind.Days, "all,ended,long")]
    [InlineData(CalendarViewKind.Weeks, "all,ended,long")]
    [InlineData(CalendarViewKind.Month, "all,ended,long")]
    [InlineData(CalendarViewKind.Schedule, "all,ended,long")]
    [InlineData(CalendarViewKind.Year, "")]
    public void ItemsAreDimmedFromTheirEndOnlyWhenAsked(CalendarViewKind view, string expected)
    {
        var day = Thursday.ToDateTime(TimeOnly.MinValue);
        CalendarItem[] items =
        [
            Item("ended", 9, 10),
            Item("running", 9, 10.5),
            Item("later", 11, 12),
            Item("moment", 10.25, 10.25),
            new() { Id = "long", Title = "long", Start = day.AddDays(-2), End = day.AddHours(8) },
            new() { Id = "still", Title = "still", Start = day.AddDays(-2), End = day.AddHours(11) },
            new() { Id = "all", Title = "all", Start = day.AddDays(-1), End = day.AddHours(5), AllDay = true },
            new() { Id = "today", Title = "today", Start = day, End = day.AddDays(1), AllDay = true }
        ];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, view)
            .Add(static p => p.Date, Thursday.AddDays(-3))
            .Add(static p => p.MonthLanes, 20)
            .Add(static p => p.Items, items)
            .Add(static p => p.TimeProvider, new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 12, 10, 0, 0, TimeSpan.Zero) })
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        Assert.Empty(cut.FindAll(".mc-past"));

        cut.Render(static parameters => parameters.Add(static p => p.DimPast, true));

        Assert.Equal(expected, String.Join(',', cut.FindAll(".mc-past").Select(static x => x.GetAttribute("data-id")).Distinct().Order(StringComparer.Ordinal)));
        Assert.Equal(cut.FindAll(".mc-past").Count, cut.FindAll("[data-id='all'], [data-id='ended'], [data-id='long']").Count);
        Assert.Empty(cut.FindAll(".mc-cell.mc-past, .mc-column.mc-past"));
    }

    [Fact]
    public async Task ItemsAreDimmedWhenTheyEndWithoutDrawingEveryMinute()
    {
        var clock = new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 12, 10, 0, 0, TimeSpan.Zero) };
        var drawn = 0;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.DimPast, true)
            .Add(static p => p.Items, [Item("c", 9, 13), Item("a", 9, 10.05), Item("b", 9, 11)])
            .Add(static p => p.TimeProvider, clock)
            .Add(static p => p.DayMark, day =>
            {
                drawn += day == Thursday ? 1 : 0;
                return null;
            }));
        var once = drawn;

        await PassAsync(2);
        Assert.Equal(once, drawn);
        Assert.Empty(Past());

        await PassAsync(1);
        Assert.Equal(2 * once, drawn);
        Assert.Equal(["a"], Past());

        await PassAsync(56);
        Assert.Equal(2 * once, drawn);

        await PassAsync(1);
        Assert.Equal(3 * once, drawn);
        Assert.Equal(["a", "b"], Past());

        cut.Render(static parameters => parameters.Add(static p => p.DimPast, false));
        var shown = drawn;
        await PassAsync(121);
        Assert.Equal(shown, drawn);
        Assert.Empty(Past());

        cut.Render(static parameters => parameters.Add(static p => p.DimPast, true).Add(static p => p.View, CalendarViewKind.Year).Add(static p => p.Items, [Item("d", 13, 14)]));
        var year = drawn;
        await PassAsync(61);
        Assert.Equal(year, drawn);

        Task PassAsync(int minutes)
        {
            clock.Now = clock.Now.AddMinutes(minutes);
            clock.Fire();
            return cut.InvokeAsync(static () => { });
        }

        IEnumerable<string?> Past() => cut.FindAll(".mc-past").Select(static x => x.GetAttribute("data-id")).Order(StringComparer.Ordinal);
    }

    [Fact]
    public void EveryLineOfTheTimeMovesEachMinuteWithoutDrawingTheRest()
    {
        var clock = new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 12, 10, 0, 0, TimeSpan.Zero) };
        var marks = 0;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Resources, [new CalendarResource { Id = "a", Title = "A" }, new CalendarResource { Id = "b", Title = "B" }])
            .Add(static p => p.TimeProvider, clock)
            .Add(static p => p.DayMark, _ =>
            {
                marks++;
                return null;
            }));
        Assert.Equal(["top: 480px", "top: 480px"], Lines(cut));
        var drawn = marks;

        clock.Now = clock.Now.AddMinutes(1);
        clock.Fire();

        cut.WaitForAssertion(() => Assert.Equal(["top: 480.8px", "top: 480.8px"], Lines(cut)));
        Assert.Equal(drawn, marks);

        cut.Render(static parameters => parameters.Add(static p => p.Date, Thursday.AddDays(7)));
        Assert.Empty(Lines(cut));
        clock.Now = clock.Now.AddMinutes(1);
        clock.Fire();
        cut.Render(static parameters => parameters.Add(static p => p.Date, Thursday));
        Assert.Equal(["top: 481.6px", "top: 481.6px"], Lines(cut));

        static IEnumerable<string?> Lines(IRenderedComponent<MusselCalendarView> cut) => cut.FindAll(".mc-now").Select(static x => x.GetAttribute("style"));
    }

    [Fact]
    public async Task ItemsWithTheSameIdAreAllShownInEveryViewAndInAddedDays()
    {
        var later = Thursday.AddDays(40);
        CalendarItem[] items = [OnDay("same", Thursday), OnDay("same", Thursday), OnDay("again", later), OnDay("again", later)];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.MonthLanes, 3)
            .Add(static p => p.Items, items));
        Assert.Equal(2, cut.FindAll("[data-id='same']").Count);
        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Month));
        Assert.Equal(2, cut.FindAll("[data-id='same']").Count);
        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Schedule));
        Assert.Equal(2, cut.FindAll("[data-id='same']").Count);

        await cut.InvokeAsync(new CalendarScriptBridge(cut.Instance).OnScheduleEndAsync);

        Assert.Equal(2, cut.FindAll("[data-id='again']").Count);
    }

    [Fact]
    public async Task FixedLanesIgnoreFitting()
    {
        CalendarItem[] items = [Item("a", 9, 10), Item("b", 10, 11), Item("c", 11, 12), Item("d", 12, 13)];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.MonthLanes, 3));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnMonthLanes(6));

        Assert.Equal("false", cut.Find("div").GetAttribute("data-fit-lanes"));
        Assert.Equal("+2", cut.Find(".mc-more").TextContent);
    }

    [Fact]
    public void ScheduleListsDaysWithItems()
    {
        var thursday = Thursday.ToDateTime(TimeOnly.MinValue);
        CalendarItem[] items =
        [
            Item("meeting", 10, 11),
            new() { Id = "trip", Title = "trip", Start = thursday, End = thursday.AddDays(2), AllDay = true },
            new() { Id = "night", Title = "night", Start = thursday.AddHours(22), End = thursday.AddHours(26) }
        ];

        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        var days = cut.FindAll(".mc-schedule-day");
        Assert.Equal(2, days.Count);
        Assert.Equal(["trip", "meeting", "night"], days[0].QuerySelectorAll(".mc-schedule-title").Select(static x => x.TextContent));
        Assert.Equal(["All day", "10:00 – 11:00", "22:00 –"], days[0].QuerySelectorAll(".mc-schedule-time").Select(static x => x.TextContent));
        Assert.Equal(["trip", "night"], days[1].QuerySelectorAll(".mc-schedule-title").Select(static x => x.TextContent));
        Assert.Equal(["All day", "– 2:00"], days[1].QuerySelectorAll(".mc-schedule-time").Select(static x => x.TextContent));
        Assert.Equal("Nov, Fri", days[1].QuerySelector(".mc-schedule-day-text")?.TextContent);
    }

    [Fact]
    public void ScheduleShowsEmptyText()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.EmptyText, "Nothing"));

        Assert.Equal("Nothing", cut.Find(".mc-schedule-empty").TextContent);
        Assert.Empty(cut.FindAll(".mc-schedule-day"));
    }

    [Fact]
    public void ScrollMarksAreInEachColumnOfTheTimeGridOnlyWhenAsked()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, [Item("meeting", 10, 11)])
            .Add(static p => p.TimeProvider, new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero) })
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        Assert.Empty(cut.FindAll(".mc-mark"));

        cut.Render(static parameters => parameters.Add(static p => p.ShowScrollMarks, true));

        var columns = cut.FindAll(".mc-column");
        Assert.Equal(7, columns.Count);
        Assert.All(columns, static column =>
        {
            Assert.Equal("mc-mark mc-mark-up", column.FirstElementChild?.ClassName);
            Assert.Equal("mc-mark mc-mark-down", column.LastElementChild?.ClassName);
        });
        Assert.Single(cut.FindAll(".mc-column[data-date='2026-11-10'] .mc-now"));
        Assert.Empty(cut.FindAll(".mc-allday .mc-mark"));
        Assert.Empty(cut.FindAll(".mc-mark[data-count]"));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Month));
        Assert.Empty(cut.FindAll(".mc-mark"));
    }

    [Fact]
    public async Task TheScheduleAddsThirtyDaysAtItsEndAndTellsTheWholeRange()
    {
        var extended = new List<CalendarRange>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, [OnDay("first", Thursday), OnDay("later", Thursday.AddDays(40))])
            .Add(static p => p.ScheduleExtended, extended.Add));
        Assert.Equal(["first"], ScheduleTitles(cut));
        Assert.Equal("true", cut.Find(".mc-schedule").GetAttribute("data-more"));
        Assert.Empty(extended);

        await cut.InvokeAsync(new CalendarScriptBridge(cut.Instance).OnScheduleEndAsync);

        Assert.Equal([new CalendarRange(Thursday, Thursday.AddDays(60))], extended);
        Assert.Equal(["first", "later"], ScheduleTitles(cut));
        Assert.Equal("true", cut.Find(".mc-schedule").GetAttribute("data-more"));
    }

    [Fact]
    public async Task TheScheduleKeepsTheAddedDaysUntilTheDateOrTheViewChanges()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, [OnDay("first", Thursday), OnDay("later", Thursday.AddDays(40))]));
        var bridge = new CalendarScriptBridge(cut.Instance);
        await cut.InvokeAsync(bridge.OnScheduleEndAsync);

        cut.Render(static parameters => parameters
            .Add(static p => p.Items, [OnDay("first", Thursday), OnDay("later", Thursday.AddDays(40)), OnDay("new", Thursday.AddDays(50))]));
        Assert.Equal(["first", "later", "new"], ScheduleTitles(cut));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Day));
        Assert.Single(cut.FindAll(".mc-column"));
        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Schedule));
        Assert.Equal(["first"], ScheduleTitles(cut));

        await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        cut.Render(static parameters => parameters.Add(static p => p.Date, Thursday.AddDays(11)));
        Assert.Equal(["later"], ScheduleTitles(cut));
    }

    [Fact]
    public async Task TheScheduleStopsAfterTwelveAdditionsWithoutNewDays()
    {
        var extended = new List<CalendarRange>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, [OnDay("first", Thursday), OnDay("later", Thursday.AddDays(100))])
            .Add(static p => p.ScheduleExtended, extended.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        for (var i = 0; i < 14; i++)
        {
            await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        }

        Assert.Equal("true", cut.Find(".mc-schedule").GetAttribute("data-more"));
        await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        Assert.Null(cut.Find(".mc-schedule").GetAttribute("data-more"));
        await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        Assert.Equal(15, extended.Count);
        Assert.Equal(new CalendarRange(Thursday, Thursday.AddDays(480)), extended[^1]);
    }

    [Fact]
    public async Task TheScheduleCountsTheDaysTheAppAddsWhileItIsTold()
    {
        var host = Render<ScheduleHost>(static parameters => parameters
            .Add(static p => p.Extended, static (app, range) => app.Items.Add(OnDay(range.End.DayNumber.ToString(CultureInfo.InvariantCulture), range.End.AddDays(-1)))));
        var cut = host.FindComponent<MusselCalendarView>();
        var bridge = new CalendarScriptBridge(cut.Instance);

        for (var i = 0; i < 13; i++)
        {
            await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        }

        Assert.Equal(13, cut.FindAll(".mc-schedule-day").Count);
        Assert.Equal("true", cut.Find(".mc-schedule").GetAttribute("data-more"));
    }

    [Fact]
    public async Task TheScheduleCountsAfreshWhenTheAppMovesTheDateWhileItIsTold()
    {
        var extended = new List<CalendarRange>();
        var host = Render<ScheduleHost>(parameters => parameters
            .Add(static p => p.Extended, (app, range) =>
            {
                extended.Add(range);
                if (extended.Count == 1)
                {
                    app.Date = Thursday.AddDays(1);
                }
            }));
        var cut = host.FindComponent<MusselCalendarView>();
        var bridge = new CalendarScriptBridge(cut.Instance);

        for (var i = 0; i < 12; i++)
        {
            await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        }

        Assert.Equal("true", cut.Find(".mc-schedule").GetAttribute("data-more"));
        await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        Assert.Null(cut.Find(".mc-schedule").GetAttribute("data-more"));
        Assert.Equal(new CalendarRange(Thursday.AddDays(1), Thursday.AddDays(391)), extended[^1]);
    }

    [Fact]
    public async Task TheScheduleStopsAlsoWhenTheAppEmptiesItsItemsWhileItIsTold()
    {
        var extended = new List<CalendarRange>();
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, [OnDay("first", Thursday)]));
        cut.Render(parameters => parameters
            .Add(static p => p.ScheduleExtended, async range =>
            {
                extended.Add(range);
                cut.Render(static p => p.Add(static x => x.Items, []));
                await Task.Yield();
                cut.Render(static p => p.Add(static x => x.Items, [OnDay("first", Thursday)]));
            }));
        var bridge = new CalendarScriptBridge(cut.Instance);

        for (var i = 0; i < 14; i++)
        {
            await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        }

        Assert.Equal(12, extended.Count);
        Assert.Null(cut.Find(".mc-schedule").GetAttribute("data-more"));
        Assert.Equal(["first"], ScheduleTitles(cut));
    }

    [Fact]
    public async Task AnEarlierAnswerDoesNotEndTheWaitOfTheScheduleForTheLastOne()
    {
        const int free = 11;
        var answers = new List<TaskCompletionSource>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, [OnDay("first", Thursday)])
            .Add(static p => p.ScheduleExtended, _ =>
            {
                var answer = new TaskCompletionSource();
                answers.Add(answer);
                return answers.Count > free ? answer.Task : Task.CompletedTask;
            }));
        var bridge = new CalendarScriptBridge(cut.Instance);
        for (var i = 0; i < free; i++)
        {
            await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        }

        var earlier = cut.InvokeAsync(bridge.OnScheduleEndAsync);
        var last = cut.InvokeAsync(bridge.OnScheduleEndAsync);
        answers[^2].SetResult();
        await earlier.ConfigureAwait(true);
        cut.Render(static parameters => parameters.Add(static p => p.Items, []));
        cut.Render(static parameters => parameters.Add(static p => p.Items, [OnDay("first", Thursday)]));
        answers[^1].SetResult();
        await last.ConfigureAwait(true);

        Assert.Null(cut.Find(".mc-schedule").GetAttribute("data-more"));
    }

    [Fact]
    public async Task TheScheduleCountsAfreshForItemsThatComeAfterTheAppFailedToLoadThem()
    {
        var failures = new Queue<Exception>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.ScheduleExtended, _ => failures.TryDequeue(out var failure) ? Task.FromException(failure) : Task.CompletedTask));
        for (var i = 0; i < 11; i++)
        {
            await cut.InvokeAsync(cut.Instance.OnScheduleEndAsync);
        }

        failures.Enqueue(new InvalidOperationException());
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(cut.Instance.OnScheduleEndAsync));
        cut.Render(static parameters => parameters.Add(static p => p.Items, [OnDay("first", Thursday)]));
        await cut.InvokeAsync(cut.Instance.OnScheduleEndAsync);

        Assert.Equal("true", cut.Find(".mc-schedule").GetAttribute("data-more"));
    }

    [Fact]
    public async Task TheScheduleGoesOnWhenItemsComeAfterItHasStopped()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday));
        var bridge = new CalendarScriptBridge(cut.Instance);
        for (var i = 0; i < 13; i++)
        {
            await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        }

        Assert.Null(cut.Find(".mc-schedule").GetAttribute("data-more"));

        cut.Render(static parameters => parameters.Add(static p => p.Items, [.. Enumerable.Range(0, 800).Select(static x => OnDay($"{x}", Thursday.AddDays(x)))]));
        Assert.Equal("true", cut.Find(".mc-schedule").GetAttribute("data-more"));
        for (var i = 0; i < 40; i++)
        {
            await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        }

        Assert.Equal(800, cut.FindAll(".mc-schedule-day").Count);
    }

    [Fact]
    public async Task TheScheduleStaysStoppedWhenNoDayGetsItsFirstItem()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, [OnDay("a", Thursday)]));
        var bridge = new CalendarScriptBridge(cut.Instance);
        for (var i = 0; i < 13; i++)
        {
            await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        }

        cut.Render(static parameters => parameters.Add(static p => p.Items, [OnDay("a", Thursday), OnDay("b", Thursday)]));

        Assert.Equal(["a", "b"], ScheduleTitles(cut));
        Assert.Null(cut.Find(".mc-schedule").GetAttribute("data-more"));
    }

    [Fact]
    public async Task TheRestOfTheScheduleIsDrawnAlsoAtTheEndOfTheCalendar()
    {
        var date = DateOnly.MaxValue.AddDays(-9);
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, date)
            .Add(static p => p.Items, [.. Enumerable.Range(0, 1600).Select(x => OnDay($"{x}", date.AddDays(x / 200)))]));
        var bridge = new CalendarScriptBridge(cut.Instance);
        var drawn = new List<(int Days, string? More)>();
        for (var i = 0; i < 8; i++)
        {
            drawn.Add((DaysOf(cut), cut.Find(".mc-schedule").GetAttribute("data-more")));
            await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        }

        Assert.Equal([(1, "true"), (2, "true"), (3, "true"), (4, "true"), (5, "true"), (6, "true"), (7, "true"), (8, null)], drawn);
    }

    [Fact]
    public async Task TheScheduleDrawsAboutSixtyItemsAtATimeAndAsksForMoreDaysOnlyAfterTheLast()
    {
        var extended = new List<CalendarRange>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, Many(60, 9))
            .Add(static p => p.ScheduleExtended, extended.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);
        var drawn = new List<(int Days, int Calls)> { (DaysOf(cut), extended.Count) };
        for (var i = 0; i < 10; i++)
        {
            await cut.InvokeAsync(bridge.OnScheduleEndAsync);
            drawn.Add((DaysOf(cut), extended.Count));
        }

        Assert.Equal([(7, 0), (14, 0), (21, 0), (28, 0), (30, 0), (37, 1), (44, 1), (51, 1), (58, 1), (60, 1), (60, 2)], drawn);
        Assert.Equal("true", cut.Find(".mc-schedule").GetAttribute("data-more"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ASmallScheduleIsDrawnWholeAsItIsLoaded(int perDay)
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, Many(90, perDay)));
        Assert.Equal(30, DaysOf(cut));

        await cut.InvokeAsync(new CalendarScriptBridge(cut.Instance).OnScheduleEndAsync);
        Assert.Equal(60, DaysOf(cut));
    }

    [Fact]
    public async Task TheScheduleKeepsWhatItHasDrawnWhenItsItemsChange()
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, Many(30, 30)));
        var bridge = new CalendarScriptBridge(cut.Instance);
        await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        Assert.Equal((4, LabelOf(3)), (DaysOf(cut), LastOf(cut)));

        cut.Render(parameters => parameters.Add(static p => p.Items, [.. Many(30, 30).Where(static x => DateOnly.FromDateTime(x.Start) != Thursday.AddDays(2))]));
        Assert.Equal((3, LabelOf(3)), (DaysOf(cut), LastOf(cut)));

        cut.Render(parameters => parameters.Add(static p => p.Items, Many(30, 1)));
        Assert.Equal(30, DaysOf(cut));

        cut.Render(static parameters => parameters.Add(static p => p.Items, []));
        Assert.Equal(0, DaysOf(cut));
        cut.Render(parameters => parameters.Add(static p => p.Items, Many(30, 30)));
        Assert.Equal((2, "true"), (DaysOf(cut), cut.Find(".mc-schedule").GetAttribute("data-more")));

        cut.Render(static parameters => parameters.Add(static p => p.Date, Thursday.AddDays(1)));
        Assert.Equal((2, LabelOf(2)), (DaysOf(cut), LastOf(cut)));

        static string LabelOf(int days) => Thursday.AddDays(days).ToString("D", CultureInfo.CurrentCulture);
        static string? LastOf(IRenderedComponent<MusselCalendarView> cut) => cut.FindAll(".mc-schedule .mc-date")[^1].GetAttribute("aria-label");
    }

    [Fact]
    public async Task AnItemAddedAfterTheLastDrawnDayOfAWholeScheduleIsDrawn()
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, Many(4, 30)));
        await cut.InvokeAsync(new CalendarScriptBridge(cut.Instance).OnScheduleEndAsync);
        Assert.Equal(4, DaysOf(cut));

        cut.Render(parameters => parameters.Add(static p => p.Items, [.. Many(4, 30), OnDay("later", Thursday.AddDays(9))]));

        Assert.Equal("later", ScheduleTitles(cut)[^1]);
    }

    [Fact]
    public async Task ItemsThatTheAppTakesAwayWhileTheScheduleIsExtendedAreNotDrawn()
    {
        var host = Render<ScheduleHost>(static parameters => parameters.Add(static p => p.Extended, static (app, _) =>
        {
            app.Items.Clear();
            app.Items.Add(OnDay("rest", Thursday));
        }));
        foreach (var item in Many(3, 1))
        {
            host.Instance.Items.Add(item);
        }

        host.Render();
        var cut = host.FindComponent<MusselCalendarView>();
        Assert.Equal(3, DaysOf(cut));

        await cut.InvokeAsync(new CalendarScriptBridge(cut.Instance).OnScheduleEndAsync);

        Assert.Equal(["rest"], ScheduleTitles(cut));
        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public async Task TheScheduleStopsAtTheLastDayOfTheCalendar()
    {
        var extended = new List<CalendarRange>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, DateOnly.MaxValue.AddDays(-40))
            .Add(static p => p.ScheduleExtended, extended.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(bridge.OnScheduleEndAsync);
        await cut.InvokeAsync(bridge.OnScheduleEndAsync);

        Assert.Equal([new CalendarRange(DateOnly.MaxValue.AddDays(-40), DateOnly.MaxValue)], extended);
        Assert.Null(cut.Find(".mc-schedule").GetAttribute("data-more"));
    }

    [Fact]
    public async Task OnlyTheScheduleAddsDays()
    {
        var extended = new List<CalendarRange>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.ScheduleExtended, extended.Add));

        await cut.InvokeAsync(new CalendarScriptBridge(cut.Instance).OnScheduleEndAsync);

        Assert.Empty(extended);
        Assert.Empty(cut.FindAll("[data-more]"));
    }

    [Fact]
    public void YearMarksDaysWithItems()
    {
        var thursday = Thursday.ToDateTime(TimeOnly.MinValue);
        CalendarItem[] items =
        [
            Item("a", 9, 10),
            Item("b", 11, 12),
            new() { Id = "trip", Title = "trip", Start = thursday.AddDays(1), End = thursday.AddDays(3), AllDay = true }
        ];
        DateOnly? clicked = null;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Year)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.ItemCountFormat, "{0} items")
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DayClicked, day => clicked = day));

        Assert.Equal(12, cut.FindAll(".mc-year-month").Count);
        Assert.Equal(365, cut.FindAll(".mc-year-day").Count);
        Assert.Equal(["2026-11-12"], cut.FindAll(".mc-year-day[tabindex='0']").Select(static x => x.GetAttribute("data-date")));
        var grids = cut.FindAll("table.mc-year-grid[role='grid']");
        Assert.Equal(12, grids.Count);
        Assert.Equal(cut.FindAll(".mc-year-title")[10].Id, grids[10].GetAttribute("aria-labelledby"));
        var header = cut.Find("th.mc-year-weekday");
        Assert.Equal(("col", "Sunday", "Su"), (header.GetAttribute("scope"), header.GetAttribute("abbr"), header.TextContent));
        Assert.Equal(5, grids[0].QuerySelectorAll("tbody tr").Length);
        var marked = cut.FindAll(".mc-year-day.mc-marked");
        Assert.Equal(3, marked.Count);
        Assert.Equal("Thursday, 12 November 2026, 2 items", marked[0].GetAttribute("aria-label"));

        marked[1].Click();

        Assert.Equal(new DateOnly(2026, 11, 13), clicked);
    }

    [Fact]
    public async Task YearFocusAndEnterComeFromScript()
    {
        DateOnly? clicked = null;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Year)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.DayClicked, day => clicked = day));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnYearFocus("2026-03-05"));
        cut.Render(static _ => { });

        Assert.Equal(["2026-03-05"], cut.FindAll(".mc-year-day[tabindex='0']").Select(static x => x.GetAttribute("data-date")));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnDayClickAsync("2026-03-05"));

        Assert.Equal(new DateOnly(2026, 3, 5), clicked);
    }

    [Fact]
    public async Task ReadOnlyViewStopsChanges()
    {
        var raised = new List<string>();
        CalendarItemEventArgs? opened = null;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.ReadOnly, true)
            .Add(static p => p.Items, new[] { Item("a", 9, 10) })
            .Add(static p => p.RangeSelected, _ => raised.Add("select"))
            .Add(static p => p.ItemChanged, _ => raised.Add("change"))
            .Add(static p => p.ItemClicked, e => opened = e));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnSelectAsync("2026-11-12T09:00:00", "2026-11-12T10:00:00", false, 0, 0, 0, 0, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnMoveAsync("a", "2026-11-13T12:00:00", "2026-11-13T13:00:00", false, null, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnShiftAsync("a", 1, null, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnExtendAsync("a", "2026-11-12", 1));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", "2026-11-12T08:00:00", null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeDaysAsync("a", true, -1));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnItemClickAsync("a", 10, 20, 30, 40, null));

        Assert.Empty(raised);
        Assert.Equal("a", opened?.Item.Id);
        Assert.Equal(new CalendarAnchor(10, 20, 30, 40), opened?.Anchor);
        Assert.Equal("true", cut.Find(".mussel-calendar").GetAttribute("data-read-only"));
        Assert.Equal("true", cut.Find(".mc-event").GetAttribute("data-read-only"));
    }

    [Fact]
    public void TodayDateIsCurrent()
    {
        var clock = new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 12, 10, 0, 0, TimeSpan.Zero) };
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.TimeProvider, clock));

        var current = cut.FindAll("[aria-current='date']");
        Assert.Single(current);
        Assert.Equal("12", current[0].TextContent);
    }

    [Fact]
    public void OnlyTheHoursOfTheRangeAreDrawn()
    {
        var day = Thursday.ToDateTime(TimeOnly.MinValue);
        CalendarItem[] items =
        [
            Item("early", 6, 7),
            Item("into", 7, 9),
            Item("inside", 10, 11.5),
            Item("out-of", 17.75, 19),
            Item("late", 18, 19),
            Item("night", 22, 26),
            new() { Id = "day", Title = "day", Start = day, End = day.AddDays(1), AllDay = true }
        ];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.StartHour, 8)
            .Add(static p => p.EndHour, 18)
            .Add(static p => p.Items, items)
            .Add(static p => p.SecondaryOffset, TimeSpan.FromHours(-9))
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal("--mc-days: 7; --mc-hours: 10", cut.Find(".mc-timegrid").GetAttribute("style"));
        var labels = cut.FindAll(".mc-time:not(.mc-secondary)");
        Assert.Equal(["9:00", "10:00", "11:00", "12:00", "13:00", "14:00", "15:00", "16:00", "17:00"], labels.Select(static x => x.TextContent));
        Assert.Equal(["0:00", "1:00", "2:00", "3:00", "4:00", "5:00", "6:00", "7:00", "8:00"], cut.FindAll(".mc-time.mc-secondary").Select(static x => x.TextContent));
        Assert.Equal(("top: 48px", "top: 432px"), (labels[0].GetAttribute("style"), labels[^1].GetAttribute("style")));
        Assert.Equal(
            [("into", "mc-event mc-continues-up", "0px", "48px", "7:00 – 9:00"), ("inside", "mc-event", "96px", "72px", "10:00 – 11:30"), ("out-of", "mc-event mc-short mc-continues-down", "466px", "14px", "17:45 – 19:00")],
            cut.FindAll(".mc-event").Select(static x => (x.GetAttribute("data-id"), x.ClassName, StyleValueOf(x, "top"), StyleValueOf(x, "height"), x.QuerySelector(".mc-event-time")?.TextContent)));
        Assert.Equal(["day"], cut.FindAll(".mc-bar").Select(static x => x.GetAttribute("data-id")));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Schedule));
        Assert.Equal(["day", "early", "into", "inside", "out-of", "late", "night", "night"], cut.FindAll(".mc-schedule-item").Select(static x => x.GetAttribute("data-id")));
    }

    [Theory]
    [InlineData(-1, 18)]
    [InlineData(8, 25)]
    [InlineData(18, 8)]
    [InlineData(8, 8)]
    public void HoursOutOfTheDayOrInTheWrongOrderShowTheWholeDay(int start, int end)
    {
        CalendarItem[] items = [Item("a", 6, 7), Item("late", 23.9, 24)];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.StartHour, start)
            .Add(static p => p.EndHour, end));

        Assert.Equal(("0", "24"), (cut.Find("div").GetAttribute("data-start-hour"), cut.Find("div").GetAttribute("data-end-hour")));
        Assert.Equal("--mc-days: 7; --mc-hours: 24", cut.Find(".mc-timegrid").GetAttribute("style"));
        Assert.Equal(23, cut.FindAll(".mc-time").Count);
        Assert.Equal([("288px", "48px"), ("1138px", "14px")], cut.FindAll(".mc-event").Select(static x => (StyleValueOf(x, "top"), StyleValueOf(x, "height"))));
    }

    [Fact]
    public void ScrollMarksCarryTheCountsOutsideTheHours()
    {
        CalendarItem[] items = [Item("early", 6, 7), Item("into", 7, 9), Item("late", 18, 19), Item("night", 22, 26)];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Days)
            .Add(static p => p.DayCount, 3)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.StartHour, 8)
            .Add(static p => p.EndHour, 18)
            .Add(static p => p.ShowScrollMarks, true)
            .Add(static p => p.Items, items));

        Assert.Equal([("1", "2"), ("1", null), (null, null)], Counts());

        cut.Render(static parameters => parameters.Add(static p => p.StartHour, 0).Add(static p => p.EndHour, 24));
        Assert.Equal([(null, null), (null, null), (null, null)], Counts());

        IEnumerable<(string? Before, string? After)> Counts() =>
            cut.FindAll(".mc-column").Select(static x => (x.FirstElementChild?.GetAttribute("data-outside"), x.LastElementChild?.GetAttribute("data-outside")));
    }

    [Fact]
    public void TheLineOfTheTimeShowsOnlyWithinTheHours()
    {
        var clock = new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 12, 7, 59, 0, TimeSpan.Zero) };
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.StartHour, 8)
            .Add(static p => p.EndHour, 18)
            .Add(static p => p.TimeProvider, clock));
        Assert.Empty(cut.FindAll(".mc-now"));

        Pass(new TimeOnly(8, 0));
        cut.WaitForAssertion(() => Assert.Equal("top: 0px", cut.Find(".mc-now").GetAttribute("style")));
        Pass(new TimeOnly(17, 59));
        cut.WaitForAssertion(() => Assert.Equal("top: 479.2px", cut.Find(".mc-now").GetAttribute("style")));
        Pass(new TimeOnly(18, 0));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".mc-now")));

        void Pass(TimeOnly time)
        {
            clock.Now = new DateTimeOffset(Thursday, time, TimeSpan.Zero);
            clock.Fire();
        }
    }

    [Theory]
    [InlineData(CalendarViewKind.Day, "13")]
    [InlineData(CalendarViewKind.Week, "13")]
    [InlineData(CalendarViewKind.Days, "13")]
    [InlineData(CalendarViewKind.Month, null)]
    [InlineData(CalendarViewKind.Year, null)]
    [InlineData(CalendarViewKind.Schedule, null)]
    public void TheHourToStartFromIsWrittenForTheTimeGrid(CalendarViewKind view, string? hour)
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.View, view)
            .Add(static p => p.ScrollHour, 13));

        Assert.Equal(hour, cut.Find(".mussel-calendar").GetAttribute("data-scroll-hour"));
    }

    [Fact]
    public void SecondaryOffsetAddsSecondTimeColumn()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.SecondaryOffset, TimeSpan.FromHours(-9.5))
            .Add(static p => p.TimeZoneText, "JST")
            .Add(static p => p.SecondaryTimeZoneText, "UTC"));

        Assert.Contains("mc-dual", cut.Find(".mc-timegrid").ClassList);
        Assert.Equal(["UTC", "JST"], cut.FindAll(".mc-zones span").Select(static x => x.TextContent));
        var secondary = cut.FindAll(".mc-time.mc-secondary");
        Assert.Equal(23, secondary.Count);
        Assert.Equal("15:30", secondary[0].TextContent);
        Assert.Equal("0:30", secondary[9].TextContent);
    }

    [Fact]
    public void SecondaryOffsetWithMinutesUsesTimeFormat()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("en-US"))
            .Add(static p => p.HourFormat, "h tt")
            .Add(static p => p.TimeFormat, "h:mm tt")
            .Add(static p => p.SecondaryOffset, new TimeSpan(5, 30, 0)));

        Assert.Equal("1 AM", cut.FindAll(".mc-time:not(.mc-secondary)")[0].TextContent);
        Assert.Equal("6:30 AM", cut.FindAll(".mc-time.mc-secondary")[0].TextContent);
    }

    [Fact]
    public void MonthTitlesOfTheYearBecomeButtonsOnlyWithMonthClicked()
    {
        var plain = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Year)
            .Add(static p => p.Date, Thursday));
        var clicked = new List<DateOnly>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Year)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.MonthClicked, clicked.Add));

        Assert.All(plain.FindAll(".mc-year-title"), static x => Assert.Equal("DIV", x.TagName));
        var titles = cut.FindAll(".mc-year-title");
        Assert.Equal(12, titles.Count);
        Assert.All(titles, static x => Assert.Equal(("BUTTON", "button", null), (x.TagName, x.GetAttribute("type"), x.GetAttribute("tabindex"))));
        Assert.Equal(titles[2].Id, cut.FindAll(".mc-year-grid")[2].GetAttribute("aria-labelledby"));

        titles[2].Click();
        Assert.Equal([new DateOnly(2026, 3, 1)], clicked);
    }

    [Fact]
    public void WorkingHoursShadeTheTimeOutsideThemInTheColumns()
    {
        var marks = new Dictionary<DateOnly, CalendarDayMark>
        {
            [new DateOnly(2026, 11, 9)] = new() { WorkStart = new TimeOnly(9, 0), WorkEnd = new TimeOnly(18, 0) },
            [new DateOnly(2026, 11, 10)] = new() { WorkStart = new TimeOnly(22, 0), WorkEnd = new TimeOnly(6, 0) },
            [new DateOnly(2026, 11, 11)] = new() { WorkStart = new TimeOnly(9, 0), WorkEnd = new TimeOnly(9, 0) },
            [new DateOnly(2026, 11, 12)] = new() { WorkStart = new TimeOnly(9, 0) },
            [new DateOnly(2026, 11, 13)] = new() { Off = true, WorkStart = new TimeOnly(9, 0), WorkEnd = new TimeOnly(18, 0) }
        };
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.FirstDayOfWeek, DayOfWeek.Monday)
            .Add(p => p.DayMark, marks.GetValueOrDefault)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        var columns = cut.FindAll(".mc-column");
        Assert.Equal(("mc-column mc-work", "--mc-work-start: 37.5%; --mc-work-end: 75%"), (columns[0].ClassName, columns[0].GetAttribute("style")));
        Assert.Equal(("mc-column mc-work mc-work-night", "--mc-work-start: 91.667%; --mc-work-end: 25%"), (columns[1].ClassName, columns[1].GetAttribute("style")));
        Assert.Equal(("mc-column", null), (columns[2].ClassName, columns[2].GetAttribute("style")));
        Assert.Equal(("mc-column", null), (columns[3].ClassName, columns[3].GetAttribute("style")));
        Assert.Equal(("mc-column mc-off", null), (columns[4].ClassName, columns[4].GetAttribute("style")));
        Assert.Equal(("mc-column", null), (columns[5].ClassName, columns[5].GetAttribute("style")));

        cut.Render(static parameters => parameters.Add(static p => p.StartHour, 8).Add(static p => p.EndHour, 16));
        columns = cut.FindAll(".mc-column");
        Assert.Equal("--mc-work-start: 12.5%; --mc-work-end: 100%", columns[0].GetAttribute("style"));
        Assert.Equal("--mc-work-start: 100%; --mc-work-end: 0%", columns[1].GetAttribute("style"));

        cut.Render(static parameters => parameters.Add(static p => p.StartHour, 0).Add(static p => p.EndHour, 5));
        columns = cut.FindAll(".mc-column");
        Assert.Equal("--mc-work-start: 100%; --mc-work-end: 100%", columns[0].GetAttribute("style"));
        Assert.Equal("--mc-work-start: 100%; --mc-work-end: 100%", columns[1].GetAttribute("style"));
    }

    [Fact]
    public void YearUsesGregorianMonthNames()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Year)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("fa-IR")));

        Assert.Equal("ژانویه", cut.FindAll(".mc-year-title")[0].TextContent);
    }

    [Fact]
    public async Task YearRedrawsOnlyWhenTheDayChanges()
    {
        var clock = new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 12, 10, 0, 0, TimeSpan.Zero) };
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Year)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.TimeProvider, clock));
        var renders = cut.RenderCount;

        clock.Now = clock.Now.AddMinutes(1);
        clock.Fire();
        await cut.InvokeAsync(static () => { });
        Assert.Equal(renders, cut.RenderCount);

        clock.Now = clock.Now.AddDays(1);
        clock.Fire();

        await cut.WaitForAssertionAsync(() => Assert.Equal("2026-11-13", cut.Find(".mc-year-day.mc-today").GetAttribute("data-date")));
    }

    [Fact]
    public void NoSecondaryOffsetKeepsOneTimeColumn()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.TimeZoneText, "JST"));

        Assert.DoesNotContain("mc-dual", cut.Find(".mc-timegrid").ClassList);
        Assert.Empty(cut.FindAll(".mc-zones"));
        Assert.Empty(cut.FindAll(".mc-time.mc-secondary"));
    }

    [Theory]
    [InlineData("en-US", "12/1")]
    [InlineData("ja-JP", "12/1")]
    [InlineData("en-GB", "1/12")]
    [InlineData("de-DE", "1.12")]
    public void TheFirstDayOfAMonthFollowsTheOrderOfTheCulture(string culture, string expected)
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, new DateOnly(2026, 12, 15))
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo(culture)));

        Assert.Contains(expected, cut.FindAll(".mc-date").Select(static x => x.TextContent));
    }

    [Fact]
    public async Task AnExceptionInAHandlerCalledFromTheScriptReachesTheRenderer()
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { Item("a", 9, 10) })
            .Add(static p => p.ItemClicked, static _ => throw new InvalidOperationException("app")));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnItemClickAsync("a", 0, 0, 0, 0, null)));

        Assert.True(Renderer.UnhandledException.IsCompleted);
        Assert.Same(thrown, await Renderer.UnhandledException.ConfigureAwait(true));
    }

    [Fact]
    public async Task CanceledHandlersAndLostConnectionsDoNotReachTheRenderer()
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { Item("a", 9, 10) })
            .Add(static p => p.ItemClicked, static _ => throw new OperationCanceledException())
            .Add(static p => p.DayClicked, static _ => throw new JSDisconnectedException("gone")));

        var bridge = new CalendarScriptBridge(cut.Instance);
        await Assert.ThrowsAsync<OperationCanceledException>(() => cut.InvokeAsync(() => bridge.OnItemClickAsync("a", 0, 0, 0, 0, null)));
        await Assert.ThrowsAsync<JSDisconnectedException>(() => cut.InvokeAsync(() => bridge.OnDayClickAsync("2026-11-12")));

        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public async Task CallsFromTheScriptAfterTheViewIsGoneDoNothing()
    {
        var clicked = 0;
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { Item("a", 9, 10) })
            .Add(static p => p.ItemClicked, _ => clicked++));
        var bridge = new CalendarScriptBridge(cut.Instance);
        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        await cut.InvokeAsync(() => bridge.OnItemClickAsync("a", 0, 0, 0, 0, null));

        Assert.Equal(0, clicked);
    }

    [Fact]
    public async Task AFailureAfterTheViewIsGoneDoesNotReachTheRenderer()
    {
        var pending = new TaskCompletionSource();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { Item("a", 9, 10) })
            .Add(static p => p.ItemClicked, async _ =>
            {
                await pending.Task.ConfigureAwait(true);
                throw new InvalidOperationException("late");
            }));

        var clicked = cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnItemClickAsync("a", 0, 0, 0, 0, null));
        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        pending.SetResult();

        await Assert.ThrowsAsync<InvalidOperationException>(() => clicked);

        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Theory]
    [InlineData(CalendarViewKind.Month)]
    [InlineData(CalendarViewKind.Week)]
    [InlineData(CalendarViewKind.Schedule)]
    public void ItemsThatShareAnIdAreStillDrawn(CalendarViewKind view)
    {
        var day = Thursday.ToDateTime(TimeOnly.MinValue);
        var timed = Item("c", 13, 14);
        var allDay = new CalendarItem { Id = "d", Title = "d", Start = day.AddDays(1), End = day.AddDays(2), AllDay = true };
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.View, view)
            .Add(static p => p.MonthLanes, 6)
            .Add(static p => p.Items, new[] { timed, allDay }));

        cut.Render(parameters => parameters.Add(static p => p.Items, new[]
        {
            Item("a", 9, 10),
            Item("a", 11, 12),
            new CalendarItem { Id = "b", Title = "b", Start = day, End = day.AddDays(1), AllDay = true },
            new CalendarItem { Id = "b", Title = "b", Start = day, End = day.AddDays(1), AllDay = true },
            timed,
            allDay
        }));

        Assert.NotEmpty(cut.FindAll("[data-id='a']"));
        Assert.NotEmpty(cut.FindAll("[data-id='b']"));
    }

    [Fact]
    public void ColorsWithAnAlphaAreKeptAndUrlsAreLeftOut()
    {
        string[] colors = ["rgb(87 148 242 / 80%)", "var(--brand)", "url(//example.com/x.png)", new('a', 65), new('a', 64), string.Empty];
        var items = new CalendarItem[colors.Length];
        for (var i = 0; i < colors.Length; i++)
        {
            items[i] = Item($"c{i}", 9 + i, 10 + i);
            items[i].Color = colors[i];
        }

        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));

        Assert.Contains("--mc-color: rgb(87 148 242 / 80%);", StyleOf(0), StringComparison.Ordinal);
        Assert.Contains("--mc-color: var(--brand);", StyleOf(1), StringComparison.Ordinal);
        Assert.DoesNotContain("--mc-color", StyleOf(2), StringComparison.Ordinal);
        Assert.DoesNotContain("--mc-color", StyleOf(3), StringComparison.Ordinal);
        Assert.Contains($"--mc-color: {colors[4]};", StyleOf(4), StringComparison.Ordinal);
        Assert.DoesNotContain("--mc-color", StyleOf(5), StringComparison.Ordinal);

        string StyleOf(int index) => cut.Find($".mc-event[data-id='c{index}']").GetAttribute("style") ?? string.Empty;
    }

    [Fact]
    public void ACultureWithAnotherCalendarIsCopiedOnce()
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("th-TH")));
        var first = cut.Instance.FormatCulture;

        cut.Render(static parameters => parameters.Add(static p => p.Date, Thursday.AddDays(1)));

        Assert.Same(first, cut.Instance.FormatCulture);
        Assert.IsType<GregorianCalendar>(first.DateTimeFormat.Calendar);
    }

    [Fact]
    public async Task TimesThatCannotBeReadAreIgnored()
    {
        var raised = new List<string>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { Item("a", 9, 10) })
            .Add(static p => p.RangeSelected, _ => raised.Add("select"))
            .Add(static p => p.ItemChanged, _ => raised.Add("change")));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnSelectAsync("1-01-01T10:00:00", "1-01-01T11:00:00", false, 0, 0, 0, 0, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnMoveAsync("a", "2026-11-13T12:00:00", "2026-11-13T25:00:00", false, null, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", null, "2026-11-13T25:00:00"));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeAsync("a", "2026-11-12", null));

        Assert.Empty(raised);
        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Theory]
    [InlineData(CalendarViewKind.Day)]
    [InlineData(CalendarViewKind.Days)]
    [InlineData(CalendarViewKind.Week)]
    [InlineData(CalendarViewKind.Month)]
    [InlineData(CalendarViewKind.Schedule)]
    [InlineData(CalendarViewKind.Year)]
    [InlineData(CalendarViewKind.Weeks)]
    public void EveryViewDrawsAtTheEndOfTheCalendar(CalendarViewKind view)
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, view)
            .Add(static p => p.Date, DateOnly.MaxValue));

        Assert.Single(cut.FindAll(".mussel-calendar"));
    }

    [Fact]
    public void TheLastMonthOfTheMonthViewIsNovember()
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, DateOnly.MaxValue));

        Assert.False(cut.Find(".mc-month-cell[data-date='9999-11-30']").ClassList.Contains("mc-outside"));
        Assert.True(cut.Find(".mc-month-cell[data-date='9999-12-01']").ClassList.Contains("mc-outside"));
    }

    [Fact]
    public void TheFirstYearKeepsTheColumnsOfTheWeek()
    {
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Year)
            .Add(static p => p.Date, DateOnly.MinValue)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        var january = cut.FindAll(".mc-year-grid")[0];
        Assert.Equal("Su", january.QuerySelector("th")?.TextContent);
        Assert.Equal([null, "0001-01-01"], january.QuerySelectorAll("tbody td").Take(2).Select(static x => x.GetAttribute("data-date")));
    }

    [Fact]
    public void ItemsThatNeverEndAreShown()
    {
        var item = new CalendarItem { Id = "a", Title = "a", Start = Thursday.ToDateTime(new TimeOnly(9, 0)), End = DateTime.MaxValue };
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { item }));

        Assert.NotEmpty(cut.FindAll("[data-id='a']"));
    }

    [Fact]
    public void ItemsThatStartAtTheEndOfTimeDoNotStopTheWeek()
    {
        CalendarItem[] items =
        [
            new() { Id = "timed", Title = "timed", Start = DateTime.MaxValue, End = DateTime.MaxValue },
            new() { Id = "allDay", Title = "allDay", Start = DateTime.MaxValue, End = DateTime.MaxValue, AllDay = true },
            Item("b", 9, 10)
        ];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Week)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items));

        Assert.NotEmpty(cut.FindAll("[data-id='b']"));
    }

    [Fact]
    public async Task ShiftsAndExtensionsPastTheEndsOfTimeDoNothing()
    {
        var late = new CalendarItem { Id = "late", Title = "late", Start = Thursday.ToDateTime(new TimeOnly(9, 0)), End = DateTime.MaxValue };
        var early = new CalendarItem { Id = "early", Title = "early", Start = DateTime.MinValue, End = DateTime.MinValue.AddHours(1) };
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, new[] { late, early })
            .Add(static p => p.ItemChanged, changes.Add));

        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnShiftAsync("late", 1, null, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnExtendAsync("late", "2026-11-12", 1));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnExtendDaysAsync("late", 1));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeDaysAsync("late", false, 1));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnResizeDaysAsync("late", true, -4_000_000));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnStepTimeAsync("early", "0001-01-01", -1));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnShiftAsync("early", -1, null, null));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnShiftAsync("early", Int32.MaxValue, null, null));

        Assert.Empty(changes);
        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public void ResourcesSplitEachDayIntoTheirColumns()
    {
        CalendarResource[] resources = [new() { Id = "r1", Title = "Yamada", Color = "#3274d9" }, new() { Id = "r2", Title = "Sato" }];
        var one = Item("one", 9, 10);
        one.ResourceIds = ["r1"];
        var both = Item("both", 11, 12);
        both.ResourceIds = ["r1", "r2"];
        var none = Item("none", 13, 14);
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Days)
            .Add(static p => p.DayCount, 2)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Resources, resources)
            .Add(static p => p.Items, new[] { one, both, none }));

        Assert.Equal(["2026-11-12 r1", "2026-11-12 r2", "2026-11-13 r1", "2026-11-13 r2"], cut.FindAll(".mc-column").Select(static x => $"{x.GetAttribute("data-date")} {x.GetAttribute("data-resource")}"));
        Assert.Equal(["Yamada", "Sato", "Yamada", "Sato"], cut.FindAll(".mc-resource-head").Select(static x => x.TextContent));
        Assert.Equal(["grid-row: 1; grid-column: 2 / span 2", "grid-row: 1; grid-column: 4 / span 2"], cut.FindAll(".mc-day-head").Select(static x => x.GetAttribute("style")));
        Assert.Contains("--mc-days: 4", cut.Find(".mc-timegrid").GetAttribute("style"), StringComparison.Ordinal);
        Assert.Equal(["r1"], cut.FindAll(".mc-event[data-id='one']").Select(static x => x.GetAttribute("data-resource")));
        Assert.Equal(["r1", "r2"], cut.FindAll(".mc-event[data-id='both']").Select(static x => x.GetAttribute("data-resource")));
        Assert.Empty(cut.FindAll(".mc-event[data-id='none']"));
        Assert.Contains("--mc-color: #3274d9", cut.Find(".mc-event[data-id='both'][data-resource='r1']").GetAttribute("style"), StringComparison.Ordinal);
        Assert.DoesNotContain("--mc-color", cut.Find(".mc-event[data-id='both'][data-resource='r2']").GetAttribute("style"), StringComparison.Ordinal);
    }

    [Fact]
    public void AllDayItemsOfAResourceAreCutByDay()
    {
        CalendarResource[] resources = [new() { Id = "r1", Title = "Yamada" }, new() { Id = "r2", Title = "Sato" }];
        var day = Thursday.ToDateTime(TimeOnly.MinValue);
        var trip = new CalendarItem { Id = "trip", Title = "trip", Start = day, End = day.AddDays(2), AllDay = true, ResourceIds = ["r2"] };
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Days)
            .Add(static p => p.DayCount, 2)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Resources, resources)
            .Add(static p => p.Items, new[] { trip }));

        var bars = cut.FindAll(".mc-bar[data-id='trip']");
        Assert.Equal(["grid-column: 3 / span 1", "grid-column: 5 / span 1"], bars.Select(static x => x.GetAttribute("style")!.Split(';')[0]));
        Assert.Equal([false, true], bars.Select(static x => x.ClassList.Contains("mc-continues-left")));
        Assert.Equal([true, false], bars.Select(static x => x.ClassList.Contains("mc-continues-right")));
        Assert.All(bars, static x => Assert.Equal("r2", x.GetAttribute("data-resource")));
        Assert.Equal(["r1", "r2", "r1", "r2"], cut.FindAll(".mc-allday-cell").Select(static x => x.GetAttribute("data-resource")));
    }

    [Fact]
    public void TheMonthShowsEveryItemWhenResourcesAreGiven()
    {
        var none = Item("none", 9, 10);
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Resources, [new() { Id = "r1", Title = "Yamada" }])
            .Add(static p => p.Items, new[] { none }));

        Assert.Single(cut.FindAll(".mc-bar[data-id='none']"));
        Assert.Empty(cut.FindAll(".mc-resource-head"));
    }

    [Fact]
    public async Task AMoveToAnotherResourceReplacesTheOneItLeaves()
    {
        CalendarResource[] resources = [new() { Id = "r1", Title = "r1" }, new() { Id = "r2", Title = "r2" }, new() { Id = "r3", Title = "r3" }];
        var item = Item("a", 9, 10);
        item.ResourceIds = ["r1", "r2"];
        var changes = new List<CalendarItemChangeEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Day)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Resources, resources)
            .Add(static p => p.Items, new[] { item })
            .Add(static p => p.ItemChanged, changes.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(() => bridge.OnMoveAsync("a", "2026-11-12T09:00:00", null, false, "r1", "r3"));
        await cut.InvokeAsync(() => bridge.OnMoveAsync("a", "2026-11-12T10:00:00", null, false, "r1", "r2"));
        await cut.InvokeAsync(() => bridge.OnMoveAsync("a", "2026-11-12T10:00:00", null, false, "r1", "x"));
        await cut.InvokeAsync(() => bridge.OnShiftAsync("a", 0, "r2", "r3"));
        await cut.InvokeAsync(() => bridge.OnShiftAsync("a", 0, "r1", "r2"));

        Assert.Equal(4, changes.Count);
        Assert.Equal(["r3", "r2"], changes[0].ResourceIds);
        Assert.Same(item.ResourceIds, changes[1].ResourceIds);
        Assert.Same(item.ResourceIds, changes[2].ResourceIds);
        Assert.Equal(["r1", "r3"], changes[3].ResourceIds);
        Assert.Equal((item.Start, item.End), (changes[3].Start, changes[3].End));
    }

    [Fact]
    public async Task SelectionsAndClicksTellTheResourceOfTheColumn()
    {
        CalendarResource[] resources = [new() { Id = "r1", Title = "r1" }, new() { Id = "r2", Title = "r2" }];
        var item = Item("a", 9, 10);
        item.ResourceIds = ["r1", "r2"];
        var selections = new List<CalendarSelectEventArgs>();
        var clicks = new List<CalendarItemEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Day)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Resources, resources)
            .Add(static p => p.Items, new[] { item })
            .Add(static p => p.RangeSelected, selections.Add)
            .Add(static p => p.ItemClicked, clicks.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(() => bridge.OnSelectAsync("2026-11-12T13:00:00", "2026-11-12T14:00:00", false, 0, 0, 0, 0, "r2"));
        await cut.InvokeAsync(() => bridge.OnSelectAsync("2026-11-12T13:00:00", "2026-11-12T14:00:00", false, 0, 0, 0, 0, "x"));
        await cut.InvokeAsync(() => bridge.OnItemClickAsync("a", 0, 0, 0, 0, "r1"));
        await cut.InvokeAsync(() => bridge.OnItemClickAsync("a", 0, 0, 0, 0, null));

        Assert.Equal(["r2", null], selections.Select(static x => x.ResourceId));
        Assert.Equal(["r1", null], clicks.Select(static x => x.ResourceId));
    }

    [Fact]
    public void TheShorterConstructorsKeepTheResources()
    {
        var item = Item("a", 9, 10);
        item.ResourceIds = ["r1"];

        Assert.Same(item.ResourceIds, new CalendarItemChangeEventArgs(item, item.Start, item.End, false).ResourceIds);
        Assert.Null(new CalendarSelectEventArgs(item.Start, item.End, false, default).ResourceId);
        Assert.Null(new CalendarItemEventArgs(item, default).ResourceId);
    }

    [Fact]
    public async Task ADropOnTheTimeGridKeepsTheLengthOfTheSourceToTheTick()
    {
        var drops = new List<CalendarDropEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.DefaultMinutes, 45)
            .Add(static p => p.Dropped, drops.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);
        var length = TimeSpan.FromMinutes(90) + TimeSpan.FromTicks(7);

        await cut.InvokeAsync(() => bridge.OnDropAsync("task-1", length.Ticks.ToString(CultureInfo.InvariantCulture), "2026-11-12T09:00:00", false, 1, 2, 3, 4, null));
        await cut.InvokeAsync(() => bridge.OnDropAsync("task-2", null, "2026-11-12T09:00:00", false, 0, 0, 0, 0, null));
        await cut.InvokeAsync(() => bridge.OnDropAsync(null, "1e9", "2026-11-12T23:30:00", false, 0, 0, 0, 0, null));

        Assert.Equal(["task-1", "task-2", null], drops.Select(static x => x.Value));
        Assert.Equal(new DateTime(2026, 11, 12, 9, 0, 0) + length, drops[0].End);
        Assert.Equal((new DateTime(2026, 11, 12, 9, 0, 0), false), (drops[0].Start, drops[0].AllDay));
        Assert.Equal(new CalendarAnchor(1, 2, 3, 4), drops[0].Anchor);
        Assert.Equal(new DateTime(2026, 11, 12, 9, 45, 0), drops[1].End);
        Assert.Equal(new DateTime(2026, 11, 13, 0, 15, 0), drops[2].End);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    public async Task ADropWithoutALengthTakesAnHourWhenDefaultMinutesIsZeroOrNegative(int minutes)
    {
        var drops = new List<CalendarDropEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.DefaultMinutes, minutes)
            .Add(static p => p.Dropped, drops.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(() => bridge.OnDropAsync("task", null, "2026-11-12T09:00:00", false, 0, 0, 0, 0, null));
        await cut.InvokeAsync(() => bridge.OnDropAsync("task", "0", "2026-11-12T09:00:00", false, 0, 0, 0, 0, null));
        await cut.InvokeAsync(() => bridge.OnDropAsync("task", null, "2026-11-12T00:00:00", true, 0, 0, 0, 0, null));

        Assert.Equal([new DateTime(2026, 11, 12, 10, 0, 0), new DateTime(2026, 11, 12, 10, 0, 0), new DateTime(2026, 11, 13)], drops.Select(static x => x.End));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-48)]
    public void AnHourTakes48PixelsWhenHourHeightIsZeroOrNegative(int height)
    {
        CalendarItem[] items = [Item("a", 10, 11)];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.HourHeight, height));

        Assert.Equal("--mussel-calendar-hour-height: 48px", cut.Find("div").GetAttribute("style"));
        Assert.Equal("top: 48px", cut.FindAll(".mc-time")[0].GetAttribute("style"));
        Assert.StartsWith("top: 480px; height: 48px;", cut.Find(".mc-event").GetAttribute("style"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    public void AShortItemTakesFifteenMinutesWhenSlotMinutesIsZeroOrNegative(int minutes)
    {
        CalendarItem[] items = [Item("a", 10, 10.05)];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.HourHeight, 120)
            .Add(static p => p.SlotMinutes, minutes));

        Assert.StartsWith("top: 1200px; height: 30px;", cut.Find(".mc-event").GetAttribute("style"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(15)]
    [InlineData(30)]
    [InlineData(60)]
    public void AShortItemTakesFifteenMinutesWhateverTheStep(int minutes)
    {
        CalendarItem[] items = [Item("a", 9, 9.25), Item("b", 9.25, 9.5), Item("c", 9.5, 10), Item("d", 10, 10.05), Item("e", 10.05, 10.1)];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Day)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, items)
            .Add(static p => p.HourHeight, 120)
            .Add(static p => p.SlotMinutes, minutes));

        Assert.Equal(["1080px 30px 100%", "1110px 30px 100%", "1140px 60px 100%", "1200px 30px 50%", "1206px 30px 50%"], cut.FindAll(".mc-event").Select(static x => $"{StyleValueOf(x, "top")} {StyleValueOf(x, "height")} {StyleValueOf(x, "width")![5..].Split(' ')[0]}"));
    }

    [Theory]
    [InlineData(CalendarViewKind.Day, 1)]
    [InlineData(CalendarViewKind.Week, 7)]
    [InlineData(CalendarViewKind.Days, 4)]
    [InlineData(CalendarViewKind.Weeks, 14)]
    [InlineData(CalendarViewKind.Month, 35)]
    [InlineData(CalendarViewKind.Schedule, 1)]
    [InlineData(CalendarViewKind.Year, 365)]
    public void EachShownDayIsMarkedOncePerRender(CalendarViewKind view, int count)
    {
        var days = new List<DateOnly>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, view)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Items, [OnDay("a", Thursday)])
            .Add(static p => p.Resources, [new CalendarResource { Id = "r1", Title = "One" }, new CalendarResource { Id = "r2", Title = "Two" }])
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(p => p.DayMark, day =>
            {
                days.Add(day);
                return null;
            }));
        Assert.Equal((count, count), (days.Count, days.Distinct().Count()));

        days.Clear();
        cut.Render();
        Assert.Equal((count, count), (days.Count, days.Distinct().Count()));
    }

    [Fact]
    public void EveryColumnOfADayTakesItsMark()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Resources, [new CalendarResource { Id = "r1", Title = "One" }, new CalendarResource { Id = "r2", Title = "Two" }])
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DayMark, static day => Marks.GetValueOrDefault(day)));
        string?[] off = ["2026-11-10", "2026-11-10", "2026-11-11", "2026-11-11"];
        Assert.Equal(off, cut.FindAll(".mc-column.mc-off").Select(static x => x.GetAttribute("data-date")));
        Assert.Equal(off, cut.FindAll(".mc-allday-cell.mc-off").Select(static x => x.GetAttribute("data-date")));

        cut.Render(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Day).Add(static p => p.Date, new DateOnly(2026, 11, 11)));
        Assert.Equal(2, cut.FindAll(".mc-column.mc-off").Count);
        cut.Render(static parameters => parameters.Add(static p => p.DayMark, null));
        Assert.Empty(cut.FindAll(".mc-off"));
    }

    [Fact]
    public async Task ADropOnDaysRoundsTheLengthUpToWholeDays()
    {
        var drops = new List<CalendarDropEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Month)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Dropped, drops.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        foreach (var hours in new[] { 0.5, 24, 24.001, 36, 48 })
        {
            var ticks = TimeSpan.FromHours(hours).Ticks.ToString(CultureInfo.InvariantCulture);
            await cut.InvokeAsync(() => bridge.OnDropAsync("task", ticks, "2026-11-12T00:00:00", true, 0, 0, 0, 0, null));
        }

        await cut.InvokeAsync(() => bridge.OnDropAsync("task", null, "2026-11-12T00:00:00", true, 0, 0, 0, 0, null));

        Assert.All(drops, static x => Assert.Equal((new DateTime(2026, 11, 12), true), (x.Start, x.AllDay)));
        double[] days = [1, 1, 2, 2, 2, 1];
        Assert.Equal(days, drops.Select(static x => (x.End - x.Start).TotalDays));
    }

    [Fact]
    public async Task OnlyAViewWithDroppedThatIsNotReadOnlyTakesADrop()
    {
        var drops = new List<CalendarDropEventArgs>();
        var cut = Render<MusselCalendarView>(static parameters => parameters.Add(static p => p.Date, Thursday));
        var root = cut.Find("div");
        Assert.Equal("false", root.GetAttribute("data-drop"));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnDropAsync("task", null, "2026-11-12T09:00:00", false, 0, 0, 0, 0, null));

        cut.Render(parameters => parameters.Add(static p => p.Dropped, drops.Add).Add(static p => p.ReadOnly, true));
        Assert.Equal("true", root.GetAttribute("data-drop"));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnDropAsync("task", null, "2026-11-12T09:00:00", false, 0, 0, 0, 0, null));
        Assert.Empty(drops);

        cut.Render(static parameters => parameters.Add(static p => p.ReadOnly, false));
        await cut.InvokeAsync(() => new CalendarScriptBridge(cut.Instance).OnDropAsync("task", null, "2026-11-12T09:00:00", false, 0, 0, 0, 0, null));
        Assert.Single(drops);
    }

    [Fact]
    public async Task ADropNamesOnlyAKnownResourceAndEndsWithinTheCalendar()
    {
        var drops = new List<CalendarDropEventArgs>();
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Resources, [new CalendarResource { Id = "r1", Title = "One" }])
            .Add(static p => p.Dropped, drops.Add));
        var bridge = new CalendarScriptBridge(cut.Instance);

        await cut.InvokeAsync(() => bridge.OnDropAsync("a", null, "2026-11-12T09:00:00", false, 0, 0, 0, 0, "r1"));
        await cut.InvokeAsync(() => bridge.OnDropAsync("b", null, "2026-11-12T09:00:00", false, 0, 0, 0, 0, "r9"));
        await cut.InvokeAsync(() => bridge.OnDropAsync("c", TimeSpan.FromHours(2).Ticks.ToString(CultureInfo.InvariantCulture), "9999-12-31T23:00:00", false, 0, 0, 0, 0, null));
        await cut.InvokeAsync(() => bridge.OnDropAsync("d", null, "9999-12-31T00:00:00", true, 0, 0, 0, 0, null));
        await cut.InvokeAsync(() => bridge.OnDropAsync("e", null, "2026-11-12 09:00", false, 0, 0, 0, 0, null));

        Assert.Equal(["a", "b"], drops.Select(static x => x.Value));
        Assert.Equal(["r1", null], drops.Select(static x => x.ResourceId));
    }

    private static CalendarItem Item(string id, double startHour, double endHour)
    {
        var start = Thursday.ToDateTime(TimeOnly.MinValue);
        return new CalendarItem { Id = id, Title = id, Start = start.AddHours(startHour), End = start.AddHours(endHour) };
    }

    private static string? StyleValueOf(IElement element, string name) =>
        element.GetAttribute("style")?.Split("; ").FirstOrDefault(x => x.StartsWith($"{name}: ", StringComparison.Ordinal))?[(name.Length + 2)..];

    private static CalendarItem OnDay(string id, DateOnly day)
    {
        var start = day.ToDateTime(new TimeOnly(9, 0));
        return new CalendarItem { Id = id, Title = id, Start = start, End = start.AddHours(1) };
    }

    private static List<CalendarItem> Many(int days, int perDay) => [.. Enumerable.Range(0, days * perDay).Select(x => OnDay($"{x}", Thursday.AddDays(x / perDay)))];

    private static int DaysOf(IRenderedComponent<MusselCalendarView> cut) => cut.FindAll(".mc-schedule-day").Count;

    private static List<string> ScheduleTitles(IRenderedComponent<MusselCalendarView> cut) => [.. cut.FindAll(".mc-schedule-title").Select(static x => x.TextContent)];

    private static (bool Off, string? Title, string? Style) MonthDay(IRenderedComponent<MusselCalendarView> cut, string date)
    {
        var cell = cut.Find($".mc-month-cell[data-date='{date}']");
        var button = cell.QuerySelector(".mc-date");
        return (cell.ClassList.Contains("mc-off"), button?.GetAttribute("title"), button?.GetAttribute("style"));
    }

    private IRenderedComponent<MusselCalendarView> RenderWithMarks(CalendarViewKind view, DateOnly date, IReadOnlyList<CalendarItem>? items = null) =>
        Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, view)
            .Add(static p => p.Date, date)
            .Add(static p => p.Items, items ?? [])
            .Add(static p => p.DayMark, static day => Marks.GetValueOrDefault(day))
            .Add(static p => p.TimeProvider, new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero) })
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

    public sealed class ScheduleHost : ComponentBase
    {
        [Parameter]
        public Action<ScheduleHost, CalendarRange>? Extended { get; set; }

        public IList<CalendarItem> Items { get; } = [];

        public DateOnly Date { get; set; } = Thursday;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MusselCalendarView>(0);
            builder.AddComponentParameter(1, nameof(MusselCalendarView.View), CalendarViewKind.Schedule);
            builder.AddComponentParameter(2, nameof(MusselCalendarView.Date), Date);
            builder.AddComponentParameter(3, nameof(MusselCalendarView.Items), Items.ToArray());
            builder.AddComponentParameter(4, nameof(MusselCalendarView.ScheduleExtended), EventCallback.Factory.Create<CalendarRange>(this, range => Extended?.Invoke(this, range)));
            builder.CloseComponent();
        }
    }
}
