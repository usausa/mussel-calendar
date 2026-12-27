namespace MusselCalendar.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class ResizeE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private SamplePage? opened;

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnItemResizedInTheTimeGridKeepsItsOtherEnd(bool top)
    {
        var sample = await OpenWeekAsync();
        var lunch = Event(sample, "ランチ");
        await lunch.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
        var (start, end) = await TimesOfAsync(lunch);
        var hour = await HourOfAsync(sample);
        var box = await BoxOfAsync(lunch);
        var from = (X: box.X + (box.Width / 2), Y: top ? box.Y + 3 : box.Y + box.Height - 3);

        await DragAsync(sample, from, (from.X, top ? from.Y - hour : from.Y + hour));

        await ExpectTimesAsync(lunch, top ? start.AddHours(-1) : start, top ? end : end.AddHours(1));
    }

    [Fact]
    public async Task TheEdgesOfItemsShowTheResizeCursorUnlessTheyAreCutOrReadOnly()
    {
        var sample = await OpenWeekAsync();
        var lunch = Event(sample, "ランチ");
        var night = Event(sample, "夜間作業");

        Assert.Equal(["ns-resize 6px", "ns-resize 6px"], await EdgesOfAsync(lunch));
        Assert.Equal(["ns-resize 4px", "ns-resize 4px"], await EdgesOfAsync(Event(sample, "朝会")));
        Assert.Equal(["ns-resize 6px", string.Empty], await EdgesOfAsync(night.First));
        Assert.Equal([string.Empty, "ns-resize 6px"], await EdgesOfAsync(night.Last));
        Assert.Equal(["ew-resize 6px", "ew-resize 6px"], await EdgesOfAsync(Bar(sample, "出張")));
        await sample.Page.GetByLabel("操作").SelectOptionAsync("1");
        await Expect(lunch).ToHaveAttributeAsync("data-read-only", "true");
        Assert.Equal([string.Empty, string.Empty], await EdgesOfAsync(lunch));
        Assert.Equal([string.Empty, string.Empty], await EdgesOfAsync(Bar(sample, "出張")));
        await sample.Page.GetByLabel("操作").SelectOptionAsync("0");
        await sample.ShowAsync("月");
        await Expect(sample.Calendar.Locator(".mc-month")).ToBeVisibleAsync();
        Assert.Equal(["ew-resize 6px", "ew-resize 6px"], await EdgesOfAsync(Bar(sample, "出張")));
        Assert.Equal([string.Empty, string.Empty], await EdgesOfAsync(Bar(sample, "ランチ")));
    }

    [Fact]
    public async Task TheSideOfAnItemCutAtMidnightMovesIt()
    {
        var sample = await OpenWeekAsync();
        var night = Event(sample, "夜間作業");
        await Expect(night).ToHaveCountAsync(2);
        await sample.Calendar.Locator(".mc-body").EvaluateAsync("body => { body.scrollTop = 0; }");
        var (start, end) = await TimesOfAsync(night.Last);
        var hour = await HourOfAsync(sample);
        var box = await BoxOfAsync(night.Last);
        var from = (X: box.X + (box.Width / 2), Y: box.Y + 3);

        await DragAsync(sample, from, (from.X, from.Y + hour));

        await ExpectTimesAsync(night.Last, start.AddHours(1), end.AddHours(1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ATouchTakesAWiderEdgeThanAMouse(bool touch)
    {
        var sample = await OpenWeekAsync(touch: touch);
        var lunch = Event(sample, "ランチ");
        await lunch.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
        var (start, end) = await TimesOfAsync(lunch);
        var hour = await HourOfAsync(sample);
        var box = await BoxOfAsync(lunch);
        var from = (X: box.X + (box.Width / 2), Y: box.Y + box.Height - 10);

        await DragAsync(sample, from, (from.X, from.Y + hour), touch);

        await ExpectTimesAsync(lunch, touch ? start : start.AddHours(1), end.AddHours(1));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task ABarResizedInTheAllDayLaneFollowsThePointerAlsoBelowIt(bool left, bool touch)
    {
        var sample = await OpenWeekAsync(touch: touch);
        var trip = Bar(sample, "出張");
        await Expect(trip).ToHaveAttributeAsync("data-days", "3");
        var first = await FirstOfAsync(trip);
        var box = await BoxOfAsync(trip);
        var inside = touch ? 10 : 3;
        var from = (X: left ? box.X + inside : box.X + box.Width - inside, Y: box.Y + (box.Height / 2));
        var column = await BoxOfAsync(Column(sample, first.AddDays(left ? -1 : 3)));

        await DragAsync(sample, from, (column.X + (column.Width / 2), from.Y + 150), touch);

        await Expect(trip).ToHaveAttributeAsync("data-days", "4");
        Assert.Equal(first.AddDays(left ? -1 : 0), await FirstOfAsync(trip));
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task AnEndOfABarInTheMonthGoesToAnotherWeek(string mode)
    {
        var sample = await OpenAsync(mode);
        var trip = Bar(sample, "出張");
        await Expect(trip).ToHaveCountAsync(1);
        var first = await FirstOfAsync(trip);
        var later = await Cell(sample, first.AddDays(6)).CountAsync() > 0;
        var box = await BoxOfAsync(trip);
        var cell = await BoxOfAsync(Cell(sample, first.AddDays(later ? 6 : -6)));

        await HoldAsync(sample, (later ? box.X + box.Width - 3 : box.X + 3, box.Y + (box.Height / 2)), (cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2)));
        await Expect(sample.Previews).ToHaveCountAsync(2);
        await sample.Page.Mouse.UpAsync();

        await Expect(trip).ToHaveCountAsync(2);
        await Expect(trip.First).ToHaveAttributeAsync("data-days", later ? "7" : "9");
        Assert.Equal(first.AddDays(later ? 0 : -6), await FirstOfAsync(trip.First));
        await Expect(trip.First).ToHaveClassAsync("mc-bar mc-continues-right");
        await Expect(trip.Last).ToHaveClassAsync("mc-bar mc-continues-left");
    }

    [Fact]
    public async Task AnEndOfATimedBarKeepsItsTimeAndStaysAfterTheStart()
    {
        var sample = await OpenWeekAsync();
        var training = Bar(sample, "研修");
        var (start, end) = await TimesOfAsync(training);
        var first = await FirstOfAsync(training);

        await PullAsync(training, first.AddDays(3));
        await ExpectTimesAsync(training, start, end.AddDays(2));
        await PullAsync(training, first.AddDays(-1));
        await ExpectTimesAsync(training, start, end);

        async Task PullAsync(ILocator bar, DateOnly day)
        {
            var box = await BoxOfAsync(bar).ConfigureAwait(true);
            var column = await BoxOfAsync(Column(sample, day)).ConfigureAwait(true);
            await DragAsync(sample, (box.X + box.Width - 3, box.Y + (box.Height / 2)), (column.X + (column.Width / 2), box.Y + (box.Height / 2))).ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData("週")]
    [InlineData("月")]
    public async Task AltShiftArrowsMoveTheEndOfABarByDays(string view)
    {
        var sample = await OpenAsync("server");
        await sample.ShowAsync(view);
        await Expect(sample.Calendar.Locator(view == "週" ? ".mc-timegrid" : ".mc-month")).ToBeVisibleAsync();
        var trip = Bar(sample, "出張").First;
        var first = await FirstOfAsync(trip);
        await sample.CountCallsAsync("OnExtendDaysAsync");

        foreach (var (key, days) in new[] { ("Alt+Shift+ArrowDown", "4"), ("Alt+Shift+ArrowUp", "3"), ("Alt+Shift+ArrowUp", "2"), ("Alt+Shift+ArrowUp", "1"), ("Alt+Shift+ArrowUp", "1"), ("Alt+ArrowDown", "1"), ("Alt+Shift+ArrowDown", "2") })
        {
            await trip.PressAsync(key);
            await sample.Page.WaitForFunctionAsync("() => window.answered === window.sent.length");
            await Expect(trip).ToHaveAttributeAsync("data-days", days);
            await Expect(trip).ToBeFocusedAsync();
        }

        Assert.Equal(first, await FirstOfAsync(trip));
    }

    [Fact]
    public async Task ABarOfACalendarSideBySideIsResizedFromItsLastDay()
    {
        var sample = await OpenWeekAsync();
        await sample.Page.GetByLabel("カレンダーの並べ方").SelectOptionAsync("1");
        await Expect(sample.Calendar.Locator(".mc-resource-head").First).ToBeVisibleAsync();
        var trip = Bar(sample, "出張");
        await Expect(trip).ToHaveCountAsync(3);
        var first = await FirstOfAsync(trip.First);

        Assert.Equal(["ew-resize 6px", string.Empty], await EdgesOfAsync(trip.First));
        Assert.Equal([string.Empty, string.Empty], await EdgesOfAsync(trip.Nth(1)));
        Assert.Equal([string.Empty, "ew-resize 6px"], await EdgesOfAsync(trip.Last));
        var box = await BoxOfAsync(trip.Last);
        var column = await BoxOfAsync(sample.Calendar.Locator($".mc-column[data-date='{first.AddDays(3):yyyy-MM-dd}'][data-resource='個人']"));
        await DragAsync(sample, (box.X + box.Width - 3, box.Y + (box.Height / 2)), (column.X + (column.Width / 2), box.Y + (box.Height / 2)));

        await Expect(trip).ToHaveCountAsync(4);
        await Expect(sample.Calendar.Locator(".mc-allday .mc-bar[data-resource='仕事']", new() { HasText = "出張" })).ToHaveCountAsync(4);
    }

    [Fact]
    public async Task AnEndHeldWhileTheWeekChangesGoesToADayOfTheNewWeek()
    {
        var sample = await OpenWeekAsync();
        var trip = Bar(sample, "出張");
        var first = await FirstOfAsync(trip);
        var box = await BoxOfAsync(trip);
        var y = box.Y + (box.Height / 2);

        await HoldAsync(sample, (box.X + box.Width - 3, y), (box.X + box.Width - 20, y));
        await Expect(sample.Previews).ToHaveCountAsync(1);
        await sample.Page.GetByLabel("次へ").EvaluateAsync("button => button.click()");
        await Expect(Column(sample, first.AddDays(7))).ToBeVisibleAsync();
        await sample.Page.Mouse.UpAsync();

        await Expect(trip).ToHaveAttributeAsync("data-days", "10");
        await Expect(trip).ToHaveClassAsync("mc-bar mc-continues-left");
        Assert.Equal(first, await FirstOfAsync(trip));
    }

    private static ILocator Event(SamplePage sample, string title) => sample.Calendar.Locator(".mc-event", new() { HasText = title });

    private static ILocator Bar(SamplePage sample, string title) => sample.Calendar.Locator(".mc-bar", new() { HasText = title });

    private static ILocator Column(SamplePage sample, DateOnly day) => sample.Calendar.Locator($".mc-column[data-date='{day:yyyy-MM-dd}']");

    private static ILocator Cell(SamplePage sample, DateOnly day) => sample.Calendar.Locator($".mc-month-cell[data-date='{day:yyyy-MM-dd}']");

    private static async Task<LocatorBoundingBoxResult> BoxOfAsync(ILocator target) =>
        await target.BoundingBoxAsync().ConfigureAwait(true) ?? throw new InvalidOperationException("The target is not shown.");

    private static Task<float> HourOfAsync(SamplePage sample) =>
        sample.Calendar.Locator(".mc-column").First.EvaluateAsync<float>("column => column.getBoundingClientRect().height / 24");

    private static async Task<DateOnly> FirstOfAsync(ILocator bar) =>
        DateOnly.ParseExact(await bar.GetAttributeAsync("data-first").ConfigureAwait(true) ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static async Task<(DateTime Start, DateTime End)> TimesOfAsync(ILocator item)
    {
        var start = await item.GetAttributeAsync("data-start").ConfigureAwait(true) ?? string.Empty;
        var end = await item.GetAttributeAsync("data-end").ConfigureAwait(true) ?? string.Empty;
        return (DateTime.ParseExact(start, "s", CultureInfo.InvariantCulture), DateTime.ParseExact(end, "s", CultureInfo.InvariantCulture));
    }

    private static async Task ExpectTimesAsync(ILocator item, DateTime start, DateTime end)
    {
        await Expect(item).ToHaveAttributeAsync("data-start", start.ToString("s", CultureInfo.InvariantCulture)).ConfigureAwait(true);
        await Expect(item).ToHaveAttributeAsync("data-end", end.ToString("s", CultureInfo.InvariantCulture)).ConfigureAwait(true);
    }

    private static async Task<string[]> EdgesOfAsync(ILocator item)
    {
        await item.HoverAsync().ConfigureAwait(true);
        return await item.EvaluateAsync<string[]>(
            """
            item => ['::before', '::after'].map((edge) => {
                const style = getComputedStyle(item, edge);
                return style.content === 'none' ? '' : `${style.cursor} ${Math.round(parseFloat(style.cursor === 'ns-resize' ? style.height : style.width))}px`;
            })
            """).ConfigureAwait(true);
    }

    private static async Task HoldAsync(SamplePage sample, (float X, float Y) from, (float X, float Y) to)
    {
        await sample.Page.Mouse.MoveAsync(from.X, from.Y).ConfigureAwait(true);
        await sample.Page.Mouse.DownAsync().ConfigureAwait(true);
        await sample.Page.Mouse.MoveAsync(to.X, to.Y, new() { Steps = 5 }).ConfigureAwait(true);
    }

    private static async Task DragAsync(SamplePage sample, (float X, float Y) from, (float X, float Y) to, bool touch = false)
    {
        if (!touch)
        {
            await HoldAsync(sample, from, to).ConfigureAwait(true);
            await sample.Page.Mouse.UpAsync().ConfigureAwait(true);
            return;
        }

        var finger = await sample.Page.Context.NewCDPSessionAsync(sample.Page).ConfigureAwait(true);
        await SamplePage.TouchAsync(finger, "touchStart", from).ConfigureAwait(true);
        await Expect(sample.Previews).ToHaveCountAsync(1).ConfigureAwait(true);
        await SamplePage.TouchAsync(finger, "touchMove", to).ConfigureAwait(true);
        await SamplePage.TouchAsync(finger, "touchEnd").ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenWeekAsync(string mode = "server", bool touch = false)
    {
        var sample = await OpenAsync(mode, touch).ConfigureAwait(true);
        await sample.ShowAsync("週").ConfigureAwait(true);
        await Expect(sample.Calendar.Locator(".mc-event").First).ToBeVisibleAsync().ConfigureAwait(true);
        return sample;
    }

    private async Task<SamplePage> OpenAsync(string mode, bool touch = false) =>
        opened = await app.OpenAsync(string.Empty, mode, touch).ConfigureAwait(true);
}
