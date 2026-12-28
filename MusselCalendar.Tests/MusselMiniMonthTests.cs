namespace MusselCalendar;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using MusselCalendar.Internal;

public sealed class MusselMiniMonthTests : BunitContext
{
    private static readonly DateOnly Thursday = new(2026, 11, 12);

    public MusselMiniMonthTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void HighlightMarksRange()
    {
        var cut = Render<MusselMiniMonth>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.FirstDayOfWeek, DayOfWeek.Monday)
            .Add(static p => p.Highlight, CalendarRange.Of(CalendarViewKind.Week, Thursday, DayOfWeek.Monday, 1))
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal(42, cut.FindAll(".mm-day").Count);
        Assert.Equal(7, cut.FindAll(".mm-in-range").Count);
        Assert.Equal("12", cut.Find(".mm-selected").TextContent);
    }

    [Fact]
    public void WithoutAFirstDayTheWeekStartsAsInTheCulture()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-EG");
        var cut = Render<MusselMiniMonth>(static parameters => parameters.Add(static p => p.Date, Thursday).Add(static p => p.ShowWeekNumbers, true));
        Assert.Equal("2026-10-31", cut.Find(".mm-day").GetAttribute("data-date"));

        cut.Render(static parameters => parameters.Add(static p => p.Culture, CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal("2026-10-26", cut.Find(".mm-day").GetAttribute("data-date"));
        Assert.Equal("Montag", cut.Find(".mm-weekday").GetAttribute("abbr"));
        Assert.Equal("44", cut.Find(".mm-week-number").TextContent);

        cut.Render(static parameters => parameters.Add(static p => p.FirstDayOfWeek, DayOfWeek.Sunday));
        Assert.Equal("2026-11-01", cut.Find(".mm-day").GetAttribute("data-date"));
    }

    [Fact]
    public void WeekNumbersHeadEachRowWithTheIsoWeekOfItsThursday()
    {
        var cut = Render<MusselMiniMonth>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.ShowWeekNumbers, true)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        var numbers = cut.FindAll("tbody th.mm-week-number");
        Assert.Equal(["45", "46", "47", "48", "49", "50"], numbers.Select(static x => x.TextContent));
        Assert.All(numbers, static x => Assert.Equal("row", x.GetAttribute("scope")));
        Assert.Single(cut.FindAll("thead td.mm-week-head"));
        Assert.Equal(42, cut.FindAll(".mm-day").Count);

        cut.Render(static parameters => parameters.Add(static p => p.FirstDayOfWeek, DayOfWeek.Monday));
        Assert.Equal(["44", "45", "46", "47", "48", "49"], cut.FindAll("tbody th.mm-week-number").Select(static x => x.TextContent));

        cut.Render(static parameters => parameters.Add(static p => p.ShowWeekNumbers, false));
        Assert.Empty(cut.FindAll(".mm-week-number, .mm-week-head"));
    }

    [Theory]
    [InlineData(DayOfWeek.Sunday)]
    [InlineData(DayOfWeek.Monday)]
    [InlineData(DayOfWeek.Tuesday)]
    [InlineData(DayOfWeek.Wednesday)]
    [InlineData(DayOfWeek.Thursday)]
    [InlineData(DayOfWeek.Friday)]
    [InlineData(DayOfWeek.Saturday)]
    public void AThursdayHasTheSameWeekNumberWhateverTheFirstDayOfTheWeekIs(DayOfWeek first)
    {
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.FirstDayOfWeek, first)
            .Add(static p => p.ShowWeekNumbers, true)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal("46", cut.FindAll("tbody tr").Single(static x => x.QuerySelector(".mm-selected") is not null).QuerySelector(".mm-week-number")!.TextContent);
    }

    [Fact]
    public void WeekNumbersReachTheFirstAndTheLastWeekOfTheCalendar()
    {
        var first = Render<MusselMiniMonth>(static parameters => parameters
            .Add(static p => p.Date, DateOnly.MinValue)
            .Add(static p => p.ShowWeekNumbers, true)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        Assert.Equal(["1", "2", "3", "4", "5", "6"], first.FindAll("tbody th.mm-week-number").Select(static x => x.TextContent));

        var last = Render<MusselMiniMonth>(static parameters => parameters
            .Add(static p => p.Date, DateOnly.MaxValue)
            .Add(static p => p.FirstDayOfWeek, DayOfWeek.Friday)
            .Add(static p => p.ShowWeekNumbers, true)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        Assert.Equal(["48", "49", "50", "51", "52", "52"], last.FindAll("tbody th.mm-week-number").Select(static x => x.TextContent));
    }

    [Fact]
    public void GridFollowsDatePickerPattern()
    {
        var clock = new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero) };
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.TimeProvider, clock));

        var title = cut.Find(".mm-title");
        Assert.Equal("polite", title.GetAttribute("aria-live"));
        Assert.Equal(title.Id, cut.Find("table[role='grid']").GetAttribute("aria-labelledby"));
        var header = cut.Find("th");
        Assert.Equal(("col", "Sunday", "Su"), (header.GetAttribute("scope"), header.GetAttribute("abbr"), header.TextContent));
        Assert.Equal(["2026-11-12"], cut.FindAll("td[tabindex='0']").Select(static x => x.GetAttribute("data-date")));
        Assert.Equal(["2026-11-12"], cut.FindAll("td[aria-selected]").Select(static x => x.GetAttribute("data-date")));
        Assert.Equal(["2026-11-10"], cut.FindAll("td[aria-current='date']").Select(static x => x.GetAttribute("data-date")));
        Assert.Equal("Thursday, 12 November 2026", cut.Find("td[aria-selected='true']").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task AFocusAskedForWhileTheScriptIsAttachingRunsOnceAfterIt()
    {
        var runtime = new LateRuntime { Module = { Hold = "attachMiniMonth" } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var next = new DateOnly(2026, 12, 3);
        var cut = Render<MusselMiniMonth>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("attachMiniMonth", runtime.Module.Calls));

        await cut.Find("td[data-date='2026-12-03']").ClickAsync(new MouseEventArgs());
        cut.Render(parameters => parameters.Add(static p => p.Date, next));
        await cut.InvokeAsync(runtime.Module.Resume.SetResult);
        await cut.WaitForAssertionAsync(() => Assert.Contains("focus", runtime.Module.Calls));
        cut.Render(static parameters => parameters.Add(static p => p.Highlight, CalendarRange.Of(CalendarViewKind.Week, new DateOnly(2026, 12, 3), DayOfWeek.Sunday, 1)));

        Assert.Single(runtime.Module.Calls, static x => x == "focus");
    }

    [Fact]
    public async Task AFailedFocusBeforeTheScriptIsAttachedStillMarksTheMonthAttached()
    {
        var runtime = new LateRuntime { Module = { Hold = "attachMiniMonth", Fail = "focus" } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselMiniMonth>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("attachMiniMonth", runtime.Module.Calls));

        await cut.Find("td[data-date='2026-12-03']").ClickAsync(new MouseEventArgs());
        cut.Render(static parameters => parameters.Add(static p => p.Date, new DateOnly(2026, 12, 3)));
        await cut.InvokeAsync(runtime.Module.Resume.SetResult);

        await cut.WaitForAssertionAsync(() => Assert.Contains("ready", runtime.Module.Calls));
        Assert.Equal(["attachMiniMonth", "focus", "ready"], runtime.Module.Calls);
        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public async Task DisposingWhileACallThatWaitedRunsStopsTheRest()
    {
        var runtime = new LateRuntime { Module = { Hold = "focus" } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselMiniMonth>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        await cut.Find("td[data-date='2026-12-03']").ClickAsync(new MouseEventArgs());
        cut.Render(static parameters => parameters.Add(static p => p.Date, new DateOnly(2026, 12, 3)));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("focus", runtime.Module.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        await cut.InvokeAsync(runtime.Module.Resume.SetResult);

        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public void TheFirstMonthDoesNotGoBack()
    {
        DateOnly? shown = null;
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, DateOnly.MinValue)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.MonthChanged, month => shown = month));

        cut.FindAll(".mm-nav")[0].Click();

        Assert.Null(shown);
        Assert.Equal("Su", cut.Find("th").TextContent);
        Assert.Equal([null, "0001-01-01"], cut.FindAll("tbody td").Take(2).Select(static x => x.GetAttribute("data-date")));
    }

    [Fact]
    public void TheLastMonthDoesNotGoForward()
    {
        DateOnly? shown = null;
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, DateOnly.MaxValue)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.MonthChanged, month => shown = month));

        cut.FindAll(".mm-nav")[1].Click();

        var cells = cut.FindAll("tbody td");
        Assert.Null(shown);
        Assert.Equal("9999-12-31", cells[33].GetAttribute("data-date"));
        Assert.All(cells.Skip(34), static x => Assert.Null(x.GetAttribute("data-date")));
    }

    [Fact]
    public void ClickSelectsDay()
    {
        DateOnly? selected = null;
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.DateChanged, day => selected = day));

        cut.Find("td[data-date='2026-11-25']").Click();

        Assert.Equal(new DateOnly(2026, 11, 25), selected);
    }

    [Fact]
    public void DateMovesMonthWhenMonthIsNotGiven()
    {
        var months = new List<DateOnly>();
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.MonthChanged, months.Add));

        cut.Render(static parameters => parameters.Add(static p => p.Date, new DateOnly(2026, 12, 3)));

        Assert.Equal([new DateOnly(2026, 12, 1)], months);
        Assert.Equal("2026 December", cut.Find(".mm-title").TextContent);
    }

    [Fact]
    public void GivenMonthStaysWhenDateChanges()
    {
        var months = new List<DateOnly>();
        var november = new DateOnly(2026, 11, 1);
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Month, november)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.MonthChanged, months.Add));

        cut.Render(parameters => parameters
            .Add(static p => p.Date, new DateOnly(2026, 12, 3))
            .Add(static p => p.Month, november));

        Assert.Empty(months);
        Assert.Equal("2026 November", cut.Find(".mm-title").TextContent);
        Assert.Contains("mm-outside", cut.Find("td[aria-selected='true']").ClassList);
    }

    [Fact]
    public void NextButtonRaisesMonthChanged()
    {
        var months = new List<DateOnly>();
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.MonthChanged, months.Add));

        cut.FindAll(".mm-nav")[1].Click();

        Assert.Equal([new DateOnly(2026, 12, 1)], months);
        Assert.Equal("2026 December", cut.Find(".mm-title").TextContent);
        Assert.Equal(["2026-12-01"], cut.FindAll("td[tabindex='0']").Select(static x => x.GetAttribute("data-date")));
    }

    [Fact]
    public async Task AMonthTheAppRefusesGoesBackToTheGivenMonth()
    {
        var host = Render<MonthHost>(static parameters => parameters.Add(static p => p.Last, new DateOnly(2026, 12, 1)));
        Assert.Equal("2026 November", host.Find(".mm-title").TextContent);

        await host.FindAll(".mm-nav")[1].ClickAsync(new MouseEventArgs());
        Assert.Equal("2026 December", host.Find(".mm-title").TextContent);

        await host.FindAll(".mm-nav")[1].ClickAsync(new MouseEventArgs());
        Assert.Equal("2026 December", host.Find(".mm-title").TextContent);

        var bridge = new MiniMonthScriptBridge(host.FindComponent<MusselMiniMonth>().Instance);
        await host.InvokeAsync(() => bridge.OnFocusDateAsync("2027-01-01"));
        Assert.Equal("2026 December", host.Find(".mm-title").TextContent);
        Assert.Equal(["2026-12-01"], host.FindAll("td[tabindex='0']").Select(static x => x.GetAttribute("data-date")));

        await host.InvokeAsync(() => bridge.OnFocusDateAsync("2026-11-30"));
        Assert.Equal("2026 November", host.Find(".mm-title").TextContent);
        Assert.Equal(["2026-11-30"], host.FindAll("td[tabindex='0']").Select(static x => x.GetAttribute("data-date")));
        Assert.Equal([new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 1), new DateOnly(2026, 11, 1)], host.Instance.Asked);
    }

    [Fact]
    public async Task AMonthStaysShownUntilTheAppHasAnswered()
    {
        var answer = new TaskCompletionSource();
        var november = new DateOnly(2026, 11, 1);
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Month, november)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.MonthChanged, async _ => await answer.Task.ConfigureAwait(true)));

        var click = cut.FindAll(".mm-nav")[1].ClickAsync(new MouseEventArgs());
        Assert.Equal("2026 December", cut.Find(".mm-title").TextContent);
        cut.Render(parameters => parameters.Add(static p => p.Month, november));
        Assert.Equal("2026 December", cut.Find(".mm-title").TextContent);

        answer.SetResult();
        await click.ConfigureAwait(true);

        Assert.Equal("2026 November", cut.Find(".mm-title").TextContent);
    }

    [Fact]
    public async Task AnAnswerToAnEarlierMonthLeavesTheLaterOneShown()
    {
        TaskCompletionSource[] answers = [new(), new()];
        var asked = 0;
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Month, new DateOnly(2026, 11, 1))
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.MonthChanged, async _ => await answers[asked++].Task.ConfigureAwait(true)));
        var first = cut.FindAll(".mm-nav")[1].ClickAsync(new MouseEventArgs());
        var second = cut.FindAll(".mm-nav")[1].ClickAsync(new MouseEventArgs());

        answers[0].SetResult();
        await first.ConfigureAwait(true);
        Assert.Equal("2027 January", cut.Find(".mm-title").TextContent);

        answers[1].SetResult();
        await second.ConfigureAwait(true);
        Assert.Equal("2026 November", cut.Find(".mm-title").TextContent);
    }

    [Fact]
    public void AGivenMonthWithoutAHandlerStillMoves()
    {
        var cut = Render<MusselMiniMonth>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Month, new DateOnly(2026, 11, 1))
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        cut.FindAll(".mm-nav")[1].Click();

        Assert.Equal("2026 December", cut.Find(".mm-title").TextContent);
    }

    [Fact]
    public async Task ScriptMovesFocusAndSelects()
    {
        var months = new List<DateOnly>();
        DateOnly? selected = null;
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.MonthChanged, months.Add)
            .Add(static p => p.DateChanged, day => selected = day));

        await cut.InvokeAsync(() => new MiniMonthScriptBridge(cut.Instance).OnFocusDateAsync("2026-11-20"));
        Assert.Empty(months);

        await cut.InvokeAsync(() => new MiniMonthScriptBridge(cut.Instance).OnFocusDateAsync("2026-12-03"));
        Assert.Equal([new DateOnly(2026, 12, 1)], months);
        Assert.Equal(["2026-12-03"], cut.FindAll("td[tabindex='0']").Select(static x => x.GetAttribute("data-date")));

        await cut.InvokeAsync(() => new MiniMonthScriptBridge(cut.Instance).OnSelectDateAsync("2026-12-04"));
        Assert.Equal(new DateOnly(2026, 12, 4), selected);
    }

    [Fact]
    public void MarksColorDaysButNotTodayTheSelectedDateOrOtherMonths()
    {
        var marks = new Dictionary<DateOnly, CalendarDayMark>
        {
            [new DateOnly(2026, 11, 10)] = new() { Label = "Today", Off = true, Color = "#d93025" },
            [new DateOnly(2026, 11, 11)] = new() { Label = "Holiday", Off = true, Color = "#d93025" },
            [Thursday] = new() { Label = "Selected", Color = "#d93025" },
            [new DateOnly(2026, 11, 13)] = new() { Color = "red; position: fixed" },
            [new DateOnly(2026, 12, 5)] = new() { Label = "Outside", Color = "#d93025" }
        };
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.DayMark, marks.GetValueOrDefault)
            .Add(static p => p.TimeProvider, new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero) })
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal(("Holiday", "color: #d93025"), Day(cut, "2026-11-11"));
        Assert.Equal(("Today", null), Day(cut, "2026-11-10"));
        Assert.Equal(("Selected", null), Day(cut, "2026-11-12"));
        Assert.Equal((null, null), Day(cut, "2026-11-13"));
        Assert.Equal(("Outside", null), Day(cut, "2026-12-05"));
        Assert.Empty(cut.FindAll(".mc-off, .mm-off"));
    }

    [Fact]
    public void TodayMovesAtMidnight()
    {
        var clock = new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 12, 23, 59, 30, TimeSpan.Zero) };
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.TimeProvider, clock));
        Assert.Equal("12", cut.Find(".mm-today").TextContent);
        Assert.Equal((TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1)), Assert.Single(clock.Timings));

        clock.Now = clock.Now.AddSeconds(30);
        clock.Fire();

        cut.WaitForAssertion(() => Assert.Equal("13", cut.Find(".mm-today").TextContent));
    }

    [Fact]
    public async Task AnExceptionInAHandlerCalledFromTheScriptReachesTheRenderer()
    {
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.DateChanged, static _ => throw new InvalidOperationException("app")));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => new MiniMonthScriptBridge(cut.Instance).OnSelectDateAsync("2026-11-20")));

        Assert.True(Renderer.UnhandledException.IsCompleted);
        Assert.Same(thrown, await Renderer.UnhandledException.ConfigureAwait(true));
    }

    [Fact]
    public async Task CanceledHandlersAndLostConnectionsDoNotReachTheRenderer()
    {
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.DateChanged, static _ => throw new OperationCanceledException())
            .Add(static p => p.MonthChanged, static _ => throw new JSDisconnectedException("gone")));

        var bridge = new MiniMonthScriptBridge(cut.Instance);
        await Assert.ThrowsAsync<OperationCanceledException>(() => cut.InvokeAsync(() => bridge.OnSelectDateAsync("2026-11-20")));
        await Assert.ThrowsAsync<JSDisconnectedException>(() => cut.InvokeAsync(() => bridge.OnFocusDateAsync("2026-12-03")));

        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public async Task AFailureAfterTheMonthIsGoneDoesNotReachTheRenderer()
    {
        var pending = new TaskCompletionSource();
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.DateChanged, async _ =>
            {
                await pending.Task.ConfigureAwait(true);
                throw new InvalidOperationException("late");
            }));

        var selected = cut.InvokeAsync(() => new MiniMonthScriptBridge(cut.Instance).OnSelectDateAsync("2026-11-20"));
        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        pending.SetResult();

        await Assert.ThrowsAsync<InvalidOperationException>(() => selected);

        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public async Task CallsFromTheScriptAfterTheMonthIsGoneDoNothing()
    {
        var selected = 0;
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.DateChanged, _ => selected++));
        var bridge = new MiniMonthScriptBridge(cut.Instance);
        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        await cut.InvokeAsync(() => bridge.OnSelectDateAsync("2026-11-20"));

        Assert.Equal(0, selected);
    }

    [Fact]
    public async Task DisposingTellsTheScriptAndReleasesIt()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselMiniMonth>(static parameters => parameters.Add(static p => p.Date, Thursday));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("ready", instance.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        Assert.Equal(["attachMiniMonth"], runtime.Module.Calls);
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
        var cut = Render<MusselMiniMonth>(static parameters => parameters.Add(static p => p.Date, Thursday));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("ready", instance.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        Assert.Contains("dispose", instance.Calls);
        Assert.True(instance.Released);
        Assert.True(runtime.Module.Released);
    }

    [Fact]
    public async Task TheScriptThatArrivesAfterTheMonthIsGoneIsReleased()
    {
        var runtime = new LateRuntime();
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselMiniMonth>(static parameters => parameters.Add(static p => p.Date, Thursday));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));

        await cut.WaitForAssertionAsync(() => Assert.True(runtime.Module.Released));
        Assert.DoesNotContain("attachMiniMonth", runtime.Module.Calls);
    }

    [Fact]
    public async Task DisposingWhileTheScriptIsAttachingReleasesWhatAttachReturns()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Hold = "attachMiniMonth", Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselMiniMonth>(static parameters => parameters.Add(static p => p.Date, Thursday));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Equal(["attachMiniMonth"], runtime.Module.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        await cut.InvokeAsync(runtime.Module.Resume.SetResult);

        await cut.WaitForAssertionAsync(() => Assert.True(instance.Released));
        Assert.False(Renderer.UnhandledException.IsCompleted);
        Assert.Equal(["dispose"], instance.Calls);
        Assert.True(runtime.Module.Released);
    }

    [Fact]
    public async Task AnExceptionFromMonthChangedWhileFocusingReachesTheRenderer()
    {
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.MonthChanged, static _ => throw new InvalidOperationException("app")));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => new MiniMonthScriptBridge(cut.Instance).OnFocusDateAsync("2026-12-03")));

        Assert.True(Renderer.UnhandledException.IsCompleted);
        Assert.Same(thrown, await Renderer.UnhandledException.ConfigureAwait(true));
    }

    [Fact]
    public void ACultureWithAnotherCalendarIsCopiedOnce()
    {
        var cut = Render<MusselMiniMonth>(parameters => parameters
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("th-TH")));
        var first = cut.Instance.FormatCulture;

        cut.Render(static parameters => parameters.Add(static p => p.Date, Thursday.AddDays(1)));

        Assert.Same(first, cut.Instance.FormatCulture);
        Assert.IsType<GregorianCalendar>(first.DateTimeFormat.Calendar);
    }

    [Fact]
    public void RootKeepsOwnClass()
    {
        var cut = Render<MusselMiniMonth>(static parameters => parameters
            .Add(static p => p.Date, Thursday)
            .AddUnmatched("class", "picker"));

        Assert.Equal("mussel-mini-month picker", cut.Find("div").GetAttribute("class"));
    }

    private static (string? Title, string? Style) Day(IRenderedComponent<MusselMiniMonth> cut, string date)
    {
        var cell = cut.Find($"td[data-date='{date}']");
        return (cell.GetAttribute("title"), cell.QuerySelector("span")?.GetAttribute("style"));
    }

    public sealed class MonthHost : ComponentBase
    {
        private readonly List<DateOnly> asked = [];

        private DateOnly month = new(2026, 11, 1);

        [Parameter]
        public DateOnly Last { get; set; }

        public IReadOnlyList<DateOnly> Asked => asked;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MusselMiniMonth>(0);
            builder.AddComponentParameter(1, nameof(MusselMiniMonth.Date), Thursday);
            builder.AddComponentParameter(2, nameof(MusselMiniMonth.Culture), CultureInfo.InvariantCulture);
            builder.AddComponentParameter(3, nameof(MusselMiniMonth.Month), month);
            builder.AddComponentParameter(4, nameof(MusselMiniMonth.MonthChanged), EventCallback.Factory.Create<DateOnly>(this, OnMonthChanged));
            builder.CloseComponent();
        }

        private void OnMonthChanged(DateOnly value)
        {
            asked.Add(value);
            month = value <= Last ? value : month;
        }
    }
}
