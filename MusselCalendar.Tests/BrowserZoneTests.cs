namespace MusselCalendar;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using MusselCalendar.Internal;

public sealed class BrowserZoneTests : BunitContext
{
    private static readonly int ServerOffset = (int)TimeZoneInfo.Local.GetUtcOffset(DateTimeOffset.UtcNow).TotalMinutes;

    private static readonly int FarOffset = ServerOffset > 0 ? ServerOffset - (12 * 60) : ServerOffset + (12 * 60);

    private readonly LateRuntime runtime = new();

    public BrowserZoneTests()
    {
        Services.AddSingleton<IJSRuntime>(runtime);
    }

    [Theory]
    [InlineData("Asia/Tokyo", 540)]
    [InlineData("America/New_York", -300)]
    [InlineData("Asia/Kathmandu", 345)]
    public void AKnownNameGivesItsZoneAlsoWithAnotherOffset(string id, int offset)
    {
        var zone = BrowserZone.Find(id, 60);
        Assert.Equal(TimeSpan.FromMinutes(offset), zone.GetUtcOffset(new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero)));
        Assert.Equal(id == "America/New_York", zone.SupportsDaylightSavingTime);
    }

    [Theory]
    [InlineData("Nowhere/City", 540)]
    [InlineData("", 345)]
    [InlineData(null, -210)]
    [InlineData("../etc/passwd", 0)]
    [InlineData("a\0b", 840)]
    [InlineData(null, -840)]
    public void AnUnknownNameGivesAZoneOfTheOffset(string? id, int offset)
    {
        var zone = BrowserZone.Find(id, offset);
        Assert.Equal((TimeSpan.FromMinutes(offset), false), (zone.BaseUtcOffset, zone.SupportsDaylightSavingTime));
    }

    [Theory]
    [InlineData(841)]
    [InlineData(-841)]
    [InlineData(Int32.MaxValue)]
    [InlineData(Int32.MinValue)]
    public void AnOffsetOutOfRangeLeavesTheZoneOfTheServer(int offset) => Assert.Same(TimeZoneInfo.Local, BrowserZone.Find(null, offset));

    [Fact]
    public async Task TheViewShowsTheTimeOfTheBrowserOnceItIsKnown()
    {
        var cut = Render<MusselCalendarView>(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Days).Add(static p => p.DayCount, 5).Add(static p => p.Date, DateOnly.FromDateTime(DateTime.Today.AddDays(-2))));
        Assert.Equal(TextOf(TimeOf(ServerOffset)), cut.Find(".mc-day-head.mc-today .mc-date").GetAttribute("aria-label"));

        await AnswerAsync(cut, new BrowserZone(null, FarOffset));

        await cut.WaitForAssertionAsync(() => Assert.Equal(TextOf(TimeOf(FarOffset)), cut.Find(".mc-day-head.mc-today .mc-date").GetAttribute("aria-label")));
        var top = Double.Parse(cut.Find(".mc-now").GetAttribute("style")![5..^2], CultureInfo.InvariantCulture);
        var now = TimeOf(FarOffset);
        Assert.InRange(top, (now.TimeOfDay.TotalMinutes * 0.8) - 2, (now.TimeOfDay.TotalMinutes * 0.8) + 0.1);
        Assert.Equal(DateOnly.FromDateTime(DateTime.Today.AddDays(-2)), cut.Instance.Date);

        static string TextOf(DateTime time) => DateOnly.FromDateTime(time).ToString("D", CultureInfo.CurrentCulture);
    }

    [Fact]
    public async Task DimPastFollowsTheTimeOfTheBrowser()
    {
        var server = TimeOf(ServerOffset);
        var browser = TimeOf(FarOffset);
        var (first, last) = server < browser ? (server, browser) : (browser, server);
        var middle = first.AddTicks((last - first).Ticks / 2);
        CalendarItem[] items = [new() { Id = "a", Title = "a", Start = middle.AddMinutes(-30), End = middle }];
        var cut = Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, CalendarViewKind.Schedule)
            .Add(static p => p.Date, DateOnly.FromDateTime(first).AddDays(-1))
            .Add(static p => p.DimPast, true)
            .Add(static p => p.Items, items));
        Assert.Equal(server > middle, cut.FindAll(".mc-past").Count > 0);

        await AnswerAsync(cut, new BrowserZone(null, FarOffset));

        await cut.WaitForAssertionAsync(() => Assert.Equal(browser > middle, cut.FindAll(".mc-past").Count > 0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ADateThatIsNotGivenBecomesTheDayOfTheBrowser(bool east)
    {
        var offset = east ? 840 : -840;
        var view = Render<MusselCalendarView>(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Day));
        await AnswerAsync(view, new BrowserZone(null, offset));
        await view.WaitForAssertionAsync(() => Assert.Equal(DayOf(offset), view.Instance.Date));
        Assert.Equal(DayOf(offset).ToString("O", CultureInfo.InvariantCulture), view.Find(".mc-column").GetAttribute("data-date"));
        Assert.Single(view.FindAll(".mc-now"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheSmallMonthTakesTheDayOfTheBrowserUnlessADateIsGiven(bool given)
    {
        var date = new DateOnly(2020, 2, 3);
        var months = new List<DateOnly>();
        var month = Render<MusselMiniMonth>(parameters =>
        {
            parameters.Add(static p => p.MonthChanged, months.Add);
            if (given)
            {
                parameters.Add(static p => p.Date, date).Add(static p => p.Month, DayOf(FarOffset));
            }
        });
        var before = DayOf(ServerOffset);

        await AnswerAsync(month, new BrowserZone(null, FarOffset));

        await month.WaitForAssertionAsync(() => Assert.Contains(DayOf(FarOffset).ToString("O", CultureInfo.InvariantCulture), month.FindAll("[aria-current='date']").Select(static x => x.GetAttribute("data-date"))));
        Assert.Equal(given ? date : DayOf(FarOffset), month.Instance.Date);
        Assert.Equal(!given && (before.Month != DayOf(FarOffset).Month) ? 1 : 0, months.Count);
    }

    [Fact]
    public async Task TheSmallMonthKeepsTheMonthTheUserHasGoneTo()
    {
        var month = Render<MusselMiniMonth>();
        var title = month.Find(".mm-title").TextContent;
        for (var i = 0; i < 3; i++)
        {
            await month.Find("button[aria-label='Next month']").ClickAsync(new());
        }

        var later = month.Find(".mm-title").TextContent;
        Assert.NotEqual(title, later);

        await AnswerAsync(month, new BrowserZone(null, FarOffset));

        await month.WaitForAssertionAsync(() => Assert.Equal(DayOf(FarOffset), month.Instance.Date));
        Assert.Equal(later, month.Find(".mm-title").TextContent);
    }

    [Fact]
    public async Task AnAnswerAfterTheViewIsGoneChangesNothing()
    {
        runtime.Module.Hold = "ready";
        var months = new List<DateOnly>();
        var view = Render<MusselCalendarView>();
        var month = Render<MusselMiniMonth>(parameters => parameters.Add(static p => p.MonthChanged, months.Add));
        await AnswerAsync(view, new BrowserZone(null, FarOffset));
        await month.WaitForAssertionAsync(() => Assert.Equal(2, runtime.Module.Calls.Count(static x => x == "ready")));
        var (viewDate, monthDate) = (view.Instance.Date, month.Instance.Date);
        runtime.Module.Zone = new BrowserZone(null, DayOf(840) == viewDate ? -840 : 840);

        await view.InvokeAsync(() => view.Instance.DisposeAsync().AsTask());
        await month.InvokeAsync(() => month.Instance.DisposeAsync().AsTask());
        await view.InvokeAsync(runtime.Module.Resume.SetResult);

        Assert.Equal((viewDate, monthDate), (view.Instance.Date, month.Instance.Date));
        Assert.Empty(months);
        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public async Task AZoneWithTheOffsetOfTheServerDrawsNothingAgain()
    {
        var view = Render<MusselCalendarView>(static parameters => parameters.Add(static p => p.View, CalendarViewKind.Day));
        await AnswerAsync(view, new BrowserZone(null, ServerOffset));
        await view.WaitForAssertionAsync(() => Assert.Contains("ready", runtime.Module.Calls));
        Assert.Equal(1, view.RenderCount);

        var month = Render<MusselMiniMonth>();
        await month.WaitForAssertionAsync(() => Assert.Equal(2, runtime.Module.Calls.Count(static x => x == "ready")));
        Assert.Equal(1, month.RenderCount);
    }

    [Fact]
    public async Task AClockOfTheAppIsUsedInPlaceOfTheBrowserAlsoWhenItComesLater()
    {
        var clock = new ManualTimeProvider { Now = new DateTimeOffset(2026, 11, 12, 9, 0, 0, TimeSpan.Zero) };
        var view = Render<MusselCalendarView>(parameters => parameters.Add(static p => p.View, CalendarViewKind.Day).Add(static p => p.TimeProvider, clock));
        var month = Render<MusselMiniMonth>(parameters => parameters.Add(static p => p.TimeProvider, clock));
        await AnswerAsync(view, new BrowserZone(null, FarOffset));
        await month.WaitForAssertionAsync(() => Assert.Equal(2, runtime.Module.Calls.Count(static x => x == "ready")));
        Assert.Equal((1, 1), (view.RenderCount, month.RenderCount));
        Assert.Equal((new DateOnly(2026, 11, 12), new DateOnly(2026, 11, 12)), (view.Instance.Date, month.Instance.Date));
        Assert.Equal("top: 432px", view.Find(".mc-now").GetAttribute("style"));

        view.Render(static parameters => parameters.Add(static p => p.TimeProvider, null));
        month.Render(static parameters => parameters.Add(static p => p.TimeProvider, null));
        Assert.Equal((DayOf(FarOffset), DayOf(FarOffset)), (view.Instance.Date, month.Instance.Date));

        view.Render(parameters => parameters.Add(static p => p.TimeProvider, clock));
        month.Render(parameters => parameters.Add(static p => p.TimeProvider, clock));
        Assert.Equal("top: 432px", view.Find(".mc-now").GetAttribute("style"));
        Assert.Equal("2026-11-12", month.Find("[aria-current='date']").GetAttribute("data-date"));
    }

    private static DateTime TimeOf(int offset) => DateTime.UtcNow.AddMinutes(offset);

    private static DateOnly DayOf(int offset) => DateOnly.FromDateTime(TimeOf(offset));

    private async Task AnswerAsync<T>(IRenderedComponent<T> cut, BrowserZone zone)
        where T : Microsoft.AspNetCore.Components.IComponent
    {
        runtime.Module.Zone = zone;
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module)).ConfigureAwait(true);
    }
}
