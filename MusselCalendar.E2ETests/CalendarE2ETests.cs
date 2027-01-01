namespace MusselCalendar.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class CalendarE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly Regex TimeRange = new(@"^\d{1,2}月\d{1,2}日 \(.+\) \d{1,2}:\d{2} – \d{1,2}:\d{2}$");

    private static readonly Regex OneDay = new(@"^\d{1,2}月\d{1,2}日 \(.+\)$");

    private SamplePage? opened;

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
    public async Task ItemsKeepTheirElementsWhenOthersAreHidden(string mode)
    {
        var sample = await OpenAsync(mode);
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToBeVisibleAsync();
        var id = await lunch.GetAttributeAsync("data-id");
        await lunch.EvaluateAsync("element => { window.kept = element; }");

        await sample.Page.GetByLabel("仕事").UncheckAsync();
        await Expect(sample.Item("研修")).ToHaveCountAsync(0);

        Assert.True(await sample.Page.EvaluateAsync<bool>("id => window.kept.isConnected && (window.kept.dataset.id === id)", id));
    }

    [Theory]
    [InlineData("週", ".mc-timegrid", "仕事", "誕生日", "研修")]
    [InlineData("週", ".mc-timegrid", "個人", "夜間作業", "ジム")]
    [InlineData("スケジュール", ".mc-schedule", "個人", "予定 3", "予定 2")]
    public async Task ItemsKeepTheirElementsInTheOtherViews(string view, string container, string calendar, string name, string gone)
    {
        var sample = await OpenAsync("server");
        await sample.ShowAsync(view);
        await Expect(sample.Calendar.Locator(container)).ToBeVisibleAsync();
        var kept = sample.Item(name).First;
        await Expect(kept).ToBeVisibleAsync();
        var id = await kept.GetAttributeAsync("data-id");
        await kept.EvaluateAsync("element => { window.kept = element; }");

        await sample.Page.GetByLabel(calendar).UncheckAsync();
        await Expect(sample.Item(gone)).ToHaveCountAsync(0);

        Assert.True(await sample.Page.EvaluateAsync<bool>("id => window.kept.isConnected && (window.kept.dataset.id === id)", id));
    }

    [Theory]
    [InlineData("週", ".mc-column")]
    [InlineData("2週", ".mc-week")]
    [InlineData("月", ".mc-week")]
    public async Task ColumnsAndWeeksKeepTheirElementsOnlyWhileTheirDaysStay(string view, string css)
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync(view);
        var first = sample.Calendar.Locator(css).First;
        await Expect(first).ToBeVisibleAsync();
        await first.EvaluateAsync("element => { window.kept = element; }");

        await page.GetByLabel("仕事").UncheckAsync();
        await Expect(sample.Item("研修")).ToHaveCountAsync(0);
        Assert.True(await page.EvaluateAsync<bool>("() => window.kept.isConnected"));

        var date = await sample.Calendar.Locator("[data-date]").First.GetAttributeAsync("data-date") ?? string.Empty;
        await page.GetByRole(AriaRole.Button, new() { Name = "次へ" }).ClickAsync();
        await Expect(sample.Calendar.Locator("[data-date]").First).Not.ToHaveAttributeAsync("data-date", date);
        Assert.False(await page.EvaluateAsync<bool>("() => window.kept.isConnected"));
    }

    [Theory]
    [InlineData("週", ".mc-column")]
    [InlineData("2週", ".mc-week")]
    [InlineData("月", ".mc-week")]
    [InlineData("年", ".mc-year-day")]
    [InlineData("スケジュール", ".mc-schedule-day")]
    public async Task MovingThePageParsesNoMarkup(string view, string css)
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await page.Locator("select[aria-label='表示範囲外の予定']").SelectOptionAsync("1");
        await sample.ShowAsync(view);
        await Expect(sample.Calendar.Locator(css).First).ToBeVisibleAsync();
        await page.EvaluateAsync(
            """
            () => {
                const root = document.querySelector('.mussel-calendar');
                window.page = () => `${root.querySelector('[data-date]')?.dataset.date} ${root.textContent}`;
                window.shown = window.page();
                const { get, set } = Object.getOwnPropertyDescriptor(Element.prototype, 'innerHTML');
                window.parsed = [];
                Object.defineProperty(Element.prototype, 'innerHTML', {
                    configurable: true,
                    get,
                    set(value) {
                        window.parsed.push(value);
                        set.call(this, value);
                    }
                });
            }
            """);

        await page.GetByRole(AriaRole.Button, new() { Name = "次へ" }).ClickAsync();
        await page.WaitForFunctionAsync("() => window.page() !== window.shown");

        Assert.Empty(await page.EvaluateAsync<string[]>("() => window.parsed"));
    }

    [Fact]
    public async Task HoldingATouchNearTheEdgeDoesNotScroll()
    {
        var sample = await OpenAsync("server", true);
        await sample.ShowAsync("週");
        await sample.Page.WaitForFunctionAsync("() => (document.querySelector('.mussel-calendar .mc-body')?.scrollTop ?? 0) > 0");
        var meeting = sample.Item("定例会議").First;
        await Expect(meeting).ToBeVisibleAsync();
        var placed = await meeting.EvaluateAsync<int[]>(
            """
            element => {
                const body = element.closest('.mc-body');
                body.scrollTop += element.getBoundingClientRect().top - body.getBoundingClientRect().top - 10;
                return [Math.round(body.scrollTop), Math.round(element.getBoundingClientRect().top - body.getBoundingClientRect().top)];
            }
            """);
        Assert.InRange(placed[1], 0, 20);

        await SamplePage.TouchAsync(meeting, 600, "touchcancel");

        Assert.Equal(placed[0], await sample.Calendar.Locator(".mc-body").EvaluateAsync<int>("body => Math.round(body.scrollTop)"));
    }

    [Fact]
    public async Task ATouchStartsADragAfterTheLongPressTime()
    {
        var sample = await OpenAsync("server", true);
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToBeVisibleAsync();

        var dragging = await SamplePage.DraggingWhileHeldAsync(lunch, [320, 700]);

        Assert.Equal([false, true], dragging);
    }

    [Fact]
    public async Task AFingerMovedWhileThePageIsFrozenStartsNoDrag()
    {
        var sample = await OpenAsync("server", true);
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToBeVisibleAsync();

        var dragging = await lunch.EvaluateAsync<bool>(
            """
            async (element) => {
                const box = element.getBoundingClientRect();
                const at = (dy) => new Touch({ identifier: 1, target: element, clientX: box.left + (box.width / 2), clientY: box.top + (box.height / 2) + dy });
                const send = (type, touch, touches) => element.dispatchEvent(new TouchEvent(type, { touches, targetTouches: touches, changedTouches: [touch], bubbles: true, cancelable: true }));
                const wait = (time) => new Promise((resolve) => setTimeout(resolve, time));
                send('touchstart', at(0), [at(0)]);
                const end = performance.now() + 500;
                while (performance.now() < end);
                await wait(20);
                send('touchmove', at(40), [at(40)]);
                await wait(200);
                const dragging = element.classList.contains('mc-dragging');
                send('touchcancel', at(40), []);
                return dragging;
            }
            """);

        Assert.False(dragging);
    }

    [Fact]
    public async Task TheDragPreviewTakesTheFontOfTheCalendar()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToBeVisibleAsync();
        await sample.Calendar.EvaluateAsync("calendar => calendar.style.setProperty('--mussel-font-family', 'monospace')");
        var box = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + 40, y + 40, new() { Steps = 5 });
        var font = await page.Locator(".mc-preview").First.EvaluateAsync<string>("preview => getComputedStyle(preview).fontFamily");
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        Assert.Equal("monospace", font);
    }

    [Fact]
    public async Task ALongPressOnAReadOnlyItemOpensIt()
    {
        var sample = await OpenAsync("server", true);
        await sample.Page.GetByLabel("操作").SelectOptionAsync("1");
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToHaveAttributeAsync("data-read-only", "true");

        await SamplePage.TouchAsync(lunch, 600, "touchend");

        await Expect(sample.PopupTitle).ToHaveTextAsync("ランチ");
    }

    [Fact]
    public async Task TheTimeGridSelectsTimesAndAnAllDayCellSelectsADay()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var column = sample.Calendar.Locator(".mc-column").First;
        await Expect(column).ToBeVisibleAsync();
        var text = page.Locator(".app-popup-text");
        var cancel = page.GetByRole(AriaRole.Button, new() { Name = "キャンセル" });

        await column.ClickAsync();
        await Expect(text).ToHaveTextAsync(TimeRange);
        await cancel.ClickAsync();
        await sample.Calendar.Locator(".mc-allday-cell").First.ClickAsync();
        await Expect(text).ToHaveTextAsync(OneDay);
        await cancel.ClickAsync();
        await Expect(page.Locator(".app-backdrop")).ToHaveCountAsync(0);
        var body = await sample.Calendar.Locator(".mc-body").BoundingBoxAsync() ?? throw new InvalidOperationException("The time grid is not shown.");
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var (x, y) = (box.X + (box.Width / 2), body.Y + (body.Height / 3));
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y + (box.Height / 16), new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(text).ToHaveTextAsync(TimeRange);
    }

    [Fact]
    public async Task AClickOnTheTimeGridTakesTheDefaultStepAndHourWhereTheyAreNegative()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var column = sample.Calendar.Locator(".mc-column").Nth(3);
        await Expect(column).ToBeVisibleAsync();
        var box = await column.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        await sample.Calendar.EvaluateAsync("(root) => { root.dataset.slot = '-30'; root.dataset.hourHeight = '-48'; }");

        await page.Mouse.ClickAsync(box.X + (box.Width / 2), box.Y + (box.Height * 61 / 144));

        await Expect(page.Locator(".app-popup-text")).ToHaveTextAsync(new Regex(" 10:00 – 11:00$"));
    }

    [Fact]
    public async Task AnItemMovedInTheTimeGridKeepsItsLength()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToBeVisibleAsync();
        await lunch.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
        var start = DateTime.ParseExact(await lunch.GetAttributeAsync("data-start") ?? string.Empty, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        var hour = await sample.Calendar.Locator(".mc-column").First.EvaluateAsync<float>("column => column.getBoundingClientRect().height / 24");
        var box = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y + hour, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(lunch).ToHaveAttributeAsync("data-start", start.AddHours(1).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture));
        await Expect(lunch).ToHaveAttributeAsync("data-end", start.AddHours(2).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task AnItemOffTheSlotsKeepsItsTimeToTheSideAndMovesByWholeSlots()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        await lunch.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
        var day = DateTime.ParseExact(await lunch.GetAttributeAsync("data-start") ?? string.Empty, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture).Date;
        var hour = await sample.Calendar.Locator(".mc-column").First.EvaluateAsync<float>("column => column.getBoundingClientRect().height / 24");
        await page.EvaluateAsync(
            """
            (start) => {
                const proto = DotNet.DotNetObject.prototype;
                const invoke = proto.invokeMethodAsync;
                proto.invokeMethodAsync = function (name, ...args) {
                    if (name === 'OnMoveAsync') {
                        args[1] = start;
                        proto.invokeMethodAsync = invoke;
                    }
                    return invoke.call(this, name, ...args);
                };
            }
            """,
            $"{day:yyyy-MM-dd}T12:10:00");
        await DragDownAsync(page, lunch, hour);
        await Expect(lunch).ToHaveAttributeAsync("data-start", $"{day:yyyy-MM-dd}T12:10:00");

        await DragAsync(sample, lunch, sample.Calendar.Locator(".mc-column").Nth(4), hour / 2);
        await Expect(lunch).Not.ToHaveAttributeAsync("data-start", $"{day:yyyy-MM-dd}T12:10:00");
        await Expect(lunch).ToHaveAttributeAsync("data-start", new Regex("T12:10:00$"));
        await Expect(lunch).ToHaveAttributeAsync("data-end", new Regex("T13:10:00$"));

        await DragDownAsync(page, lunch, hour / 4);
        await Expect(lunch).ToHaveAttributeAsync("data-start", new Regex("T12:25:00$"));
        await Expect(lunch).ToHaveAttributeAsync("data-end", new Regex("T13:25:00$"));
    }

    [Theory]
    [InlineData(false, 8, "T23:30:00")]
    [InlineData(true, 40, "T00:30:00")]
    public async Task AnItemDraggedPastTheTimeGridKeepsASlotOnThePointedDay(bool top, float offset, string time)
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        await lunch.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
        var day = await lunch.EvaluateAsync<string>("element => element.closest('.mc-column').dataset.date");
        await sample.Calendar.EvaluateAsync("root => { root.dataset.slot = '30'; }");
        var box = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var body = await sample.Calendar.Locator(".mc-body").BoundingBoxAsync() ?? throw new InvalidOperationException("The time grid is not shown.");
        var x = box.X + (box.Width / 2);

        await page.Mouse.MoveAsync(x, box.Y + offset);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, top ? body.Y + 1 : body.Y + body.Height - 1, new() { Steps = 5 });
        await page.WaitForFunctionAsync("top => { const body = document.querySelector('.mc-body'); return top ? body.scrollTop === 0 : body.scrollTop + body.clientHeight >= body.scrollHeight - 1; }", top);
        await page.Mouse.UpAsync();

        await Expect(lunch).ToHaveAttributeAsync(top ? "data-end" : "data-start", day + time);
    }

    [Theory]
    [InlineData("blur")]
    [InlineData("buttons")]
    [InlineData("press")]
    public async Task ABlurOrAMoveWithoutTheButtonCancelsADragInTheTimeGridAndTheReleaseDoesNothing(string kind)
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        await lunch.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
        var start = await lunch.GetAttributeAsync("data-start") ?? string.Empty;
        var hour = await sample.Calendar.Locator(".mc-column").First.EvaluateAsync<float>("column => column.getBoundingClientRect().height / 24");
        var box = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
        await sample.CountCallsAsync("OnMoveAsync", "OnItemClickAsync");
        await page.EvaluateAsync("() => window.addEventListener('pointerdown', (e) => { window.pointer = e.pointerId; }, { capture: true, once: true })");

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        if (kind != "press")
        {
            await page.Mouse.MoveAsync(x, y + hour, new() { Steps = 5 });
            await Expect(sample.Previews).ToHaveCountAsync(1);
            await Expect(lunch).ToHaveClassAsync(new Regex("mc-dragging"));
        }

        if (kind == "blur")
        {
            await page.EvaluateAsync("() => window.dispatchEvent(new FocusEvent('blur'))");
        }
        else
        {
            await page.EvaluateAsync("([x, y]) => window.dispatchEvent(new PointerEvent('pointermove', { pointerId: window.pointer, pointerType: 'mouse', buttons: 0, clientX: x, clientY: y }))", new double[] { x, kind == "press" ? y : y + hour });
        }

        await Expect(sample.Previews).ToHaveCountAsync(0);
        await Expect(lunch).Not.ToHaveClassAsync(new Regex("mc-dragging"));
        if (kind != "press")
        {
            await page.Mouse.MoveAsync(x, y + (2 * hour), new() { Steps = 5 });
        }

        await page.Mouse.UpAsync();
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 300))");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.sent.length"));
        await Expect(lunch).ToHaveAttributeAsync("data-start", start);
        await Expect(page.Locator(".app-popup")).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData("move", false, 15, 16)]
    [InlineData("move", true, 15, 16)]
    [InlineData("start", false, 12.75, 13)]
    [InlineData("resize", false, 12, 16)]
    [InlineData("resize", true, 12, 16)]
    [InlineData("select", false, 7, 10.25)]
    [InlineData("select", true, 7, 10.25)]
    public async Task ADragFollowsTheTimeGridScrolledUnderAStillPointer(string kind, bool window, double top, double bottom)
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        var (start, hour) = await HoldInTheWeekAsync(sample, kind);

        if (window)
        {
            await page.EvaluateAsync("hour => { document.body.insertAdjacentHTML('beforeend', '<div style=\"height: 50vh\"></div>'); window.scrollTo(0, 2 * hour); }", hour);
        }
        else
        {
            await page.Mouse.WheelAsync(0, 2 * hour);
        }

        await page.WaitForFunctionAsync(
            """
            ([hour, top, bottom]) => {
                const preview = document.querySelector('.mc-preview').getBoundingClientRect();
                const column = document.querySelector('.mussel-calendar .mc-column').getBoundingClientRect();
                return (Math.abs(((preview.top - column.top) / hour) - top) < 0.05) && (Math.abs(((preview.bottom - column.top) / hour) - bottom) < 0.05);
            }
            """,
            new[] { hour, top, bottom },
            new() { Timeout = 5_000 });
        await page.Mouse.UpAsync();

        await page.WaitForFunctionAsync("() => window.sent.length === 1");
        Assert.Equal(start.Date.AddHours(kind is "move" or "start" ? top : bottom).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture), await page.EvaluateAsync<string>("index => window.sent[0][index]", kind == "resize" ? 2 : 1));
    }

    [Fact]
    public async Task ScrollingAfterADragEndsRaisesNoErrors()
    {
        var sample = await OpenAsync("server");
        await HoldInTheWeekAsync(sample, "move");
        await sample.Page.Mouse.UpAsync();

        Assert.Empty(await sample.ErrorsOnScrollAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnItemHeldWhileTheWeekChangesIsPlacedInTheNewWeekByAStillPointer(bool touch)
    {
        var sample = await OpenAsync("server", touch);
        var page = sample.Page;
        var finger = touch ? await page.Context.NewCDPSessionAsync(page) : null;
        var (start, hour) = await HoldInTheWeekAsync(sample, "move", finger);
        var day = start.Date.AddDays(7);

        await PressByScriptAsync(page.GetByRole(AriaRole.Button, new() { Name = "次へ" }));
        await Expect(sample.Calendar.Locator(".mc-column").Nth(2)).ToHaveAttributeAsync("data-date", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        var slots = await page.EvaluateAsync<int>("hour => Math.round((document.querySelector('.mc-preview').getBoundingClientRect().top - document.querySelector('.mussel-calendar .mc-column').getBoundingClientRect().top) / (hour / 4))", hour);
        await ReleaseAsync(page, finger);

        await Expect(sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" })).ToHaveAttributeAsync("data-start", day.AddMinutes(15 * slots).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task TheDragPreviewKeepsTheLookOfItsItemWhenTheWeekChanges()
    {
        const string look = "() => { const preview = document.querySelector('.mc-preview'); const style = getComputedStyle(preview); return [preview.textContent, style.backgroundColor, style.color, style.boxShadow]; }";
        var sample = await OpenAsync("server");
        var page = sample.Page;
        var (start, _) = await HoldInTheWeekAsync(sample, "move");
        var before = await page.EvaluateAsync<string[]>(look);

        await PressByScriptAsync(page.GetByRole(AriaRole.Button, new() { Name = "次へ" }));
        await Expect(sample.Calendar.Locator(".mc-column").Nth(2)).ToHaveAttributeAsync("data-date", start.Date.AddDays(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        await page.Mouse.MoveAsync(640, 500, new() { Steps = 2 });
        var after = await page.EvaluateAsync<string[]>(look);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        Assert.Equal("ランチ", before[0]);
        Assert.Equal(before, after);
    }

    [Theory]
    [InlineData("resize", "次へ", false, false)]
    [InlineData("resize", "次へ", true, false)]
    [InlineData("select", "次へ", false, false)]
    [InlineData("select", "次へ", true, false)]
    [InlineData("select", "次へ", true, true)]
    [InlineData("move", "月", false, false)]
    [InlineData("move", "月", true, false)]
    [InlineData("move", "スケジュール", true, false)]
    [InlineData("shift", "スケジュール", true, false)]
    public async Task ADragWhosePlaceLeavesTheViewIsCanceled(string kind, string button, bool still, bool touch)
    {
        var sample = await OpenAsync("server", touch);
        var page = sample.Page;
        var finger = touch ? await page.Context.NewCDPSessionAsync(page) : null;
        await HoldInTheWeekAsync(sample, kind, finger);
        var column = sample.Calendar.Locator(".mc-column").First;
        var date = await column.GetAttributeAsync("data-date") ?? string.Empty;

        await PressByScriptAsync(button == "次へ" ? page.GetByRole(AriaRole.Button, new() { Name = button }) : page.GetByRole(AriaRole.Checkbox, new() { Name = button, Exact = true }));
        await Expect(sample.Calendar.Locator($".mc-column[data-date='{date}']")).ToHaveCountAsync(0);
        if (!still)
        {
            await page.Mouse.MoveAsync(640, 500, new() { Steps = 2 });
            await Expect(sample.Previews).ToHaveCountAsync(0);
        }

        await ReleaseAsync(page, finger);

        await Expect(sample.Previews).ToHaveCountAsync(0);
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 300))");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.sent.length"));
    }

    [Fact]
    public async Task ATimedItemDroppedFromTheAllDayLaneOnTheTimeGridKeepsItsLength()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var training = sample.Calendar.Locator(".mc-allday .mc-bar", new() { HasText = "研修" }).First;
        await Expect(training).ToBeVisibleAsync();
        var thursday = sample.Calendar.Locator(".mc-column").Nth(4);
        var date = DateOnly.ParseExact(await thursday.GetAttributeAsync("data-date") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var hour = await thursday.EvaluateAsync<float>("column => column.getBoundingClientRect().height / 24");
        await thursday.EvaluateAsync("(column, hour) => { column.closest('.mc-body').scrollTop = 8 * hour; }", hour);
        var bar = await training.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var column = await thursday.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var (x, y) = (column.X + (column.Width / 2), column.Y + (10.1f * hour));

        await page.Mouse.MoveAsync(bar.X + 10, bar.Y + (bar.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y, new() { Steps = 10 });
        await page.Mouse.UpAsync();

        await Expect(training).ToHaveAttributeAsync("data-start", date.ToString("yyyy-MM-dd'T10:00:00'", CultureInfo.InvariantCulture));
        await Expect(training).ToHaveAttributeAsync("data-end", date.AddDays(1).ToString("yyyy-MM-dd'T10:00:00'", CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnItemDraggedFromInsideTheTimeGridToAnEdgeScrollsIt(bool top)
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        var body = sample.Calendar.Locator(".mc-body");
        await body.EvaluateAsync("body => { body.scrollTop = 8 * (body.querySelector('.mc-column').getBoundingClientRect().height / 24); }");
        var scrolled = await body.EvaluateAsync<double>("body => body.scrollTop");
        var item = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var area = await body.BoundingBoxAsync() ?? throw new InvalidOperationException("The body is not shown.");
        var x = item.X + (item.Width / 2);

        await page.Mouse.MoveAsync(x, item.Y + 10);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, top ? area.Y + 10 : area.Y + area.Height - 10, new() { Steps = 4 });
        await page.WaitForFunctionAsync("([top, scrolled]) => { const now = document.querySelector('.mussel-calendar .mc-body').scrollTop; return top ? now < scrolled : now > scrolled; }", new object[] { top, scrolled });
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
    }

    [Theory]
    [InlineData(true, 0, 60)]
    [InlineData(false, 0, -60)]
    [InlineData(true, 100, 0)]
    public async Task ADragStartedNearAnEdgeOfTheTimeGridDoesNotScrollItWithoutMovingTowardTheEdge(bool top, float dx, float dy)
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        var (x, y, scrolled) = await EmptyPlaceNearTheEdgeAsync(sample, top);

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + dx, y + dy, new() { Steps = 6 });
        await page.WaitForTimeoutAsync(200);
        var after = await sample.Calendar.Locator(".mc-body").EvaluateAsync<double>("body => body.scrollTop");
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        Assert.Equal(scrolled, after);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ADragStartedNearAnEdgeOfTheTimeGridScrollsItOnceItMovesTowardTheEdge(bool top)
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        var (x, y, scrolled) = await EmptyPlaceNearTheEdgeAsync(sample, top);

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y + (top ? -6 : 6));
        await page.WaitForFunctionAsync("([top, scrolled]) => { const now = document.querySelector('.mussel-calendar .mc-body').scrollTop; return top ? now < scrolled : now > scrolled; }", new object[] { top, scrolled });
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
    }

    [Fact]
    public async Task ATimedItemTakenToTheAllDayLaneAndBackDoesNotScrollTheTimeGridOnTheWayBack()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        var moved = sample.Calendar.Locator($".mc-event[data-id='{await lunch.GetAttributeAsync("data-id")}']");
        var date = (await lunch.GetAttributeAsync("data-start") ?? string.Empty)[..10];
        var body = sample.Calendar.Locator(".mc-body");
        var hour = await sample.Calendar.Locator(".mc-column").First.EvaluateAsync<float>("column => column.getBoundingClientRect().height / 24");
        await body.EvaluateAsync("(body, hour) => { body.scrollTop = 8 * hour; }", hour);
        var item = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var lane = await sample.Calendar.Locator(".mc-allday").BoundingBoxAsync() ?? throw new InvalidOperationException("The all-day lane is not shown.");
        var column = await sample.Calendar.Locator($".mc-column[data-date='{date}']").BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var x = item.X + (item.Width / 2);

        await page.Mouse.MoveAsync(x, item.Y + 10);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, lane.Y + (lane.Height / 2));
        await page.WaitForTimeoutAsync(100);
        await page.Mouse.MoveAsync(x, column.Y + (10 * hour) + 10, new() { Steps = 10 });
        await page.Mouse.UpAsync();

        await Expect(moved).ToHaveAttributeAsync("data-start", $"{date}T10:00:00");
        Assert.Equal(8 * hour, await body.EvaluateAsync<float>("body => body.scrollTop"));
    }

    [Fact]
    public async Task ATimedItemOverTheDayHeadsDoesNotScrollTheTimeGrid()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        var body = sample.Calendar.Locator(".mc-body");
        await body.EvaluateAsync("body => { body.scrollTop = 8 * (body.querySelector('.mc-column').getBoundingClientRect().height / 24); }");
        var scrolled = await body.EvaluateAsync<double>("body => body.scrollTop");
        var item = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var head = await sample.Calendar.Locator(".mc-head").BoundingBoxAsync() ?? throw new InvalidOperationException("The day heads are not shown.");
        var x = item.X + (item.Width / 2);

        await page.Mouse.MoveAsync(x, item.Y + 10);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, head.Y + (head.Height / 2));
        await page.WaitForTimeoutAsync(200);
        var after = await body.EvaluateAsync<double>("body => body.scrollTop");
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        Assert.Equal(scrolled, after);
    }

    [Fact]
    public async Task ATouchDragNearAnEdgeScrollsTheTimeGridOnlyOnceTheFingerMovesTowardTheEdge()
    {
        var sample = await OpenAsync("server", true);
        await sample.ShowAsync("週");
        await sample.Page.WaitForFunctionAsync("() => (document.querySelector('.mussel-calendar .mc-body')?.scrollTop ?? 0) > 0");
        var meeting = sample.Item("定例会議").First;
        await Expect(meeting).ToBeVisibleAsync();

        var scrolled = await meeting.EvaluateAsync<double[]>(
            """
            async (element) => {
                const body = element.closest('.mc-body');
                body.scrollTop += element.getBoundingClientRect().top - body.getBoundingClientRect().top - 10;
                const box = element.getBoundingClientRect();
                const at = (dx, dy) => new Touch({ identifier: 1, target: element, clientX: box.left + (box.width / 2) + dx, clientY: box.top + 16 + dy });
                const send = (type, touch, touches) => element.dispatchEvent(new TouchEvent(type, { touches, targetTouches: touches, changedTouches: [touch], bubbles: true, cancelable: true }));
                const frames = () => new Promise((resolve) => {
                    let count = 10;
                    const next = () => ((--count > 0) ? requestAnimationFrame(next) : resolve());
                    requestAnimationFrame(next);
                });
                send('touchstart', at(0, 0), [at(0, 0)]);
                for (let i = 0; (i < 300) && !element.classList.contains('mc-dragging'); i++) {
                    await new Promise(requestAnimationFrame);
                }
                const start = body.scrollTop;
                send('touchmove', at(40, -6), [at(40, -6)]);
                await frames();
                const sideways = body.scrollTop;
                send('touchmove', at(40, -12), [at(40, -12)]);
                await frames();
                const toward = body.scrollTop;
                send('touchcancel', at(40, -12), []);
                return [start, sideways, toward];
            }
            """);

        Assert.Equal(scrolled[0], scrolled[1]);
        Assert.True(scrolled[2] < scrolled[0]);
    }

    [Theory]
    [InlineData("2週")]
    [InlineData("月")]
    public async Task AnItemMovedToTheNextDayInTheMonthOrTheWeeksStartsADayLater(string view)
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync(view);
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToBeVisibleAsync();
        var next = DateOnly.ParseExact(await lunch.GetAttributeAsync("data-first") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var item = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var cell = await sample.Calendar.Locator($".mc-month-cell[data-date='{next}']").BoundingBoxAsync() ?? throw new InvalidOperationException("The next day is not shown.");
        var (x, y) = (item.X + (item.Width / 2), item.Y + (item.Height / 2));

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(cell.X + (cell.Width / 2), y, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(lunch).ToHaveAttributeAsync("data-first", next);
    }

    [Fact]
    public async Task TwoWeeksFillTheHeightAndThePageButtonsMoveByThem()
    {
        var sample = await OpenAsync("server");
        await sample.ShowAsync("2週");
        var cells = sample.Calendar.Locator(".mc-month-cell");
        await Expect(cells).ToHaveCountAsync(14);
        var first = DateOnly.ParseExact(await cells.First.GetAttributeAsync("data-date") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var calendar = await sample.Calendar.BoundingBoxAsync() ?? throw new InvalidOperationException("The calendar is not shown.");
        var last = await cells.Last.BoundingBoxAsync() ?? throw new InvalidOperationException("The last day is not shown.");
        Assert.Equal(calendar.Y + calendar.Height, last.Y + last.Height, 1.5);
        Assert.True(last.Height > calendar.Height * 0.4);

        await sample.Page.GetByRole(AriaRole.Button, new() { Name = "次へ" }).ClickAsync();
        await Expect(cells.First).ToHaveAttributeAsync("data-date", first.AddDays(14).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task NotesSitRightOfTheDatesWithoutMovingThemAndLeaveNarrowCells()
    {
        const string centers = "elements => elements.map((element) => { const box = element.getBoundingClientRect(); return box.left + (box.width / 2); })";
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("月");
        var dates = sample.Calendar.Locator(".mc-month-cell .mc-date");
        await Expect(dates.First).ToBeVisibleAsync();
        var before = await dates.EvaluateAllAsync<double[]>(centers);

        await page.GetByLabel("六曜").SelectOptionAsync("1");
        var notes = sample.Calendar.Locator(".mc-month-cell .mc-note");
        await Expect(notes).ToHaveCountAsync(before.Length);
        Assert.Equal(before, await dates.EvaluateAllAsync<double[]>(centers));
        Assert.True(await sample.Calendar.EvaluateAsync<bool>(
            """
            root => [...root.querySelectorAll('.mc-month-cell')].every((cell) => {
                const [date, note, box] = [cell.querySelector('.mc-date'), cell.querySelector('.mc-note'), cell].map((element) => element.getBoundingClientRect());
                return (Math.abs((date.left + date.right) - (box.left + box.right)) <= 2) && (note.left >= date.right) && (note.right <= box.right + 1) && (Math.abs((note.top + note.bottom) - (date.top + date.bottom)) <= 2);
            })
            """));

        await page.SetViewportSizeAsync(400, 860);
        await Expect(notes.First).ToBeHiddenAsync();
        await Expect(dates.First).ToBeVisibleAsync();

        await page.SetViewportSizeAsync(1280, 860);
        await sample.ShowAsync("週");
        Assert.True(await sample.Calendar.EvaluateAsync<bool>(
            """
            root => [...root.querySelectorAll('.mc-day-head')].every((head) => {
                const [date, note] = ['.mc-date', '.mc-note'].map((css) => head.querySelector(css).getBoundingClientRect());
                return (note.top >= date.bottom) && (note.width < head.getBoundingClientRect().width / 2) && (Math.abs((note.left + note.right) - (date.left + date.right)) <= 2);
            })
            """));
        Assert.True(await sample.Calendar.EvaluateAsync<bool>(
            """
            root => {
                const head = root.querySelector('.mc-day-head');
                const note = head.querySelector('.mc-note');
                note.textContent = 'long '.repeat(40);
                return (note.scrollWidth > note.clientWidth) && (note.getBoundingClientRect().width <= head.getBoundingClientRect().width);
            }
            """));
    }

    [Theory]
    [InlineData("週", ".mc-event")]
    [InlineData("2週", ".mc-chip")]
    public async Task PastItemsFadeOnlyWhenAskedAndStayReadable(string view, string css)
    {
        const string look =
            """
            (element, dark) => {
                const pixel = (color) => {
                    const context = document.createElement('canvas').getContext('2d');
                    context.fillStyle = color;
                    context.fillRect(0, 0, 1, 1);
                    return [...context.getImageData(0, 0, 1, 1).data].slice(0, 3);
                };
                const luminance = (color) => {
                    const [r, g, b] = pixel(color).map((v) => ((v / 255) <= 0.04045 ? (v / 255) / 12.92 : Math.pow(((v / 255) + 0.055) / 1.055, 2.4)));
                    return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
                };
                const root = element.closest('.mussel-calendar');
                const chip = element.classList.contains('mc-chip');
                const fill = getComputedStyle(chip ? element.querySelector('.mc-dot') : element).backgroundColor;
                const back = chip ? getComputedStyle(root).backgroundColor : fill;
                const [light, low] = [luminance(getComputedStyle(element).color), luminance(back)].sort((a, b) => b - a);
                return [...pixel(fill), (light + 0.05) / (low + 0.05)];
            }
            """;
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        await page.GetByRole(AriaRole.Button, new() { Name = "前へ" }).ClickAsync();
        await sample.ShowAsync(view);
        var deadline = sample.Calendar.Locator(css, new() { HasText = "締め切り" }).First;
        await Expect(deadline).ToBeVisibleAsync();
        await Expect(sample.Calendar.Locator(".mc-past")).ToHaveCountAsync(0);
        var plain = await deadline.EvaluateAsync<double[]>(look);
        Assert.Equal([50, 116, 217], plain[..3]);

        await page.GetByLabel("過去の予定").SelectOptionAsync("1");
        await Expect(deadline).ToHaveClassAsync(new Regex("mc-past"));
        var faded = await deadline.EvaluateAsync<double[]>(look);
        Assert.InRange(faded[0], 151, 154);
        Assert.InRange(faded[2], 235, 237);
        Assert.True(faded[3] >= 4.5, $"{faded[3]}");

        await sample.Calendar.EvaluateAsync("element => element.style.setProperty('--mussel-calendar-event-text', '#ffffff')");
        Assert.Equal(faded, await deadline.EvaluateAsync<double[]>(look));
        await sample.Calendar.EvaluateAsync("element => element.style.removeProperty('--mussel-calendar-event-text')");

        await page.GetByRole(AriaRole.Button, new() { Name = "ダークモード" }).ClickAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('.mussel-dark') !== null");
        faded = await deadline.EvaluateAsync<double[]>(look);
        Assert.True((faded[2] < 217) && (faded[3] >= 4.5), $"{faded[2]} {faded[3]}");
    }

    [Fact]
    public async Task DaysOffAreShadedAndAHolidayHasItsColor()
    {
        var sample = await OpenAsync("server");
        await sample.ShowAsync("週");
        await sample.Page.GetByRole(AriaRole.Button, new() { Name = "次へ" }).ClickAsync();
        var holiday = sample.Item("祝日(読み取り専用)").First;
        await Expect(holiday).ToBeVisibleAsync();
        var column = sample.Calendar.Locator($".mc-column[data-date='{await holiday.GetAttributeAsync("data-first")}']");
        var columns = sample.Calendar.Locator(".mc-column");

        await Expect(sample.Calendar.Locator(".mc-head .mc-date[title='祝日']")).ToHaveCSSAsync("color", "rgb(217, 48, 37)");
        await Expect(column).ToHaveCSSAsync("background-color", "rgb(248, 249, 250)");
        await Expect(column).ToHaveCSSAsync("background-image", new Regex("linear-gradient"));
        await Expect(columns.First).ToHaveCSSAsync("background-color", "rgb(248, 249, 250)");
        await Expect(columns.Nth(2)).ToHaveCSSAsync("background-color", "rgba(0, 0, 0, 0)");
    }

    [Fact]
    public async Task ItemsOnLightColorsHaveDarkText()
    {
        var sample = await OpenAsync("server");

        var colors = await sample.Page.EvaluateAsync<string[]>(
            """
            () => {
                const host = document.createElement('div');
                host.innerHTML = '<div class="mussel-calendar"><div class="mc-event" style="--mc-color: #f6bf26"></div><div class="mc-event"></div><div class="mc-bar" style="--mc-color: #fff59d"></div></div>'
                    + '<div class="mussel-calendar" style="--mussel-calendar-event-text: #123456"><div class="mc-event" style="--mc-color: #f6bf26"></div></div>'
                    + '<span style="color: oklch(0.38 0 0)"></span><span style="color: oklch(1 0 0)"></span>';
                document.body.appendChild(host);
                return [...host.querySelectorAll('.mc-event, .mc-bar, span')].map((x) => getComputedStyle(x).color);
            }
            """);

        Assert.Equal([colors[4], colors[5], colors[4], "rgb(18, 52, 86)"], colors[..4]);
    }

    [Fact]
    public async Task ItemsJustBelowTheLightnessOfDarkTextHaveWhiteText()
    {
        var sample = await OpenAsync("server");

        var colors = await sample.Page.EvaluateAsync<string[]>(
            """
            () => {
                const host = document.createElement('div');
                host.innerHTML = '<div class="mussel-calendar"><div class="mc-event" style="--mc-color: #00c0ed"></div><div class="mc-bar" style="--mc-color: #00c6c9"></div></div>'
                    + '<span style="color: oklch(1 0 0)"></span>';
                document.body.appendChild(host);
                return [...host.querySelectorAll('.mc-event, .mc-bar, span')].map((x) => getComputedStyle(x).color);
            }
            """);

        Assert.Equal([colors[2], colors[2]], colors[..2]);
    }

    [Fact]
    public async Task ATextColorOfItemsAboveTheViewDoesNotReachIt()
    {
        var sample = await OpenAsync("server");

        var colors = await sample.Page.EvaluateAsync<string[]>(
            """
            () => {
                const host = document.createElement('div');
                host.innerHTML = '<div style="--mussel-calendar-event-text: #123456"><div class="mussel-calendar"><div class="mc-event" style="--mc-color: #f6bf26"></div><div class="mc-event"></div></div></div>'
                    + '<span style="color: oklch(0.38 0 0)"></span><span style="color: oklch(1 0 0)"></span>';
                document.body.appendChild(host);
                return [...host.querySelectorAll('.mc-event, span')].map((x) => getComputedStyle(x).color);
            }
            """);

        Assert.Equal([colors[2], colors[3]], colors[..2]);
    }

    [Fact]
    public async Task TheDragPreviewHasTheTextColorOfTheItem()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        await lunch.EvaluateAsync("element => { element.scrollIntoView({ block: 'center' }); element.style.setProperty('--mc-color', '#f6bf26'); }");
        var box = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y + 30, new() { Steps = 5 });
        await Expect(page.Locator(".mc-preview").First).ToBeVisibleAsync();
        var colors = await lunch.EvaluateAsync<string[]>(
            """
            element => {
                const dark = document.createElement('span');
                dark.style.color = 'oklch(0.38 0 0)';
                document.body.appendChild(dark);
                return [getComputedStyle(document.querySelector('.mc-preview')).color, getComputedStyle(element).color, getComputedStyle(dark).color];
            }
            """);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        Assert.Equal([colors[2], colors[2]], colors[..2]);
    }

    [Fact]
    public async Task CallsThatFailLeaveNoUnhandledRejections()
    {
        var sample = await OpenAsync("server");
        await sample.ShowAsync("週");
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToBeVisibleAsync();
        await sample.RejectCallsAsync("OnItemClickAsync", "OnSelectAsync");

        await lunch.ClickAsync();
        await lunch.PressAsync("Enter");
        await sample.Calendar.Locator(".mc-allday-cell").First.ClickAsync();
        await sample.Calendar.Locator(".mc-column").First.ClickAsync();

        Assert.Equal(0, await sample.UnhandledRejectionsAsync(4));
    }

    [Fact]
    public async Task AMonthTitleOfTheYearOpensTheMonthWithEnter()
    {
        var sample = await OpenAsync("server");
        await sample.ShowAsync("年");
        var title = sample.Calendar.Locator(".mc-year-title").Nth(2);
        await Expect(title).ToHaveTextAsync("3月");

        await title.FocusAsync();
        await sample.Page.Keyboard.PressAsync("Enter");

        await Expect(sample.Calendar.Locator(".mc-year")).ToHaveCountAsync(0);
        await Expect(sample.Calendar.Locator(".mc-month .mc-cell[data-date$='-03-15']")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task WorkingHoursOfTheExampleShadeTheWeekdays()
    {
        var sample = await OpenAsync("server");
        await sample.ShowAsync("週");
        var work = sample.Calendar.Locator(".mc-column.mc-work");
        await Expect(work).ToHaveCountAsync(0);

        await sample.Page.Locator("select[aria-label='勤務時間']").SelectOptionAsync("1");

        await Expect(work).Not.ToHaveCountAsync(0);
        await Expect(work.First).ToHaveCSSAsync("background-image", new Regex(@"37\.5%.*75%"));
    }

    [Fact]
    public async Task KeysWhoseCallsFailLeaveNoUnhandledRejections()
    {
        var sample = await OpenAsync("server");
        await sample.RejectCallsAsync("OnDayClickAsync", "OnYearFocus", "OnSelectDateAsync", "OnFocusDateAsync");
        await sample.ShowAsync("年");
        var day = sample.Calendar.Locator(".mc-year-day[data-date$='-06-15']");
        await Expect(day).ToBeVisibleAsync();

        await day.FocusAsync();
        await sample.Page.Keyboard.PressAsync("ArrowRight");
        await sample.Page.Keyboard.PressAsync("Enter");
        await sample.Page.Locator(".mussel-mini-month td[tabindex='0']").First.FocusAsync();
        await sample.Page.Keyboard.PressAsync("ArrowRight");
        await sample.Page.Keyboard.PressAsync("Enter");

        Assert.Equal(0, await sample.UnhandledRejectionsAsync(4));
    }

    [Fact]
    public async Task KeysOnAnItemWhoseMoveIsUnansweredDoNotReachTheBrowser()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("月");
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToBeVisibleAsync();
        await sample.HoldCallsAsync("OnStepAsync", "OnItemClickAsync");
        await page.EvaluateAsync("() => { window.keys = []; window.addEventListener('keydown', (e) => { if (e.key !== 'Alt') { window.keys.push(e.defaultPrevented); } }); }");

        await lunch.PressAsync("Alt+ArrowLeft");
        await lunch.PressAsync("Alt+ArrowLeft");
        await lunch.PressAsync("Space");
        var keys = await page.EvaluateAsync<bool[]>("() => window.keys");
        var held = await page.EvaluateAsync<string[]>("() => window.held");

        Assert.Equal([true, true, true], keys);
        Assert.Equal(["OnStepAsync", "OnItemClickAsync"], held);
    }

    [Fact]
    public async Task AMoveWithoutAnAnswerStopsWaitingAfterTheLimit()
    {
        var sample = await OpenAsync("wasm", clock: true);
        var page = sample.Page;
        await sample.ShowAsync("月");
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToBeVisibleAsync();
        await sample.HoldCallsAsync("OnStepAsync");

        await lunch.PressAsync("Alt+ArrowLeft");
        await lunch.PressAsync("Alt+ArrowLeft");
        var waiting = await page.EvaluateAsync<int>("() => window.held.length");
        await page.Clock.FastForwardAsync(60_000);
        await lunch.PressAsync("Alt+ArrowLeft");
        var after = await page.EvaluateAsync<int>("() => window.held.length");

        Assert.Equal(1, waiting);
        Assert.Equal(2, after);
    }

    [Fact]
    public async Task AMoveOnTheTimeGridKeepsItsPreviewOverTheNextMinuteUntilItsAnswer()
    {
        var sample = await OpenAsync("wasm", clock: true);
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        await lunch.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
        var hour = await sample.Calendar.Locator(".mc-column").First.EvaluateAsync<float>("column => column.getBoundingClientRect().height / 24");
        var box = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
        await sample.HoldCallsAsync("OnMoveAsync");
        var minute = await sample.PauseBeforeTheNextMinuteAsync();

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y + hour, new() { Steps = 5 });
        await page.Mouse.UpAsync();
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.held.length"));
        var preview = await sample.Previews.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        await sample.PassTheMinuteAsync(minute);

        Assert.Equal(1, await sample.Previews.CountAsync());
        var after = await sample.Previews.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        Assert.InRange(after.Y, preview.Y - 1, preview.Y + 1);
        await Expect(lunch).ToHaveClassAsync(new Regex(@"\bmc-dragging\b"));
    }

    [Fact]
    public async Task HiddenWeekendsLeaveTheirColumnsAndTheKeysStepOverThem()
    {
        var sample = await OpenAsync("server");
        await sample.Page.GetByLabel("週末").SelectOptionAsync("1");
        await sample.ShowAsync("週");
        var columns = sample.Calendar.Locator(".mc-column");
        await Expect(columns).ToHaveCountAsync(5);
        await Expect(sample.Item("誕生日")).ToHaveCountAsync(0);
        var wednesday = DateOnly.ParseExact(await columns.Nth(2).GetAttributeAsync("data-date") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        await sample.Calendar.Locator(".mc-day-head .mc-date").Nth(2).ClickAsync();
        await sample.ShowAsync("4日");
        await Expect(columns).ToHaveCountAsync(4);
        var night = sample.Item("夜間作業").First;

        await night.PressAsync("Alt+ArrowRight");
        await Expect(night).ToHaveAttributeAsync("data-start", wednesday.AddDays(2).ToString("yyyy-MM-dd'T22:00:00'", CultureInfo.InvariantCulture));
        await night.PressAsync("Alt+ArrowRight");

        await Expect(night).ToHaveAttributeAsync("data-start", wednesday.AddDays(5).ToString("yyyy-MM-dd'T22:00:00'", CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task MonthLanesWithoutAnAnswerAreSentAgainAfterTheLimit()
    {
        var sample = await OpenAsync("wasm", clock: true);
        var page = sample.Page;
        await sample.ShowAsync("月");
        await Expect(sample.Item("ランチ").First).ToBeVisibleAsync();
        await sample.HoldCallsAsync("OnMonthLanes");

        await page.SetViewportSizeAsync(1280, 600);
        await page.WaitForFunctionAsync("() => window.held.length > 0");
        var sent = await page.EvaluateAsync<int>("() => window.held.length");
        await page.Clock.FastForwardAsync(60_000);
        var again = await page.EvaluateAsync<int>("() => window.held.length");

        Assert.True(again > sent);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheRootsLoseTheirMarkWhenTheirScriptsAreDisposed(string mode)
    {
        var sample = await OpenAsync(mode);
        var count = await sample.Page.EvaluateAsync<int>(
            """
            () => {
                window.lostMarks = 0;
                const roots = document.querySelectorAll('.mussel-calendar, .mussel-mini-month');
                for (const root of roots) {
                    new MutationObserver(() => {
                        if (!root.hasAttribute('data-attached')) {
                            window.lostMarks++;
                        }
                    }).observe(root, { attributes: true, attributeFilter: ['data-attached'] });
                }
                return roots.length;
            }
            """);

        await sample.Page.Locator(".page-switch a[href='date']").ClickAsync();

        Assert.Equal(2, count);
        await sample.Page.WaitForFunctionAsync("count => window.lostMarks === count", count);
    }

    [Fact]
    public async Task RenderModeSwitchKeepsThePage()
    {
        var sample = opened = await app.OpenAsync("date", "server");
        var active = sample.Page.Locator(".mode-switch a.active");
        await Expect(active).ToHaveTextAsync("Server");

        await sample.Page.Locator(".mode-switch").GetByText("WebAssembly").ClickAsync();
        await Expect(active).ToHaveTextAsync("WebAssembly");
        await Expect(sample.Page.Locator(".page-switch a.active")).ToHaveTextAsync("日付の選択");
        await sample.WaitForCalendarAsync();
        Assert.EndsWith("/date", sample.Page.Url, StringComparison.Ordinal);

        var day = sample.Page.Locator(".mussel-mini-month").First.Locator("td.mm-day:not(.mm-outside):not([aria-selected])").First;
        var date = await day.GetAttributeAsync("data-date");
        await day.ClickAsync();
        await Expect(sample.Page.Locator($".mussel-mini-month td[data-date='{date}']").First).ToHaveAttributeAsync("aria-selected", "true");

        await sample.Page.Locator(".page-switch").GetByText("カレンダー").ClickAsync();
        await Expect(sample.Page.Locator(".mode-switch a").First).ToHaveAttributeAsync("href", new Regex("redirect=%2F$"));
        await Expect(active).ToHaveTextAsync("WebAssembly");
        await sample.Page.Locator(".mode-switch").GetByText("Server").ClickAsync();
        await Expect(active).ToHaveTextAsync("Server");
        Assert.Equal(app.BaseAddress, sample.Page.Url);
    }

    [Fact]
    public async Task OnANarrowScreenThePageButtonsTakeTheSecondRowOfTheTopBar()
    {
        var sample = opened = await app.OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var bar = page.Locator(".layout-bar");
        var title = page.Locator(".layout-title");
        var pages = page.Locator(".page-switch");
        var mode = page.Locator(".mode-switch");

        await page.SetViewportSizeAsync(721, 860);
        var wideTitle = await title.BoundingBoxAsync() ?? throw new InvalidOperationException("The title is not shown.");
        var widePages = await pages.BoundingBoxAsync() ?? throw new InvalidOperationException("The pages are not shown.");
        Assert.True(widePages.Y < wideTitle.Y + wideTitle.Height);

        foreach (var width in new[] { 720, 412, 393 })
        {
            await page.SetViewportSizeAsync(width, 860);
            Assert.True(await bar.EvaluateAsync<bool>("(element) => element.scrollWidth <= element.clientWidth"));
            var heights = await page.Locator(".layout-bar .page, .layout-bar .mode").EvaluateAllAsync<double[]>("(elements) => elements.map((element) => Math.round(element.getBoundingClientRect().height))");
            Assert.Single(heights.Distinct());
            var narrowTitle = await title.BoundingBoxAsync() ?? throw new InvalidOperationException("The title is not shown.");
            var narrowPages = await pages.BoundingBoxAsync() ?? throw new InvalidOperationException("The pages are not shown.");
            var narrowMode = await mode.BoundingBoxAsync() ?? throw new InvalidOperationException("The switch is not shown.");
            var box = await bar.BoundingBoxAsync() ?? throw new InvalidOperationException("The bar is not shown.");
            Assert.True(narrowMode.Y < narrowTitle.Y + narrowTitle.Height);
            Assert.InRange(narrowMode.X + narrowMode.Width, box.X + box.Width - 17, box.X + box.Width - 15);
            Assert.InRange(narrowPages.Y - (narrowMode.Y + narrowMode.Height), 7, 9);
        }
    }

    [Fact]
    public async Task WhenTheFirstRowOfTheTopBarIsFullTheModeSwitchTakesTheRightOfTheSecondRow()
    {
        var sample = opened = await app.OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var bar = page.Locator(".layout-bar");

        await page.SetViewportSizeAsync(360, 860);
        Assert.True(await bar.EvaluateAsync<bool>("(element) => element.scrollWidth <= element.clientWidth"));
        var title = await page.Locator(".layout-title").BoundingBoxAsync() ?? throw new InvalidOperationException("The title is not shown.");
        var pages = await page.Locator(".page-switch").BoundingBoxAsync() ?? throw new InvalidOperationException("The pages are not shown.");
        var mode = await page.Locator(".mode-switch").BoundingBoxAsync() ?? throw new InvalidOperationException("The switch is not shown.");
        var box = await bar.BoundingBoxAsync() ?? throw new InvalidOperationException("The bar is not shown.");
        Assert.True(mode.Y >= title.Y + title.Height);
        Assert.InRange(mode.X + mode.Width, box.X + box.Width - 17, box.X + box.Width - 15);
        Assert.InRange(pages.Y - (mode.Y + mode.Height), 7, 9);
    }

    [Fact]
    public async Task OnANarrowScreenTheViewSwitchKeepsEachLabelOnOneLine()
    {
        var sample = opened = await app.OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var group = page.Locator(".mud-toggle-group");
        var items = group.Locator(".mud-toggle-item");
        const string sizes = "(elements) => elements.map((element) => [element.getBoundingClientRect().width, element.getBoundingClientRect().height])";

        await page.SetViewportSizeAsync(1280, 860);
        var wide = await items.EvaluateAllAsync<double[][]>(sizes);
        Assert.Equal(7, wide.Length);
        Assert.InRange(wide.Max(x => x[0]) - wide.Min(x => x[0]), 0, 1);

        foreach (var width in new[] { 412, 360 })
        {
            await page.SetViewportSizeAsync(width, 860);
            var narrow = await items.EvaluateAllAsync<double[][]>(sizes);
            Assert.InRange(narrow.Max(x => x[1]), wide[0][1] - 1, wide[0][1] + 1);
            Assert.True(await group.EvaluateAsync<bool>("(element) => element.scrollWidth <= element.clientWidth"));
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task PagesArePrerendered(string mode)
    {
        var sample = opened = await app.OpenBlankAsync(javaScriptEnabled: false);

        await sample.Page.GotoAsync($"{app.BaseAddress}render-mode/{mode}?redirect=%2F");
        await Expect(sample.Page.Locator(".page-switch a.active")).ToHaveTextAsync("カレンダー");
        await Expect(sample.Item("ランチ").First).ToBeVisibleAsync();
        await Expect(sample.Page.Locator(".mussel-mini-month td[aria-current='date']").First).ToBeVisibleAsync();
        await Expect(sample.Page.Locator("[data-attached]")).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mode-switch a.active")).ToHaveTextAsync(mode == "wasm" ? "WebAssembly" : "Server");
    }

    [Fact]
    public async Task UnknownAddressShowsTheNotFoundPage()
    {
        var sample = opened = await app.OpenBlankAsync();

        var response = await sample.Page.GotoAsync($"{app.BaseAddress}no-such-page");
        Assert.Equal(404, response?.Status);
        await Expect(sample.Page.Locator("h1")).ToHaveTextAsync("見つかりません");
        await Expect(sample.Page.Locator(".page-switch")).ToHaveCountAsync(0);

        await sample.Page.GetByRole(AriaRole.Link, new() { Name = "ホーム" }).ClickAsync();
        await sample.WaitForCalendarAsync();
    }

    [Fact]
    public async Task TheErrorPageOpens()
    {
        var sample = opened = await app.OpenBlankAsync();

        var response = await sample.Page.GotoAsync($"{app.BaseAddress}error");
        Assert.Equal(200, response?.Status);
        await Expect(sample.Page.Locator("h1")).ToHaveTextAsync("エラー");
    }

    [Fact]
    public async Task RedirectsOutsideTheAppGoHome()
    {
        var sample = opened = await app.OpenBlankAsync();

        var response = await sample.Page.GotoAsync($"{app.BaseAddress}render-mode/server?redirect=%2F%5Cexample.com");
        Assert.Equal(200, response?.Status);
        Assert.Equal(app.BaseAddress, sample.Page.Url);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task CalendarsSideBySideSplitEachDayIntoTheirColumns(string mode)
    {
        var sample = await OpenSideBySideAsync(mode);
        var heads = sample.Calendar.Locator(".mc-resource-head");
        var meeting = sample.Item("打ち合わせ");
        await Expect(heads).ToHaveCountAsync(21);
        await Expect(heads.Nth(0)).ToHaveTextAsync("仕事");
        await Expect(heads.Nth(1)).ToHaveTextAsync("個人");
        await Expect(heads.Nth(2)).ToHaveTextAsync("祝日");
        await Expect(meeting).ToHaveCountAsync(2);
        await Expect(meeting.Nth(0)).ToHaveAttributeAsync("data-resource", "仕事");
        await Expect(meeting.Nth(1)).ToHaveAttributeAsync("data-resource", "個人");

        await sample.Page.GetByLabel("個人").UncheckAsync();

        await Expect(heads).ToHaveCountAsync(14);
        await Expect(meeting).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AnItemDraggedToAnotherCalendarMovesThere(string mode)
    {
        var sample = await OpenSideBySideAsync(mode);
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToHaveAttributeAsync("data-resource", "個人");
        var start = await lunch.GetAttributeAsync("data-start") ?? string.Empty;
        var date = await lunch.EvaluateAsync<string>("element => element.closest('.mc-column').dataset.date");

        await DragAsync(sample, lunch, sample.Calendar.Locator($".mc-column[data-date='{date}'][data-resource='仕事']"), 8);

        await Expect(lunch).ToHaveAttributeAsync("data-resource", "仕事");
        await Expect(lunch).ToHaveAttributeAsync("data-start", start);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AnAllDayItemDraggedToAnotherCalendarMovesThere(string mode)
    {
        var sample = await OpenSideBySideAsync(mode);
        var birthday = sample.Item("誕生日").First;
        await Expect(birthday).ToHaveAttributeAsync("data-resource", "個人");
        var first = await birthday.GetAttributeAsync("data-first") ?? string.Empty;

        await DragAsync(sample, birthday, sample.Calendar.Locator($".mc-allday-cell[data-date='{first}'][data-resource='仕事']"), 10);

        await Expect(birthday).ToHaveAttributeAsync("data-resource", "仕事");
        await Expect(birthday).ToHaveAttributeAsync("data-first", first);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AltShiftArrowsMoveAnItemToTheNextCalendar(string mode)
    {
        var sample = await OpenSideBySideAsync(mode);
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToHaveAttributeAsync("data-resource", "個人");

        await lunch.PressAsync("Alt+Shift+ArrowLeft");
        await Expect(lunch).ToHaveAttributeAsync("data-resource", "仕事");
        await Expect(sample.Calendar.Locator(".mc-event:focus")).ToHaveAttributeAsync("data-resource", "仕事");
        await lunch.PressAsync("Alt+Shift+ArrowLeft");
        await lunch.PressAsync("Alt+Shift+ArrowRight");

        await Expect(lunch).ToHaveAttributeAsync("data-resource", "個人");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ARangeInACalendarColumnChoosesThatCalendar(string mode)
    {
        var sample = await OpenSideBySideAsync(mode);
        var page = sample.Page;
        var lunch = sample.Item("ランチ").First;
        await Expect(lunch).ToBeVisibleAsync();
        var date = await lunch.EvaluateAsync<string>("element => element.closest('.mc-column').dataset.date");
        var column = await sample.Calendar.Locator($".mc-column[data-date='{date}'][data-resource='個人']").BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        var item = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");

        await page.Mouse.ClickAsync(column.X + (column.Width / 2), item.Y + item.Height + 60);

        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "個人" })).ToBeCheckedAsync();
    }

    [Fact]
    public async Task ADraftGoesToTheFirstShownCalendarThatIsNotReadOnlyAndOffersOnlyThose()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var cell = sample.Calendar.Locator(".mc-allday-cell").First;
        await Expect(cell).ToBeVisibleAsync();
        var choices = page.Locator("input[name='draft-calendar']");
        var title = page.GetByLabel("タイトルを追加");
        var save = page.GetByRole(AriaRole.Button, new() { Name = "保存", Exact = true });

        await page.GetByRole(AriaRole.Checkbox, new() { Name = "仕事", Exact = true }).UncheckAsync();
        await cell.ClickAsync();
        await Expect(choices).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "個人", Exact = true })).ToBeCheckedAsync();
        await title.FillAsync("下書きの予定");
        await save.ClickAsync();
        await Expect(sample.Item("下書きの予定")).ToHaveAttributeAsync("style", new Regex("--mc-color: #56A64B;"));

        await page.GetByRole(AriaRole.Checkbox, new() { Name = "個人", Exact = true }).UncheckAsync();
        await cell.ClickAsync();
        await Expect(title).ToBeVisibleAsync();
        await Expect(choices).ToHaveCountAsync(0);
        await title.FillAsync("入れる所のない予定");
        await save.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "キャンセル", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "仕事", Exact = true }).CheckAsync();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "個人", Exact = true }).CheckAsync();

        await Expect(sample.Item("下書きの予定")).ToHaveCountAsync(1);
        await Expect(sample.Item("入れる所のない予定")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DragsThatEndWhereTheyBeganOrThatTheAppRefusesLeaveTheItemsAsTheyWere(string mode)
    {
        var sample = await OpenSideBySideAsync(mode);
        var page = sample.Page;
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        var birthday = sample.Calendar.Locator(".mc-allday .mc-bar", new() { HasText = "誕生日" }).First;
        await Expect(lunch).ToHaveAttributeAsync("data-resource", "個人");
        await Expect(birthday).ToHaveAttributeAsync("data-resource", "個人");
        var date = await lunch.EvaluateAsync<string>("element => element.closest('.mc-column').dataset.date");
        var first = await birthday.GetAttributeAsync("data-first") ?? string.Empty;
        var holiday = sample.Calendar.Locator($".mc-column[data-date='{date}'][data-resource='祝日']");
        var hour = await holiday.EvaluateAsync<float>("column => column.getBoundingClientRect().height / 24");
        var looks = await LooksOfItemsAsync(sample);
        await sample.CountCallsAsync("OnMoveAsync", "OnShiftAsync", "OnDropAsync");

        var box = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + 8);
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y + (2 * hour), new() { Steps = 5 });
        await page.Mouse.MoveAsync(x, y, new() { Steps = 5 });
        await page.Mouse.UpAsync();
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.sent.length"));
        Assert.Equal(looks, await LooksOfItemsAsync(sample));

        await DragAsync(sample, lunch, holiday, 8);
        await page.WaitForFunctionAsync("() => window.answered === 1");
        Assert.Equal(looks, await LooksOfItemsAsync(sample));

        await DragAsync(sample, birthday, sample.Calendar.Locator($".mc-allday-cell[data-date='{first}'][data-resource='祝日']"), 10);
        await page.WaitForFunctionAsync("() => window.answered === 2");
        Assert.Equal(looks, await LooksOfItemsAsync(sample));

        var column = await holiday.BoundingBoxAsync() ?? throw new InvalidOperationException("The column is not shown.");
        await sample.DropAsync(sample.Source("資料の作成"), column.X + (column.Width / 2), y + (2 * hour));
        await page.WaitForFunctionAsync("() => window.answered === 3");
        Assert.Equal(looks, await LooksOfItemsAsync(sample));
        Assert.Equal(0, await sample.Ghost.CountAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AMovedItemEndsWhereTheAppPutsItEvenWhereItWas(string mode)
    {
        var sample = await OpenAsync(mode);
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        var start = DateTime.ParseExact(await lunch.GetAttributeAsync("data-start") ?? string.Empty, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        string[] starts = [start.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture), start.AddHours(3).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)];
        var hour = await sample.Calendar.Locator(".mc-column").First.EvaluateAsync<float>("column => column.getBoundingClientRect().height / 24");
        var looks = await LooksOfItemsAsync(sample);
        const string top = "element => element.getBoundingClientRect().top - element.parentElement.getBoundingClientRect().top";
        var before = await lunch.EvaluateAsync<double>(top);
        await page.EvaluateAsync(
            """
            (starts) => {
                const proto = DotNet.DotNetObject.prototype;
                const invoke = proto.invokeMethodAsync;
                window.answered = 0;
                proto.invokeMethodAsync = function (name, ...args) {
                    if (name !== 'OnMoveAsync') {
                        return invoke.call(this, name, ...args);
                    }
                    args[1] = starts.shift();
                    return invoke.call(this, name, ...args).finally(() => { window.answered++; });
                };
            }
            """,
            starts);

        await DragDownAsync(page, lunch, hour);
        await page.WaitForFunctionAsync("() => window.answered === 1");
        Assert.Equal(looks, await LooksOfItemsAsync(sample));

        await DragDownAsync(page, lunch, hour);
        await page.WaitForFunctionAsync("() => window.answered === 2");
        await Expect(lunch).ToHaveAttributeAsync("data-start", starts[1]);
        Assert.InRange(await lunch.EvaluateAsync<double>(top), before + (3 * hour) - 1, before + (3 * hour) + 1);
        Assert.Equal(0, await sample.Previews.CountAsync());
        await Expect(sample.Calendar.Locator(".mc-dragging")).ToHaveCountAsync(0);
    }

    private static async Task DragAsync(SamplePage sample, ILocator item, ILocator target, float offset)
    {
        var page = sample.Page;
        var from = await item.BoundingBoxAsync().ConfigureAwait(true) ?? throw new InvalidOperationException("The item is not shown.");
        var to = await target.BoundingBoxAsync().ConfigureAwait(true) ?? throw new InvalidOperationException("The target is not shown.");
        var y = from.Y + offset;
        await page.Mouse.MoveAsync(from.X + (from.Width / 2), y).ConfigureAwait(true);
        await page.Mouse.DownAsync().ConfigureAwait(true);
        await page.Mouse.MoveAsync(to.X + (to.Width / 2), y, new() { Steps = 5 }).ConfigureAwait(true);
        await page.Mouse.UpAsync().ConfigureAwait(true);
    }

    private static async Task<(float X, float Y, double ScrollTop)> EmptyPlaceNearTheEdgeAsync(SamplePage sample, bool top)
    {
        await sample.ShowAsync("週").ConfigureAwait(true);
        await Expect(sample.Calendar.Locator(".mc-column").First).ToBeVisibleAsync().ConfigureAwait(true);
        var place = await sample.Calendar.Locator(".mc-body").EvaluateAsync<double[]>(
            """
            (body, top) => {
                body.scrollTop = 8 * (body.querySelector('.mc-column').getBoundingClientRect().height / 24);
                const rect = body.getBoundingClientRect();
                const y = top ? rect.top + 10 : rect.bottom - 10;
                for (const column of body.querySelectorAll('.mc-column')) {
                    const box = column.getBoundingClientRect();
                    const x = box.left + (box.width / 2);
                    const hit = document.elementFromPoint(x, y);
                    if (hit && column.contains(hit) && !hit.closest('.mc-event')) {
                        return [x, y, body.scrollTop];
                    }
                }
                return [];
            }
            """,
            top).ConfigureAwait(true);
        return place is [var x, var y, var scrolled] ? ((float)x, (float)y, scrolled) : throw new InvalidOperationException("No empty place is near the edge.");
    }

    private static async Task DragDownAsync(IPage page, ILocator item, float distance)
    {
        var box = await item.BoundingBoxAsync().ConfigureAwait(true) ?? throw new InvalidOperationException("The item is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
        await page.Mouse.MoveAsync(x, y).ConfigureAwait(true);
        await page.Mouse.DownAsync().ConfigureAwait(true);
        await page.Mouse.MoveAsync(x, y + distance, new() { Steps = 5 }).ConfigureAwait(true);
        await page.Mouse.UpAsync().ConfigureAwait(true);
    }

    private static Task<string[]> LooksOfItemsAsync(SamplePage sample) =>
        sample.Page.EvaluateAsync<string[]>(
            """
            () => {
                const round = (value) => Math.round(value * 10) / 10;
                const items = [...document.querySelectorAll('.mussel-calendar [data-id]')].map((element) => {
                    const box = element.getBoundingClientRect();
                    const parent = element.parentElement.getBoundingClientRect();
                    return [element.dataset.id, element.dataset.resource, element.className, element.getAttribute('style'), round(box.left - parent.left), round(box.top - parent.top), round(box.width), round(box.height)].join(' ');
                });
                const previews = [...document.querySelectorAll('.mc-preview')].filter((element) => getComputedStyle(element).display !== 'none').length;
                return [...items, `previews ${previews}`];
            }
            """);

    private async Task<SamplePage> OpenSideBySideAsync(string mode)
    {
        var sample = await OpenAsync(mode).ConfigureAwait(true);
        await sample.Page.GetByLabel("カレンダーの並べ方").SelectOptionAsync("1").ConfigureAwait(true);
        await sample.ShowAsync("週").ConfigureAwait(true);
        await Expect(sample.Calendar.Locator(".mc-resource-head").First).ToBeVisibleAsync().ConfigureAwait(true);
        return sample;
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task WeekNumbersSitLeftOfTheRowsAndHomeStillReachesTheFirstDay(string mode)
    {
        var sample = await OpenAsync(mode);
        await sample.Page.Locator("select[aria-label='週番号']").SelectOptionAsync("1");
        await sample.ShowAsync("月");

        var numbers = sample.Calendar.Locator(".mc-week-number");
        await Expect(numbers.First).ToBeVisibleAsync();
        Assert.Equal(await sample.Calendar.Locator(".mc-week").CountAsync(), await numbers.CountAsync());
        var cells = sample.Calendar.Locator(".mc-week").First.Locator(".mc-month-cell");
        var number = (await numbers.First.BoundingBoxAsync())!;
        var first = (await cells.First.BoundingBoxAsync())!;
        Assert.True(number.X + number.Width <= first.X + 1);
        var heads = sample.Calendar.Locator(".mc-month-head .mc-weekday");
        for (var i = 0; i < 7; i++)
        {
            var head = (await heads.Nth(i).BoundingBoxAsync())!;
            var cell = (await cells.Nth(i).BoundingBoxAsync())!;
            Assert.Equal(head.X + (head.Width / 2), cell.X + (cell.Width / 2), 1.5);
        }

        var row = sample.Page.Locator(".mussel-mini-month tbody tr").Nth(2);
        await Expect(row.Locator("th.mm-week-number")).ToHaveCountAsync(1);
        await row.Locator("td.mm-day").Nth(3).ClickAsync();
        await sample.Page.Keyboard.PressAsync("Home");
        await Expect(row.Locator("td.mm-day").First).ToBeFocusedAsync();
        await sample.Page.Keyboard.PressAsync("End");
        await Expect(row.Locator("td.mm-day").Nth(6)).ToBeFocusedAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ResponsesAreDrawnAsOutlinesStripesAndStrikes(string mode)
    {
        var sample = await OpenAsync(mode);
        await sample.ShowAsync("週");
        var waiting = sample.Calendar.Locator(".mc-event", new() { HasText = "設計レビュー" });
        var trip = sample.Calendar.Locator(".mc-allday .mc-bar", new() { HasText = "出張" });
        await Expect(waiting).ToHaveAttributeAsync("data-response", "needs-action");
        await Expect(sample.Calendar.Locator(".mc-event", new() { HasText = "1on1" })).ToHaveAttributeAsync("data-response", "tentative");
        await Expect(sample.Calendar.Locator(".mc-event", new() { HasText = "朝会" })).ToHaveAttributeAsync("data-response", "declined");
        await Expect(trip).ToHaveAttributeAsync("data-response", "tentative");

        var looks = await sample.Calendar.EvaluateAsync<string[]>(
            """
            root => {
                const style = (selector) => getComputedStyle(root.querySelector(selector));
                const muted = document.createElement('span');
                muted.style.color = 'var(--mussel-calendar-muted)';
                root.appendChild(muted);
                const waiting = style(".mc-event[data-response='needs-action']");
                const declined = style(".mc-event[data-response='declined']");
                const looks = [
                    getComputedStyle(root).backgroundColor, waiting.backgroundColor, waiting.boxShadow,
                    style(".mc-event[data-response='tentative']").backgroundImage, style(".mc-allday .mc-bar[data-response='tentative']").backgroundImage,
                    declined.textDecorationLine, declined.color, getComputedStyle(muted).color];
                muted.remove();
                return looks;
            }
            """);
        Assert.Equal(looks[0], looks[1]);
        Assert.Contains(" 1px 0px 0px 0px inset", looks[2], StringComparison.Ordinal);
        Assert.Contains("-1px 0px 0px 0px inset", looks[2], StringComparison.Ordinal);
        Assert.StartsWith("repeating-linear-gradient", looks[3], StringComparison.Ordinal);
        Assert.StartsWith("repeating-linear-gradient", looks[4], StringComparison.Ordinal);
        Assert.Equal("line-through", looks[5]);
        Assert.Equal(looks[7], looks[6]);

        const string contrast =
            """
            element => {
                const luminance = (color) => {
                    const context = document.createElement('canvas').getContext('2d');
                    context.fillStyle = color;
                    context.fillRect(0, 0, 1, 1);
                    const [r, g, b] = [...context.getImageData(0, 0, 1, 1).data].slice(0, 3).map((v) => ((v / 255) <= 0.04045 ? (v / 255) / 12.92 : Math.pow(((v / 255) + 0.055) / 1.055, 2.4)));
                    return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
                };
                element.style.setProperty('--mc-color', '#f6bf26');
                const style = getComputedStyle(element);
                const [light, dark] = [luminance(style.color), luminance(style.backgroundColor)].sort((a, b) => b - a);
                return (light + 0.05) / (dark + 0.05);
            }
            """;
        Assert.True(await waiting.EvaluateAsync<double>(contrast) >= 4.5);
        await sample.Page.GetByRole(AriaRole.Button, new() { Name = "ダークモード" }).ClickAsync();
        await sample.Page.WaitForFunctionAsync("() => document.querySelector('.mussel-dark') !== null");
        Assert.True(await waiting.EvaluateAsync<double>(contrast) >= 4.5);

        var first = DateOnly.ParseExact(await trip.GetAttributeAsync("data-first") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        await sample.Page.Locator($".mussel-mini-month td[data-date='{first.AddDays(-2):yyyy-MM-dd}']").ClickAsync();
        await sample.ShowAsync("スケジュール");
        await Expect(sample.Calendar.Locator(".mc-schedule-item[data-response='needs-action']")).ToBeVisibleAsync();
        var dots = await sample.Calendar.EvaluateAsync<string[]>(
            """
            root => {
                const dot = (response) => getComputedStyle(root.querySelector(`.mc-schedule-item[data-response='${response}'] .mc-dot`));
                return [dot('needs-action').backgroundColor, dot('needs-action').boxShadow, dot('declined').backgroundColor, dot('tentative').backgroundImage];
            }
            """);
        Assert.Equal("rgba(0, 0, 0, 0)", dots[0]);
        Assert.Contains("inset", dots[1], StringComparison.Ordinal);
        Assert.Equal("rgba(0, 0, 0, 0)", dots[2]);
        Assert.StartsWith("repeating-linear-gradient", dots[3], StringComparison.Ordinal);

        await sample.Page.Locator($".mussel-mini-month td[data-date='{first.AddDays(1):yyyy-MM-dd}']").ClickAsync();
        await sample.ShowAsync("日");
        var middle = sample.Calendar.Locator(".mc-allday .mc-bar.mc-continues-left.mc-continues-right[data-response='tentative']");
        await Expect(middle).ToBeVisibleAsync();
        var shadow = await middle.EvaluateAsync<string>("element => getComputedStyle(element).boxShadow");
        Assert.Contains("0px 1px 0px 0px inset", shadow, StringComparison.Ordinal);
        Assert.DoesNotContain(" 1px 0px 0px 0px inset", shadow, StringComparison.Ordinal);
        Assert.DoesNotContain("-1px 0px 0px 0px inset", shadow, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDragPreviewKeepsTheLookOfTheResponse()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var looks = new List<string[]>();
        foreach (var title in new[] { "朝会", "1on1", "定例会議" })
        {
            var item = sample.Calendar.Locator(".mc-event", new() { HasText = title }).First;
            await Expect(item).ToBeVisibleAsync();
            await item.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
            var box = await item.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
            var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
            await page.Mouse.MoveAsync(x, y);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(x, y + 30, new() { Steps = 5 });
            var preview = page.Locator(".mc-preview").First;
            await Expect(preview).ToBeVisibleAsync();
            looks.Add(await preview.EvaluateAsync<string[]>("element => { const style = getComputedStyle(element); return [style.backgroundImage, style.boxShadow, style.textDecorationLine]; }"));
            await page.Keyboard.PressAsync("Escape");
            await page.Mouse.UpAsync();
        }

        Assert.Equal("line-through", looks[0][2]);
        Assert.Contains("inset", looks[0][1], StringComparison.Ordinal);
        Assert.StartsWith("repeating-linear-gradient", looks[1][0], StringComparison.Ordinal);
        Assert.Equal("none", looks[1][2]);
        Assert.Equal("none", looks[2][0]);
        Assert.DoesNotContain("inset", looks[2][1], StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task MarksAtTheEdgesOfTheTimeGridCountTheHiddenItemsAndRevealTheNearest(string mode)
    {
        var sample = await OpenAsync(mode);
        var page = sample.Page;
        await page.Locator("select[aria-label='表示範囲外の予定']").SelectOptionAsync("1");
        await sample.ShowAsync("週");
        var night = sample.Calendar.Locator(".mc-event", new() { HasText = "夜間作業" }).First;
        await Expect(night).ToBeVisibleAsync();
        var thursday = DateOnly.ParseExact((await night.GetAttributeAsync("data-start"))![..10], "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var column = $".mc-column[data-date='{thursday:yyyy-MM-dd}']";
        var next = $".mc-column[data-date='{thursday.AddDays(1):yyyy-MM-dd}']";
        var body = sample.Calendar.Locator(".mc-body");
        var down = sample.Calendar.Locator($"{column} > .mc-mark-down");
        var up = sample.Calendar.Locator($"{next} > .mc-mark-up");

        await body.EvaluateAsync("body => { body.scrollTop = 0; }");
        await Expect(down).ToHaveAttributeAsync("data-count", "2");
        await Expect(down).ToBeVisibleAsync();
        await Expect(sample.Calendar.Locator($"{column} > .mc-mark-up")).ToBeHiddenAsync();
        await page.GetByLabel("個人").UncheckAsync();
        await Expect(down).ToHaveAttributeAsync("data-count", "1");
        await page.GetByLabel("個人").CheckAsync();
        await Expect(down).ToHaveAttributeAsync("data-count", "2");

        await down.ClickAsync();
        await Expect(down).ToHaveAttributeAsync("data-count", "1");
        await body.EvaluateAsync(
            """
            body => new Promise((resolve) => {
                let last = body.scrollTop;
                let still = 0;
                const check = () => {
                    still = body.scrollTop === last ? still + 1 : 0;
                    last = body.scrollTop;
                    if (still >= 10) {
                        resolve();
                    } else {
                        requestAnimationFrame(check);
                    }
                };
                requestAnimationFrame(check);
            })
            """);
        Assert.True(await sample.Calendar.Locator($"{column} > .mc-event", new() { HasText = "ジム" }).EvaluateAsync<bool>(
            """
            item => {
                const rect = item.getBoundingClientRect();
                return (rect.top >= item.closest('.mc-body').getBoundingClientRect().top) && (rect.bottom <= item.parentElement.querySelector(':scope > .mc-mark-down').getBoundingClientRect().top);
            }
            """));
        await down.ClickAsync();
        await Expect(down).ToBeHiddenAsync();
        await Expect(sample.Calendar.Locator($"{column} > .mc-mark-down[data-count]")).ToHaveCountAsync(0);

        await sample.Calendar.Locator($"{next} > .mc-event").EvaluateAsync("item => { const body = item.closest('.mc-body'); body.scrollTop += item.getBoundingClientRect().bottom - body.getBoundingClientRect().top - body.clientTop + 1; }");
        await Expect(up).ToHaveAttributeAsync("data-count", "1");
        await up.ClickAsync();
        await Expect(up).ToBeHiddenAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('.mussel-calendar .mc-body').scrollTop === 0");

        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await Expect(down).ToHaveAttributeAsync("data-count", "2");
        await down.ClickAsync();
        Assert.True(await body.EvaluateAsync<bool>("body => { const top = body.scrollTop; return new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve((top > 0) && (body.scrollTop === top))))); }"));
        await Expect(page.Locator(".app-backdrop")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheScheduleAddsDaysAtItsEndAndStartsAgainOnTheNextPage(string mode)
    {
        const string settled = "(window.answered === window.sent.length) && ((list.scrollHeight - list.clientHeight) >= list.clientHeight)";
        var sample = await OpenAsync(mode);
        var page = sample.Page;
        var list = sample.Calendar.Locator(".mc-schedule");
        var title = page.Locator(".app-title");
        await sample.CountCallsAsync("OnScheduleEndAsync");
        await sample.ShowAsync("スケジュール");
        await page.WaitForFunctionAsync($"() => {{ const list = document.querySelector('.mussel-calendar .mc-schedule'); return (list !== null) && {settled}; }}");
        var days = await sample.Calendar.Locator(".mc-schedule-day").CountAsync();
        var shown = await title.TextContentAsync() ?? string.Empty;
        var start = new Regex($"^{Regex.Escape(shown.Split(" – ")[0])} – ");

        await list.EvaluateAsync("list => { window.kept = list; list.scrollTop = list.scrollHeight; }");
        await page.WaitForFunctionAsync($"days => {{ const list = document.querySelector('.mussel-calendar .mc-schedule'); return (list.querySelectorAll('.mc-schedule-day').length > days) && {settled}; }}", days);

        await Expect(title).Not.ToHaveTextAsync(shown);
        await Expect(title).ToHaveTextAsync(start);
        Assert.True(await list.EvaluateAsync<bool>("list => (list === window.kept) && (list.scrollTop > 0)"));

        await page.GetByRole(AriaRole.Button, new() { Name = "次へ" }).ClickAsync();
        await Expect(title).Not.ToHaveTextAsync(start);
        await page.WaitForFunctionAsync($"() => {{ const list = document.querySelector('.mussel-calendar .mc-schedule'); return (list !== null) && (list !== window.kept) && {settled}; }}");
        Assert.Equal(0, await list.EvaluateAsync<double>("list => list.scrollTop"));
    }

    [Fact]
    public async Task AStoppedScheduleAtItsEndGoesOnOnceItHasMore()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.CountCallsAsync("OnScheduleEndAsync");
        await sample.ShowAsync("スケジュール");
        await page.WaitForFunctionAsync("() => { const list = document.querySelector('.mussel-calendar .mc-schedule'); return (list !== null) && (window.answered === window.sent.length) && ((list.scrollHeight - list.clientHeight) >= list.clientHeight); }");
        var calls = await page.EvaluateAsync<int>(
            """
            async () => {
                const frames = () => new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)));
                const list = document.querySelector('.mussel-calendar .mc-schedule');
                list.removeAttribute('data-more');
                list.scrollTop = list.scrollHeight;
                await frames();
                return window.sent.length;
            }
            """);

        await page.EvaluateAsync("() => document.querySelector('.mussel-calendar .mc-schedule').setAttribute('data-more', 'true')");

        await page.WaitForFunctionAsync("calls => window.sent.length > calls", calls, new() { Timeout = 5_000 });
    }

    [Fact]
    public async Task MarksAreCountedAgainWhenTheHeightOfTheTimeGridChanges()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await page.Locator("select[aria-label='表示範囲外の予定']").SelectOptionAsync("1");
        await sample.ShowAsync("週");
        await sample.Calendar.Locator(".mc-body").EvaluateAsync("body => { body.scrollTop = 0; }");
        var marks = sample.Calendar.Locator(".mc-mark[data-count]");
        await Expect(marks).Not.ToHaveCountAsync(0);

        await page.SetViewportSizeAsync(1280, 1800);
        await Expect(marks).ToHaveCountAsync(0);

        await page.SetViewportSizeAsync(1280, 900);
        await Expect(marks).Not.ToHaveCountAsync(0);
    }

    [Fact]
    public async Task TheScheduleAddsDaysWhenItsHeightGrows()
    {
        var sample = await OpenAsync("server");
        var page = sample.Page;
        await sample.CountCallsAsync("OnScheduleEndAsync");
        await sample.ShowAsync("スケジュール");
        await page.WaitForFunctionAsync("() => { const list = document.querySelector('.mussel-calendar .mc-schedule'); return (list !== null) && (window.answered === window.sent.length) && ((list.scrollHeight - list.clientHeight) >= list.clientHeight); }");
        var days = await sample.Calendar.Locator(".mc-schedule-day").CountAsync();

        await page.SetViewportSizeAsync(1280, 3000);

        await page.WaitForFunctionAsync("days => document.querySelectorAll('.mussel-calendar .mc-schedule-day').length > days", days);
    }

    private static async Task<(DateTime Start, float Hour)> HoldInTheWeekAsync(SamplePage sample, string kind, ICDPSession? finger = null)
    {
        var page = sample.Page;
        await sample.ShowAsync("週").ConfigureAwait(true);
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync().ConfigureAwait(true);
        var start = DateTime.ParseExact(await lunch.GetAttributeAsync("data-start").ConfigureAwait(true) ?? string.Empty, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        var hour = await lunch.EvaluateAsync<float>("item => { const hour = item.closest('.mc-column').getBoundingClientRect().height / 24; item.closest('.mc-body').scrollTop = 4 * hour; return hour; }").ConfigureAwait(true);
        var item = kind switch
        {
            "shift" => sample.Calendar.Locator(".mc-allday .mc-bar", new() { HasText = "研修" }).First,
            _ => lunch
        };
        var box = await item.BoundingBoxAsync().ConfigureAwait(true) ?? throw new InvalidOperationException("The item is not shown.");
        var y = kind switch
        {
            "select" => box.Y - (4.9f * hour),
            "start" => box.Y + 3,
            "resize" => box.Y + box.Height - 3,
            _ => box.Y + (box.Height / 2)
        };
        var x = box.X + (box.Width / 2);
        var (right, down) = kind switch
        {
            "shift" => (box.Width, 0f),
            "start" => (0f, -hour),
            _ => (0f, hour)
        };
        await sample.CountCallsAsync("OnMoveAsync", "OnResizeAsync", "OnSelectAsync", "OnShiftAsync").ConfigureAwait(true);
        if (finger is null)
        {
            await page.Mouse.MoveAsync(x, y).ConfigureAwait(true);
            await page.Mouse.DownAsync().ConfigureAwait(true);
            await page.Mouse.MoveAsync(x + right, y + down, new() { Steps = 5 }).ConfigureAwait(true);
        }
        else
        {
            await SamplePage.TouchAsync(finger, "touchStart", (x, y)).ConfigureAwait(true);
            await Expect(sample.Previews).ToHaveCountAsync(1).ConfigureAwait(true);
            await SamplePage.TouchAsync(finger, "touchMove", (x + right, y + down)).ConfigureAwait(true);
        }

        await Expect(sample.Previews).ToHaveCountAsync(1).ConfigureAwait(true);
        return (start, hour);
    }

    private static Task ReleaseAsync(IPage page, ICDPSession? finger) => finger is null ? page.Mouse.UpAsync() : SamplePage.TouchAsync(finger, "touchEnd");

    private static async Task PressByScriptAsync(ILocator button) => await button.EvaluateAsync("button => button.click()").ConfigureAwait(true);

    private async Task<SamplePage> OpenAsync(string mode, bool touch = false, bool clock = false) =>
        opened = await app.OpenAsync(string.Empty, mode, touch, clock).ConfigureAwait(true);
}
