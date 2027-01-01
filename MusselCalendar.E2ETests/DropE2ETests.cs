namespace MusselCalendar.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class DropE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const int HourHeight = 48;

    private SamplePage? opened;

    private ICDPSession? session;

    public static TheoryData<string> Modes => ["server", "wasm"];

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ATaskDroppedOnTheTimeGridBecomesAnItemOfItsLengthAndLeavesTheList(string mode)
    {
        var sample = await OpenAsync(mode);
        await sample.ShowAsync("週");
        var column = sample.Calendar.Locator(".mc-column").Nth(3);
        await Expect(column).ToBeVisibleAsync();
        var date = await column.GetAttributeAsync("data-date");
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");

        await sample.DropAsync(sample.Source("議事録の整理"), box.X + (box.Width / 2), box.Y + (10 * HourHeight) + 10);
        Assert.Equal(0, await sample.Ghost.CountAsync());

        var item = sample.Calendar.Locator(".mc-event", new() { HasText = "議事録の整理" });
        await Expect(item).ToHaveAttributeAsync("data-start", $"{date}T10:00:00");
        await Expect(item).ToHaveAttributeAsync("data-end", $"{date}T11:00:00");
        await Expect(sample.Source("議事録の整理")).ToHaveCountAsync(0);
        await Expect(sample.Previews).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ATwoDayTaskDroppedOnAMonthCellBecomesATwoDayItem(string mode)
    {
        var sample = await OpenAsync(mode);
        var cell = sample.Calendar.Locator(".mc-month-cell").Nth(17);
        var date = await cell.GetAttributeAsync("data-date");
        var box = await cell.BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");

        await sample.DropAsync(sample.Source("出張の準備"), box.X + (box.Width / 2), box.Y + (box.Height / 2));

        var item = sample.Item("出張の準備").First;
        await Expect(item).ToHaveAttributeAsync("data-first", date ?? string.Empty);
        await Expect(item).ToHaveAttributeAsync("data-days", "2");
        await Expect(sample.Source("出張の準備")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ATaskGoesToTheCalendarOfItsColumnButNotToAReadOnlyOne()
    {
        var sample = await OpenAsync("server");
        await sample.Page.GetByLabel("カレンダーの並べ方").SelectOptionAsync("1");
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-column [data-id]", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        var date = await lunch.EvaluateAsync<string>("element => element.closest('.mc-column').dataset.date");
        await sample.CountCallsAsync("OnDropAsync");

        var cell = await sample.Calendar.Locator($".mc-allday-cell[data-date='{date}'][data-resource='個人']").BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        await sample.DropAsync(sample.Source("メールの返信"), cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2));
        await sample.Page.WaitForFunctionAsync("() => window.answered === 1");
        var holiday = await sample.Calendar.Locator($".mc-column[data-date='{date}'][data-resource='祝日']").BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        await sample.DropAsync(sample.Source("資料の作成"), holiday.X + (holiday.Width / 2), holiday.Y + (11 * HourHeight));
        await sample.Page.WaitForFunctionAsync("() => window.answered === 2");

        var mail = sample.Item("メールの返信");
        await Expect(mail).ToHaveAttributeAsync("data-resource", "個人");
        await Expect(mail).ToHaveAttributeAsync("data-first", date);
        await Expect(mail).ToHaveAttributeAsync("data-days", "1");
        Assert.Equal(["祝日"], await sample.Page.EvaluateAsync<string[]>("() => window.sent.slice(1).map((args) => args[8])"));
        await Expect(sample.Item("資料の作成")).ToHaveCountAsync(0);
        await Expect(sample.Source("資料の作成")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ATaskGoesToTheFirstShownCalendarThatIsNotReadOnlyAndStaysInTheListWithoutOne()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        var cell = await sample.Calendar.Locator(".mc-month-cell").Nth(17).BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        var (x, y) = (cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2));

        await page.GetByRole(AriaRole.Checkbox, new() { Name = "仕事", Exact = true }).UncheckAsync();
        await sample.DropAsync(sample.Source("議事録の整理"), x, y);

        var minutes = sample.Item("議事録の整理");
        await Expect(minutes).ToHaveCountAsync(1);
        await Expect(minutes).ToHaveAttributeAsync("style", new Regex("--mc-color: #56A64B;"));
        await Expect(sample.Source("議事録の整理")).ToHaveCountAsync(0);
        await Expect(sample.Source("資料の作成")).ToHaveAttributeAsync("data-mussel-color", "#56A64B");

        await page.GetByRole(AriaRole.Checkbox, new() { Name = "個人", Exact = true }).UncheckAsync();
        await sample.CountCallsAsync("OnDropAsync");
        await sample.DropAsync(sample.Source("資料の作成"), x, y);
        await page.WaitForFunctionAsync("() => window.answered === 1");

        await page.GetByRole(AriaRole.Checkbox, new() { Name = "個人", Exact = true }).CheckAsync();
        await Expect(minutes).ToHaveCountAsync(1);
        await Expect(sample.Item("資料の作成")).ToHaveCountAsync(0);
        await Expect(sample.Source("資料の作成")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task AReadOnlyViewAndTheYearDoNotTakeATask()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        var source = sample.Source("資料の作成");
        var cell = await sample.Calendar.Locator(".mc-month-cell").Nth(17).BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        var (x, y) = (cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2));

        await page.GetByLabel("操作").SelectOptionAsync("1");
        await Expect(sample.Calendar).ToHaveAttributeAsync("data-read-only", "true");
        await sample.LiftAsync(source, x, y);
        Assert.Equal(0, await sample.Previews.CountAsync());
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        await sample.ShowAsync("年");
        await Expect(sample.Calendar.Locator(".mc-year")).ToBeVisibleAsync();
        await sample.LiftAsync(source, x, y);
        Assert.Equal(0, await sample.Previews.CountAsync());
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        await page.GetByLabel("操作").SelectOptionAsync("0");
        await sample.ShowAsync("月");
        await Expect(sample.Calendar.Locator(".mc-month")).ToBeVisibleAsync();
        await sample.LiftAsync(source, x, y);
        await Expect(sample.Previews.First).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(sample.Previews).ToHaveCountAsync(0);
        await page.Mouse.UpAsync();
        await Expect(source).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ThePreviewOfADropStaysUntilItsAnswer()
    {
        var sample = await OpenAsync("server");
        var cell = await sample.Calendar.Locator(".mc-month-cell").Nth(17).BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        await sample.HoldCallsAsync("OnDropAsync");

        await sample.DropAsync(sample.Source("資料の作成"), cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2));
        await sample.Page.WaitForFunctionAsync("() => window.held.length === 1");
        await sample.Page.WaitForTimeoutAsync(300);

        Assert.Equal(1, await sample.Previews.CountAsync());
        var preview = await sample.Previews.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        Assert.InRange(preview.X, cell.X - 1, cell.X + 1);
        Assert.InRange(preview.Y, cell.Y - 1, cell.Y + 1);
        await Expect(sample.Source("資料の作成")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ThePreviewOfADropOnTheTimeGridStaysOverTheNextMinuteAndTheViewTakesNoOtherTask()
    {
        var sample = await OpenAsync("wasm", clock: true);
        var page = sample.Page;
        await sample.ShowAsync("週");
        var today = sample.Calendar.Locator(".mc-column:has(.mc-now)");
        await Expect(today).ToBeVisibleAsync();
        var box = await today.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var other = await sample.Calendar.Locator(".mc-column:not(:has(.mc-now))").First.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        await sample.HoldCallsAsync("OnDropAsync");
        var minute = await sample.PauseBeforeTheNextMinuteAsync();

        await sample.DropAsync(sample.Source("資料の作成"), box.X + (box.Width / 2), box.Y + (10 * HourHeight) + 10);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.held.length"));
        var preview = await sample.Previews.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        await sample.PassTheMinuteAsync(minute);

        await AssertThePreviewStaysAsync(sample, preview);
        await sample.LiftAsync(sample.Source("メールの返信"), other.X + (other.Width / 2), other.Y + (10 * HourHeight) + 10);
        await AssertThePreviewStaysAsync(sample, preview);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        await Expect(sample.Source("資料の作成")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ThePreviewOfADropOnTheTimeGridStaysWhenADateWithAColorBecomesToday()
    {
        var sample = await OpenAsync("wasm", clock: true);
        var page = sample.Page;
        var today = DateTimeOffset.FromUnixTimeMilliseconds(await page.EvaluateAsync<long>("() => Math.floor(Date.now())")).LocalDateTime.Date;
        var holiday = today.AddDays(8 - (int)today.DayOfWeek);
        await sample.ShowAsync("週");
        await page.GetByRole(AriaRole.Button, new() { Name = "次へ" }).ClickAsync();
        var column = sample.Calendar.Locator($".mc-column[data-date=\"{holiday.AddDays(1):yyyy-MM-dd}\"]");
        await Expect(column).ToBeVisibleAsync();
        var date = sample.Calendar.Locator(".mc-day-head .mc-date").Nth(1);
        await Expect(date).ToHaveAttributeAsync("style", "color: #d93025");
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        await sample.HoldCallsAsync("OnDropAsync");
        await page.Clock.PauseAtAsync(holiday.AddSeconds(-58).ToUniversalTime());
        await page.Clock.RunForAsync(54_000);
        await Expect(sample.Calendar.Locator($".mc-column[data-date=\"{holiday.AddDays(-1):yyyy-MM-dd}\"] .mc-now")).ToHaveCountAsync(1);

        await sample.DropAsync(sample.Source("資料の作成"), box.X + (box.Width / 2), box.Y + (10 * HourHeight) + 10);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.held.length"));
        var preview = await sample.Previews.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        await page.Clock.RunForAsync(10_000);

        await Expect(date).ToHaveAttributeAsync("aria-current", "date");
        await Expect(date).Not.ToHaveAttributeAsync("style", new Regex("."));
        await AssertThePreviewStaysAsync(sample, preview);
    }

    [Fact]
    public async Task ThePreviewOfATaskFollowsTheTimeGridScrolledUnderAStillPointer()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var column = sample.Calendar.Locator(".mc-column").Nth(3);
        await Expect(column).ToBeVisibleAsync();
        var date = await column.GetAttributeAsync("data-date");
        await sample.Calendar.Locator(".mc-body").EvaluateAsync("(body, top) => { body.scrollTop = top; }", 6 * HourHeight);
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");

        await sample.LiftAsync(sample.Source("議事録の整理"), box.X + (box.Width / 2), box.Y + (10 * HourHeight) + 8);
        await Expect(sample.Previews).ToHaveCountAsync(1);
        await page.Mouse.WheelAsync(0, 40);
        await page.WaitForFunctionAsync(
            "top => Math.abs(document.querySelector('.mc-preview').getBoundingClientRect().top - document.querySelector('.mussel-calendar .mc-column').getBoundingClientRect().top - top) < 1",
            11 * HourHeight,
            new() { Timeout = 5_000 });
        await page.Mouse.UpAsync();

        await Expect(sample.Calendar.Locator(".mc-event", new() { HasText = "議事録の整理" })).ToHaveAttributeAsync("data-start", $"{date}T11:00:00");
        Assert.Empty(await sample.ErrorsOnScrollAsync());
    }

    [Fact]
    public async Task OnTheTimeGridThePreviewLooksLikeTheItemItBecomesAndOnDaysItIsARange()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var column = sample.Calendar.Locator(".mc-column").Nth(3);
        await Expect(column).ToBeVisibleAsync();
        var date = await column.GetAttributeAsync("data-date");
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var cell = await sample.Calendar.Locator($".mc-allday-cell[data-date='{date}']").BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");

        var (x, y) = (box.X + (box.Width / 2), box.Y + (10 * HourHeight) + 10);

        await sample.LiftAsync(sample.Source("議事録の整理"), x, y);
        await Expect(sample.Previews).ToHaveCountAsync(1);
        await Expect(sample.Previews).ToHaveClassAsync(new Regex(@"\bmc-preview-item\b"));
        await Expect(sample.Previews).Not.ToHaveClassAsync(new Regex(@"\bmc-preview-range\b"));
        await Expect(sample.Previews).ToHaveTextAsync("議事録の整理");
        var preview = await sample.Previews.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        Assert.InRange(preview.Y, box.Y + (10 * HourHeight) - 1, box.Y + (10 * HourHeight) + 1);
        Assert.InRange(preview.Height, HourHeight - 1, HourHeight + 1);
        var look = await sample.Previews.EvaluateAsync<string[]>("(element) => { const style = getComputedStyle(element); return [style.backgroundColor, style.color]; }");

        await page.Mouse.MoveAsync(cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2));
        await Expect(sample.Previews).ToHaveClassAsync(new Regex(@"\bmc-preview-range\b"));
        await Expect(sample.Previews).ToHaveTextAsync(string.Empty);
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.UpAsync();

        var item = sample.Calendar.Locator(".mc-event", new() { HasText = "議事録の整理" });
        await Expect(item).ToHaveAttributeAsync("data-start", $"{date}T10:00:00");
        Assert.Equal(look, await item.EvaluateAsync<string[]>("(element) => { const style = getComputedStyle(element); return [style.backgroundColor, style.color]; }"));
        Assert.Equal("rgb(50, 116, 217)", look[0]);
    }

    [Theory]
    [InlineData("議事録の整理")]
    [InlineData("誕生日")]
    public async Task WhatIsPlacedBelowTheTimeGridGoesToTheLastSlotOfThePointedDay(string title)
    {
        var sample = await OpenAsync("server");
        await sample.ShowAsync("週");
        var column = sample.Calendar.Locator(".mc-column").Nth(3);
        await Expect(column).ToBeVisibleAsync();
        var date = await column.GetAttributeAsync("data-date");
        await sample.Calendar.EvaluateAsync("root => { root.dataset.hourHeight = '10'; root.style.setProperty('--mussel-calendar-hour-height', '10px'); }");
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var body = await sample.Calendar.Locator(".mc-body").BoundingBoxAsync() ?? throw new InvalidOperationException("The time grid is not shown.");
        Assert.True(box.Y + 240 < body.Y + body.Height - 10);

        await sample.DropAsync(title == "誕生日" ? sample.Item(title) : sample.Source(title), box.X + (box.Width / 2), body.Y + body.Height - 5);

        var item = sample.Calendar.Locator(".mc-event", new() { HasText = title }).First;
        await Expect(item).ToHaveAttributeAsync("data-start", $"{date}T23:45:00");
    }

    [Fact]
    public async Task ATwoDayTaskOnTheTimeGridIsClippedAtTheEndOfTheDayAndLandsInTheAllDayLane()
    {
        var sample = await OpenAsync("server");
        await sample.ShowAsync("週");
        var column = sample.Calendar.Locator(".mc-column").Nth(3);
        await Expect(column).ToBeVisibleAsync();
        var date = await column.GetAttributeAsync("data-date") ?? throw new InvalidOperationException("The column has no date.");
        await sample.Calendar.Locator(".mc-body").EvaluateAsync("(body) => { body.scrollTop = body.scrollHeight; }");
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");

        await sample.LiftAsync(sample.Source("出張の準備"), box.X + (box.Width / 2), box.Y + (22 * HourHeight) + 6);
        var preview = await sample.Previews.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        Assert.InRange(preview.Height, (2 * HourHeight) - 1, (2 * HourHeight) + 1);
        await sample.Page.Mouse.UpAsync();

        var item = sample.Calendar.Locator(".mc-allday [data-id]", new() { HasText = "出張の準備" });
        await Expect(item).ToHaveAttributeAsync("data-start", $"{date}T22:00:00");
        await Expect(item).ToHaveAttributeAsync("data-end", $"{DateOnly.Parse(date, CultureInfo.InvariantCulture).AddDays(2):yyyy-MM-dd}T22:00:00");
    }

    [Fact]
    public async Task TheGhostFollowsThePointerOutsideTheViewsHidesWhereATaskGoesAndFliesBackOnEscape()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var column = sample.Calendar.Locator(".mc-column").Nth(3);
        await Expect(column).ToBeVisibleAsync();
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var head = await sample.Calendar.Locator(".mc-weekday").Nth(3).BoundingBoxAsync() ?? throw new InvalidOperationException("The head is not shown.");
        var heading = await page.Locator(".app-tasks .app-heading").BoundingBoxAsync() ?? throw new InvalidOperationException("The heading is not shown.");
        var source = sample.Source("資料の作成");
        var from = await source.BoundingBoxAsync() ?? throw new InvalidOperationException("The source is not shown.");
        var (x, y) = (heading.X + (heading.Width / 2), heading.Y + (heading.Height / 2));
        await RecordFlightsAsync(page);

        await sample.LiftAsync(source, x, y);
        await Expect(sample.Ghost).ToBeVisibleAsync();
        await Expect(sample.Ghost).ToHaveTextAsync("資料の作成");
        await Expect(sample.Ghost).ToHaveCSSAsync("opacity", "0.8");
        await Expect(sample.Ghost).ToHaveCSSAsync("background-color", "rgb(50, 116, 217)");
        var ghost = await sample.Ghost.BoundingBoxAsync() ?? throw new InvalidOperationException("The ghost is not shown.");
        Assert.InRange(ghost.X + (ghost.Width / 2), x - 1, x + 1);
        Assert.InRange(ghost.Y + (ghost.Height / 2), y - 1, y + 1);

        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + (10 * HourHeight) + 10, new() { Steps = 4 });
        Assert.False(await sample.Ghost.IsVisibleAsync());
        Assert.Equal(1, await sample.Previews.CountAsync());

        await page.Mouse.MoveAsync(head.X + (head.Width / 2), head.Y + (head.Height / 2), new() { Steps = 4 });
        Assert.True(await sample.Ghost.IsVisibleAsync());
        Assert.Equal(0, await sample.Previews.CountAsync());

        await page.Keyboard.PressAsync("Escape");
        var flight = await page.EvaluateAsync<double[]>("() => window.flights.map((flight) => [...flight.keyframes[1].translate.split(' ').map(parseFloat), flight.options.duration]).flat()");
        Assert.Equal(3, flight.Length);
        Assert.InRange(flight[0], from.X + (from.Width / 2) - (head.X + (head.Width / 2)) - 1, from.X + (from.Width / 2) - (head.X + (head.Width / 2)) + 1);
        Assert.InRange(flight[1], from.Y + (from.Height / 2) - (head.Y + (head.Height / 2)) - 1, from.Y + (from.Height / 2) - (head.Y + (head.Height / 2)) + 1);
        Assert.Equal(200, flight[2]);
        Assert.True(await sample.Ghost.IsVisibleAsync());

        await page.EvaluateAsync("() => window.flights[0].animation.finish()");
        await Expect(sample.Ghost).ToHaveCountAsync(0);
        await page.Mouse.UpAsync();
        await Expect(source).ToHaveCountAsync(1);
    }

    [Theory]
    [InlineData("back")]
    [InlineData("reduced")]
    [InlineData("hidden")]
    public async Task AGhostLeftOutsideTheViewsFliesBackUnlessMotionIsReducedOrItsSourceIsNotShown(string kind)
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        var heading = await page.Locator(".app-tasks .app-heading").BoundingBoxAsync() ?? throw new InvalidOperationException("The heading is not shown.");
        var source = sample.Source("資料の作成");
        await RecordFlightsAsync(page);
        if (kind == "reduced")
        {
            await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        }

        await sample.LiftAsync(source, heading.X + (heading.Width / 2), heading.Y + (heading.Height / 2));
        await Expect(sample.Ghost).ToBeVisibleAsync();
        if (kind == "hidden")
        {
            await source.EvaluateAsync("(element) => { element.style.display = 'none'; }");
        }

        await page.Mouse.UpAsync();

        Assert.Equal(kind == "back" ? 1 : 0, await sample.Ghost.CountAsync());
        Assert.Equal(kind == "back" ? 1 : 0, await page.EvaluateAsync<int>("() => window.flights.length"));
        Assert.Equal(0, await sample.Previews.CountAsync());
        await Expect(source).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task AMoveWithoutTheButtonCancelsADragAndTheNextReleasePlacesNothing()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        var source = sample.Source("資料の作成");
        var cell = await sample.Calendar.Locator(".mc-month-cell").Nth(17).BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        var other = await sample.Calendar.Locator(".mc-month-cell").Nth(19).BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        var (x, y) = (other.X + (other.Width / 2), other.Y + (other.Height / 2));
        await sample.CountCallsAsync("OnDropAsync");
        await page.EvaluateAsync("() => window.addEventListener('pointerdown', (e) => { window.pointer = e.pointerId; }, { capture: true, once: true })");

        await sample.LiftAsync(source, cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2));
        await Expect(sample.Previews).ToHaveCountAsync(1);
        await page.EvaluateAsync("([x, y]) => window.dispatchEvent(new PointerEvent('pointermove', { pointerId: window.pointer, pointerType: 'mouse', buttons: 0, clientX: x, clientY: y }))", new double[] { x, y });
        await Expect(sample.Previews).ToHaveCountAsync(0);

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.UpAsync();
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.sent.length"));
        await Expect(source).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ABlurCancelsADragFromASourceTheGhostFliesBackAndTheReleasePlacesNothing()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        var source = sample.Source("資料の作成");
        var cell = await sample.Calendar.Locator(".mc-month-cell").Nth(17).BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        var (x, y) = (cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2));
        await sample.CountCallsAsync("OnDropAsync");
        await RecordFlightsAsync(page);

        await sample.LiftAsync(source, x, y);
        await Expect(sample.Previews).ToHaveCountAsync(1);
        await page.EvaluateAsync("() => window.dispatchEvent(new FocusEvent('blur'))");
        await Expect(sample.Previews).ToHaveCountAsync(0);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.flights.length"));

        await page.Mouse.MoveAsync(x + 20, y, new() { Steps = 4 });
        await Expect(sample.Previews).ToHaveCountAsync(0);
        await page.Mouse.UpAsync();
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.sent.length"));
        await Expect(source).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ASourceWithoutATitleHasNoGhostAndARangeOnTheTimeGrid()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var column = sample.Calendar.Locator(".mc-column").Nth(3);
        await Expect(column).ToBeVisibleAsync();
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var heading = await page.Locator(".app-tasks .app-heading").BoundingBoxAsync() ?? throw new InvalidOperationException("The heading is not shown.");
        var source = sample.Source("議事録の整理");

        // No sample has a source without a title, so the title C# writes is removed in the browser
        await source.EvaluateAsync("(element) => element.removeAttribute('data-mussel-title')");
        await sample.LiftAsync(source, heading.X + (heading.Width / 2), heading.Y + (heading.Height / 2));
        Assert.Equal(0, await sample.Ghost.CountAsync());

        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + (10 * HourHeight) + 10, new() { Steps = 4 });
        await Expect(sample.Previews).ToHaveCountAsync(1);
        await Expect(sample.Previews).ToHaveClassAsync(new Regex(@"\bmc-preview-range\b"));
        await Expect(sample.Previews).Not.ToHaveClassAsync(new Regex(@"\bmc-preview-item\b"));
        await Expect(sample.Previews).ToHaveTextAsync(string.Empty);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        Assert.Equal(0, await sample.Ghost.CountAsync());
    }

    [Fact]
    public async Task ASourceWithoutDurationHasAPreviewOfAnHourWhereDefaultMinutesIsNegative()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var column = sample.Calendar.Locator(".mc-column").Nth(3);
        await Expect(column).ToBeVisibleAsync();
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var source = sample.Source("資料の作成");
        await source.EvaluateAsync("(element) => element.removeAttribute('data-mussel-duration')");
        await sample.Calendar.EvaluateAsync("(root) => { root.dataset.defaultMinutes = '-30'; }");

        await sample.LiftAsync(source, box.X + (box.Width / 2), box.Y + (10 * HourHeight) + 10);

        await Expect(sample.Previews).ToHaveCountAsync(1);
        var preview = await sample.Previews.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        Assert.InRange(preview.Y, box.Y + (10 * HourHeight) - 1, box.Y + (10 * HourHeight) + 1);
        Assert.InRange(preview.Height, HourHeight - 1, HourHeight + 1);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
    }

    [Fact]
    public async Task ATouchLiftsATaskOnlyAfterALongPress()
    {
        var sample = await OpenTouchAsync();
        var source = sample.Source("資料の作成");
        var box = await source.BoundingBoxAsync() ?? throw new InvalidOperationException("The source is not shown.");
        var cell = sample.Calendar.Locator(".mc-month-cell").Nth(17);
        var date = await cell.GetAttributeAsync("data-date") ?? throw new InvalidOperationException("The cell has no date.");
        var target = await cell.BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        var from = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
        var to = (target.X + (target.Width / 2), target.Y + (target.Height / 2));
        await RecordFlightsAsync(sample.Page);

        await Task.WhenAll(TouchAsync("touchStart", from), TouchAsync("touchMove", (from.Item1, from.Item2 + 40)));
        await sample.Page.WaitForTimeoutAsync(600);
        Assert.False(await source.EvaluateAsync<bool>("(element) => element.hasAttribute('data-armed')"));
        Assert.Equal(0, await sample.Ghost.CountAsync());
        Assert.Equal(0, await sample.Previews.CountAsync());
        await TouchAsync("touchEnd");

        Assert.Equal("none", await source.EvaluateAsync<string>("(element) => getComputedStyle(element).boxShadow"));
        await TouchAsync("touchStart", from);
        await Expect(source).ToHaveAttributeAsync("data-armed", string.Empty);
        Assert.EndsWith("inset", await source.EvaluateAsync<string>("(element) => getComputedStyle(element).boxShadow"), StringComparison.Ordinal);
        await SlideAsync(from, to);
        await Expect(sample.Previews).ToHaveCountAsync(1);
        await TouchAsync("touchEnd");

        await Expect(sample.Item("資料の作成")).ToHaveAttributeAsync("data-first", date);
        await Expect(source).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task AFingerMovedWhileThePageIsFrozenDoesNotLiftATask()
    {
        var sample = await OpenAsync("server", true);
        var source = sample.Source("資料の作成");
        await Expect(source).ToBeVisibleAsync();

        var armed = await source.EvaluateAsync<bool>(
            """
            async (element) => {
                const box = element.getBoundingClientRect();
                const send = (type, dy) => element.dispatchEvent(new PointerEvent(type, { clientX: box.left + (box.width / 2), clientY: box.top + (box.height / 2) + dy, pointerId: 7, pointerType: 'touch', isPrimary: true, button: 0, buttons: 1, bubbles: true, cancelable: true }));
                const wait = (time) => new Promise((resolve) => setTimeout(resolve, time));
                send('pointerdown', 0);
                const end = performance.now() + 500;
                while (performance.now() < end);
                await wait(20);
                send('pointermove', 40);
                await wait(200);
                const armed = element.hasAttribute('data-armed');
                send('pointercancel', 40);
                return armed;
            }
            """);

        Assert.False(armed);
    }

    [Fact]
    public async Task ASecondFingerCancelsATouchDragAndTheGhostFliesBack()
    {
        var sample = await OpenTouchAsync();
        var page = sample.Page;
        var source = sample.Source("資料の作成");
        var box = await source.BoundingBoxAsync() ?? throw new InvalidOperationException("The source is not shown.");
        var heading = await page.Locator(".app-tasks .app-heading").BoundingBoxAsync() ?? throw new InvalidOperationException("The heading is not shown.");
        var from = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
        var outside = (heading.X + (heading.Width / 2), heading.Y + (heading.Height / 2));
        await RecordFlightsAsync(page);

        await TouchAsync("touchStart", from);
        await Expect(source).ToHaveAttributeAsync("data-armed", string.Empty);
        await SlideAsync(from, outside);
        await Expect(sample.Ghost).ToBeVisibleAsync();
        await TouchAsync("touchStart", outside, (outside.Item1, 860));

        await page.WaitForFunctionAsync("() => window.flights.length === 1");
        Assert.False(await source.EvaluateAsync<bool>("(element) => element.hasAttribute('data-armed')"));
        Assert.Equal(0, await sample.Previews.CountAsync());
        await TouchAsync("touchEnd");
        await Expect(source).ToHaveCountAsync(1);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.flights.length"));
    }

    [Fact]
    public async Task ATouchOnATaskBlocksTheContextMenuFromItsStartUntilItEnds()
    {
        var sample = await OpenAsync("server");
        var source = sample.Source("資料の作成");
        await Expect(source).ToBeVisibleAsync();

        var blocked = await source.EvaluateAsync<bool[]>(
            """
            (element) => {
                const box = element.getBoundingClientRect();
                const at = { clientX: box.left + (box.width / 2), clientY: box.top + (box.height / 2), bubbles: true, cancelable: true };
                const menu = () => !element.dispatchEvent(new MouseEvent('contextmenu', at));
                element.dispatchEvent(new PointerEvent('pointerdown', { ...at, pointerId: 7, pointerType: 'touch', isPrimary: true, button: 0, buttons: 1 }));
                const pressed = [element.hasAttribute('data-armed'), menu()];
                window.dispatchEvent(new PointerEvent('pointercancel', { ...at, pointerId: 7, pointerType: 'touch', isPrimary: true }));
                return [...pressed, menu()];
            }
            """);

        Assert.Equal([false, true, false], blocked);
    }

    [Fact]
    public async Task APenPressKeepsTheTouchMovesOfATaskFromScrollingUntilItIsReleased()
    {
        var sample = await OpenTouchAsync();
        var source = sample.Source("資料の作成");
        await Expect(source).ToBeVisibleAsync();
        var box = await source.BoundingBoxAsync() ?? throw new InvalidOperationException("The task is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
        const string scrolls = "element => element.dispatchEvent(new TouchEvent('touchmove', { bubbles: true, cancelable: true }))";

        await PenAsync("mousePressed", x, y, 1);
        Assert.False(await source.EvaluateAsync<bool>(scrolls));
        await PenAsync("mouseReleased", x, y, 0);
        Assert.True(await source.EvaluateAsync<bool>(scrolls));
    }

    [Fact]
    public async Task APenOverATaskOrWhereTheViewDragsTurnsPanningOffThereUntilItLeavesAndAMouseDoesNot()
    {
        var sample = await OpenTouchAsync();
        var source = sample.Source("資料の作成");
        await Expect(source).ToBeVisibleAsync();
        var task = await source.BoundingBoxAsync() ?? throw new InvalidOperationException("The task is not shown.");
        var cell = await sample.Calendar.Locator(".mc-month-cell").Nth(17).BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        var heading = await sample.Page.Locator(".app-tasks .app-heading").BoundingBoxAsync() ?? throw new InvalidOperationException("The heading is not shown.");
        var (x, y) = (task.X + (task.Width / 2), task.Y + (task.Height / 2));
        const string pans = "(element) => getComputedStyle(element).touchAction";

        await sample.Page.Mouse.MoveAsync(x, y);
        string[] mouse = [await source.EvaluateAsync<string>(pans), await sample.Calendar.EvaluateAsync<string>(pans)];
        await PenAsync("mouseMoved", x, y, 0);
        var over = await source.EvaluateAsync<string>(pans);
        await PenAsync("mouseMoved", cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2), 0);
        string[] month = [await source.EvaluateAsync<string>(pans), await sample.Calendar.EvaluateAsync<string>(pans)];
        await PenAsync("mouseMoved", heading.X + (heading.Width / 2), heading.Y + (heading.Height / 2), 0);
        var away = await sample.Calendar.EvaluateAsync<string>(pans);
        await sample.ShowAsync("週");
        await Expect(sample.Calendar.Locator(".mc-column").First).ToBeVisibleAsync();
        var body = sample.Calendar.Locator(".mc-body");
        var grid = await body.BoundingBoxAsync() ?? throw new InvalidOperationException("The time grid is not shown.");
        await PenAsync("mouseMoved", grid.X + (grid.Width / 2), grid.Y + (grid.Height / 2), 0);
        string[] week = [await body.EvaluateAsync<string>(pans), await sample.Calendar.Locator(".mc-allday").EvaluateAsync<string>(pans)];

        Assert.Equal(["auto", "auto"], mouse);
        Assert.Equal("none", over);
        Assert.Equal(["auto", "none"], month);
        Assert.Equal("auto", away);
        Assert.Equal(["none", "none"], week);
    }

    [Fact]
    public async Task TheTimeGridScrollsForATaskOnlyAfterItHasBeenAwayFromTheEdges()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var body = sample.Calendar.Locator(".mc-body");
        await Expect(sample.Calendar.Locator(".mc-column").First).ToBeVisibleAsync();
        await body.EvaluateAsync($"(body) => {{ body.scrollTop = {6 * HourHeight}; }}");
        var area = await body.BoundingBoxAsync() ?? throw new InvalidOperationException("The body is not shown.");
        var view = await sample.Calendar.BoundingBoxAsync() ?? throw new InvalidOperationException("The view is not shown.");
        var column = await sample.Calendar.Locator(".mc-column").Nth(3).BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var x = column.X + (column.Width / 2);

        var heading = await page.Locator(".app-tasks .app-heading").BoundingBoxAsync() ?? throw new InvalidOperationException("The heading is not shown.");

        await sample.LiftAsync(sample.Source("資料の作成"), heading.X + (heading.Width / 2), view.Y - 20);
        await page.Mouse.MoveAsync(x, view.Y - 20, new() { Steps = 4 });
        await page.Mouse.MoveAsync(x, area.Y + 10, new() { Steps = 10 });
        await page.WaitForTimeoutAsync(500);
        Assert.Equal(6 * HourHeight, await body.EvaluateAsync<double>("(body) => body.scrollTop"));
        Assert.Equal(1, await sample.Previews.CountAsync());

        await page.Mouse.MoveAsync(x, area.Y + (area.Height / 2), new() { Steps = 4 });
        await page.Mouse.MoveAsync(x, area.Y + 10, new() { Steps = 4 });
        await page.WaitForFunctionAsync("(top) => document.querySelector('.mussel-calendar .mc-body').scrollTop < top", 6 * HourHeight);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        await Expect(sample.Previews).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ATaskTakenToTheAllDayLaneAndBackDoesNotScrollTheTimeGridOnTheWayBack()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var body = sample.Calendar.Locator(".mc-body");
        await Expect(sample.Calendar.Locator(".mc-column").First).ToBeVisibleAsync();
        await body.EvaluateAsync($"(body) => {{ body.scrollTop = {6 * HourHeight}; }}");
        var area = await body.BoundingBoxAsync() ?? throw new InvalidOperationException("The body is not shown.");
        var view = await sample.Calendar.BoundingBoxAsync() ?? throw new InvalidOperationException("The view is not shown.");
        var lane = await sample.Calendar.Locator(".mc-allday").BoundingBoxAsync() ?? throw new InvalidOperationException("The all-day lane is not shown.");
        var column = await sample.Calendar.Locator(".mc-column").Nth(3).BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var heading = await page.Locator(".app-tasks .app-heading").BoundingBoxAsync() ?? throw new InvalidOperationException("The heading is not shown.");
        var x = column.X + (column.Width / 2);

        await sample.LiftAsync(sample.Source("資料の作成"), heading.X + (heading.Width / 2), view.Y - 20);
        await page.Mouse.MoveAsync(x, view.Y - 20, new() { Steps = 4 });
        await page.Mouse.MoveAsync(x, area.Y + (area.Height / 2), new() { Steps = 10 });
        await page.Mouse.MoveAsync(x, lane.Y + (lane.Height / 2));
        await page.WaitForTimeoutAsync(100);
        await page.Mouse.MoveAsync(x, area.Y + (area.Height / 2), new() { Steps = 10 });
        await page.WaitForTimeoutAsync(200);
        Assert.Equal(6 * HourHeight, await body.EvaluateAsync<double>("(body) => body.scrollTop"));
        Assert.Equal(1, await sample.Previews.CountAsync());
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        await Expect(sample.Previews).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ATaskComingNearAnEdgeFromTheSideScrollsTheTimeGridOnlyOnceItMovesTowardTheEdge()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var body = sample.Calendar.Locator(".mc-body");
        await Expect(sample.Calendar.Locator(".mc-column").First).ToBeVisibleAsync();
        await body.EvaluateAsync($"(body) => {{ body.scrollTop = {6 * HourHeight}; }}");
        var area = await body.BoundingBoxAsync() ?? throw new InvalidOperationException("The body is not shown.");
        var view = await sample.Calendar.BoundingBoxAsync() ?? throw new InvalidOperationException("The view is not shown.");
        var lane = await sample.Calendar.Locator(".mc-allday").BoundingBoxAsync() ?? throw new InvalidOperationException("The all-day lane is not shown.");
        var column = await sample.Calendar.Locator(".mc-column").Nth(3).BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var x = column.X + (column.Width / 2);

        await sample.LiftAsync(sample.Source("資料の作成"), view.X - 20, area.Y + 30);
        await page.Mouse.MoveAsync(x, area.Y + 30, new() { Steps = 10 });
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(6 * HourHeight, await body.EvaluateAsync<double>("(body) => body.scrollTop"));
        Assert.Equal(1, await sample.Previews.CountAsync());

        await page.Mouse.MoveAsync(x, lane.Y + (lane.Height / 2));
        await page.WaitForTimeoutAsync(100);
        await page.Mouse.MoveAsync(x, area.Y + 20);
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(6 * HourHeight, await body.EvaluateAsync<double>("(body) => body.scrollTop"));

        await page.Mouse.MoveAsync(x, area.Y + 10);
        await page.WaitForFunctionAsync("(top) => document.querySelector('.mussel-calendar .mc-body').scrollTop < top", 6 * HourHeight);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        await Expect(sample.Previews).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ATaskOverTheDayHeadsDoesNotScrollTheTimeGrid()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var body = sample.Calendar.Locator(".mc-body");
        await Expect(sample.Calendar.Locator(".mc-column").First).ToBeVisibleAsync();
        await body.EvaluateAsync($"(body) => {{ body.scrollTop = {6 * HourHeight}; }}");
        var view = await sample.Calendar.BoundingBoxAsync() ?? throw new InvalidOperationException("The view is not shown.");
        var head = await sample.Calendar.Locator(".mc-head").BoundingBoxAsync() ?? throw new InvalidOperationException("The day heads are not shown.");
        var column = await sample.Calendar.Locator(".mc-column").Nth(3).BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var x = column.X + (column.Width / 2);

        await sample.LiftAsync(sample.Source("資料の作成"), view.X - 20, head.Y + head.Height - 5);
        await page.Mouse.MoveAsync(x, head.Y + head.Height - 5, new() { Steps = 4 });
        await page.Mouse.MoveAsync(x, head.Y + 5, new() { Steps = 4 });
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(6 * HourHeight, await body.EvaluateAsync<double>("(body) => body.scrollTop"));
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
    }

    [Fact]
    public async Task ATouchedTaskNearAnEdgeScrollsTheTimeGridOnlyOnceTheFingerMovesTowardTheEdge()
    {
        var sample = await OpenTouchAsync();
        var page = sample.Page;
        await sample.ShowAsync("週");
        var body = sample.Calendar.Locator(".mc-body");
        await Expect(sample.Calendar.Locator(".mc-column").First).ToBeVisibleAsync();
        await body.EvaluateAsync($"(body) => {{ body.scrollTop = {6 * HourHeight}; }}");
        var area = await body.BoundingBoxAsync() ?? throw new InvalidOperationException("The body is not shown.");
        var view = await sample.Calendar.BoundingBoxAsync() ?? throw new InvalidOperationException("The view is not shown.");
        var column = await sample.Calendar.Locator(".mc-column").Nth(3).BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var source = sample.Source("資料の作成");
        var box = await source.BoundingBoxAsync() ?? throw new InvalidOperationException("The source is not shown.");
        var from = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
        var side = (view.X - 20, area.Y + 30);
        var near = (column.X + (column.Width / 2), area.Y + 30);

        await TouchAsync("touchStart", from);
        await Expect(source).ToHaveAttributeAsync("data-armed", string.Empty);
        await SlideAsync(from, side);
        await SlideAsync(side, near);
        await TouchAsync("touchMove", (near.Item1 + 20, near.Item2 - 6));
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(6 * HourHeight, await body.EvaluateAsync<double>("(body) => body.scrollTop"));
        Assert.Equal(1, await sample.Previews.CountAsync());

        await TouchAsync("touchMove", (near.Item1 + 20, near.Item2 - 12));
        await page.WaitForFunctionAsync("(top) => document.querySelector('.mussel-calendar .mc-body').scrollTop < top", 6 * HourHeight);
        await TouchAsync("touchCancel");
        await Expect(sample.Previews).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task OnANarrowScreenTheTasksAreOneRowUnderTheToolbarAndTheViewTakesTheRowBackWhenTheyAreGone()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await page.SetViewportSizeAsync(600, 900);
        var tasks = page.Locator(".app-tasks");
        await Expect(page.Locator(".mussel-mini-month")).ToBeHiddenAsync();
        await Expect(page.Locator(".app-calendars")).ToBeHiddenAsync();
        await Expect(tasks.Locator(".app-heading")).ToBeHiddenAsync();
        var toolbar = await page.Locator(".app-toolbar").BoundingBoxAsync() ?? throw new InvalidOperationException("The toolbar is not shown.");
        var row = await tasks.BoundingBoxAsync() ?? throw new InvalidOperationException("The tasks are not shown.");
        var view = await sample.Calendar.BoundingBoxAsync() ?? throw new InvalidOperationException("The view is not shown.");
        Assert.InRange(row.Y, toolbar.Y + toolbar.Height - 1, toolbar.Y + toolbar.Height + 1);
        Assert.InRange(view.Y, row.Y + row.Height - 1, row.Y + row.Height + 1);
        Assert.Single((await page.Locator(".app-task").EvaluateAllAsync<double[]>("(elements) => elements.map((element) => Math.round(element.getBoundingClientRect().top))")).Distinct());

        string[] titles = ["メールの返信", "議事録の整理", "資料の作成", "出張の準備"];
        for (var i = 0; i < titles.Length; i++)
        {
            var cell = await sample.Calendar.Locator(".mc-month-cell").Nth(15 + i).BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
            await sample.DropAsync(sample.Source(titles[i]), cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2));
            await Expect(sample.Source(titles[i])).ToHaveCountAsync(0);
        }

        await Expect(tasks).ToHaveCountAsync(0);
        var taken = await sample.Calendar.BoundingBoxAsync() ?? throw new InvalidOperationException("The view is not shown.");
        Assert.InRange(taken.Y, toolbar.Y + toolbar.Height - 1, toolbar.Y + toolbar.Height + 1);
        Assert.InRange(taken.Height, view.Height + row.Height - 1, view.Height + row.Height + 1);
    }

    private static async Task AssertThePreviewStaysAsync(SamplePage sample, LocatorBoundingBoxResult at)
    {
        Assert.Equal(1, await sample.Previews.CountAsync().ConfigureAwait(true));
        var box = await sample.Previews.BoundingBoxAsync().ConfigureAwait(true) ?? throw new InvalidOperationException("The preview is not shown.");
        Assert.InRange(box.X, at.X - 1, at.X + 1);
        Assert.InRange(box.Y, at.Y - 1, at.Y + 1);
    }

    private static async Task RecordFlightsAsync(IPage page) =>
        await page.EvaluateAsync(
            """
            () => {
                const animate = Element.prototype.animate;
                window.flights = [];
                Element.prototype.animate = function (keyframes, options) {
                    const animation = animate.call(this, keyframes, options);
                    if (this.classList.contains('mussel-calendar-drag-ghost')) {
                        animation.pause();
                        window.flights.push({ keyframes, options, animation });
                    }
                    return animation;
                };
            }
            """).ConfigureAwait(true);

    private async Task<SamplePage> OpenAsync(string mode, bool touch = false, bool clock = false) =>
        opened = await app.OpenAsync(string.Empty, mode, touch, clock).ConfigureAwait(true);

    private async Task<SamplePage> OpenTouchAsync()
    {
        var sample = await OpenAsync("server", true).ConfigureAwait(true);
        session = await sample.Page.Context.NewCDPSessionAsync(sample.Page).ConfigureAwait(true);
        return sample;
    }

    private async Task PenAsync(string type, float x, float y, int buttons) =>
        await session!.SendAsync("Input.dispatchMouseEvent", new Dictionary<string, object> { ["type"] = type, ["x"] = x, ["y"] = y, ["button"] = "left", ["buttons"] = buttons, ["clickCount"] = 1, ["pointerType"] = "pen" }).ConfigureAwait(true);

    private async Task SlideAsync((float X, float Y) from, (float X, float Y) to)
    {
        for (var step = 1; step <= 10; step++)
        {
            await TouchAsync("touchMove", (from.X + ((to.X - from.X) * step / 10), from.Y + ((to.Y - from.Y) * step / 10))).ConfigureAwait(true);
        }
    }

    private async Task TouchAsync(string type, params (float X, float Y)[] points) =>
        await session!.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object>
        {
            ["type"] = type,
            ["touchPoints"] = points.Select(static (p, i) => new Dictionary<string, object> { ["x"] = p.X, ["y"] = p.Y, ["id"] = i + 1 }).ToArray()
        }).ConfigureAwait(true);
}
