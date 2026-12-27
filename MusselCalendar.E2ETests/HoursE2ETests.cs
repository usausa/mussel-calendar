namespace MusselCalendar.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class HoursE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const int First = 8;

    private const int HourHeight = 48;

    private SamplePage? opened;

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task TheTimeGridHasOnlyTheChosenHoursAndScrollsAgainWhenTheyChange(string mode)
    {
        var sample = await OpenAsync(mode, 560);
        var body = sample.Calendar.Locator(".mc-body");
        var night = Event(sample, "夜間作業");
        await Expect(night).ToHaveCountAsync(0);
        await Expect(Event(sample, "ランチ")).ToHaveCountAsync(1);
        await Expect(sample.Calendar.Locator(".mc-time")).ToHaveTextAsync(["9:00", "10:00", "11:00", "12:00", "13:00", "14:00", "15:00", "16:00", "17:00"]);
        Assert.Equal(10 * HourHeight, await body.EvaluateAsync<double>("body => body.scrollHeight"));

        await body.EvaluateAsync("body => { body.scrollTop = 60; }");
        await ShowHoursAsync(sample, false);
        await Expect(night).ToHaveCountAsync(2);
        await ExpectScrollAsync((First * HourHeight) - 8);

        await ShowHoursAsync(sample, true);
        await Expect(night).ToHaveCountAsync(0);
        await ExpectScrollAsync(0);

        Task ExpectScrollAsync(int top) => sample.Page.WaitForFunctionAsync("top => Math.abs(document.querySelector('.mc-body').scrollTop - top) < 1", top);
    }

    [Theory]
    [InlineData("週")]
    [InlineData("日")]
    public async Task TheTimeGridAppearsAtTheHourToStartFromOnASlowConnection(string view)
    {
        var sample = opened = await app.OpenAsync(string.Empty, "server", delay: 50);
        await sample.Page.EvaluateAsync(
            """
            () => {
                window.tops = [];
                const watch = () => {
                    const body = document.querySelector('.mc-body');
                    if (body !== null) {
                        window.tops.push(Math.round(body.scrollTop));
                    }
                    requestAnimationFrame(watch);
                };
                requestAnimationFrame(watch);
            }
            """);

        await sample.ShowAsync(view);
        await sample.Page.WaitForFunctionAsync("() => window.tops.length >= 30");

        var tops = await sample.Page.EvaluateAsync<int[]>("() => [...new Set(window.tops)]");
        Assert.Equal([(First * HourHeight) - 8], tops);
    }

    [Fact]
    public async Task MarksCountTheItemsOutsideTheHoursAndGoToTheirEnd()
    {
        var sample = await OpenAsync("server", 560);
        await sample.Page.GetByLabel("表示範囲外の予定").SelectOptionAsync("1");
        var evening = sample.Calendar.Locator(".mc-column").Nth(4).Locator(".mc-mark-down");
        var morning = sample.Calendar.Locator(".mc-column").Nth(5).Locator(".mc-mark-up");
        await Expect(evening).ToHaveAttributeAsync("data-count", "2");
        await Expect(morning).ToHaveAttributeAsync("data-count", "1");

        await evening.ClickAsync();
        await sample.Page.WaitForFunctionAsync("() => { const body = document.querySelector('.mc-body'); return (body.scrollTop > 0) && (body.scrollHeight - body.scrollTop - body.clientHeight < 1); }");
        await Expect(evening).ToHaveAttributeAsync("data-count", "2");

        await morning.ClickAsync();
        await sample.Page.WaitForFunctionAsync("() => document.querySelector('.mc-body').scrollTop === 0");
    }

    [Fact]
    public async Task ASelectionStaysWithinTheHours()
    {
        var sample = await OpenAsync();
        var text = sample.Page.Locator(".app-popup-text");
        var cancel = sample.Page.GetByRole(AriaRole.Button, new() { Name = "キャンセル" });
        var late = await PointAsync(sample, 5, 17.85);
        var early = await PointAsync(sample, 5, 8.6);

        await sample.Page.Mouse.ClickAsync(late.X, late.Y);
        await Expect(text).ToHaveTextAsync(new Regex(" 17:45 – 18:00$"));
        await cancel.ClickAsync();
        await Expect(text).ToHaveCountAsync(0);
        await DragAsync(sample, late, (late.X, late.Y + 60));
        await Expect(text).ToHaveTextAsync(new Regex(" 17:45 – 18:00$"));
        await cancel.ClickAsync();
        await Expect(text).ToHaveCountAsync(0);
        await DragAsync(sample, early, (early.X, early.Y - 80));
        await Expect(text).ToHaveTextAsync(new Regex(" 8:00 – 8:45$"));
    }

    [Theory]
    [InlineData(8.1, 8, "Alt+ArrowUp", "Alt+ArrowDown", 0.25)]
    [InlineData(17.9, 17, "Alt+ArrowDown", "Alt+ArrowUp", -0.25)]
    public async Task AnItemStopsAtTheEndsOfTheHours(double to, double start, string outward, string inward, double back)
    {
        var sample = await OpenAsync();
        var lunch = Event(sample, "ランチ");
        var day = (await TimesOfAsync(lunch)).Start.Date;

        await DragAsync(sample, await PointAsync(sample, 2, 12.5), await PointAsync(sample, 2, to));
        await ExpectTimesAsync(lunch, day.AddHours(start), day.AddHours(start + 1));
        await PressAsync(sample, lunch, outward, inward);
        await ExpectTimesAsync(lunch, day.AddHours(start + back), day.AddHours(start + back + 1));
    }

    [Fact]
    public async Task AnEndDraggedOutOfTheHoursStopsAtThem()
    {
        var sample = await OpenAsync();
        var lunch = Event(sample, "ランチ");
        var day = (await TimesOfAsync(lunch)).Start.Date;
        var x = (await BoxOfAsync(lunch)).X + 20;
        var bottom = (await PointAsync(sample, 2, 18)).Y;
        var top = bottom - (10 * HourHeight);

        await DragAsync(sample, (x, bottom - (5 * HourHeight) - 3), (x, bottom + 40));
        await ExpectTimesAsync(lunch, day.AddHours(12), day.AddHours(18));
        await DragAsync(sample, (x, top + (4 * HourHeight) + 3), (x, top - 40));
        await ExpectTimesAsync(lunch, day.AddHours(8), day.AddHours(18));
    }

    [Fact]
    public async Task AnItemCutAtTheEndOfTheHoursGoesInButNoFurtherOut()
    {
        var sample = await OpenAsync();
        await ShowHoursAsync(sample, false);
        var lunch = Event(sample, "ランチ");
        var day = (await TimesOfAsync(lunch)).Start.Date;
        await sample.Calendar.Locator(".mc-body").EvaluateAsync("body => { body.scrollTop = 480; }");
        var box = await BoxOfAsync(lunch);
        await DragAsync(sample, (box.X + (box.Width / 2), box.Y + 20), (box.X + (box.Width / 2), box.Y + 20 + (5.5f * HourHeight)));
        await ExpectTimesAsync(lunch, day.AddHours(17.5), day.AddHours(18.5));

        await ShowHoursAsync(sample, true);
        await Expect(lunch).ToHaveClassAsync("mc-event mc-short mc-continues-down");
        await Expect(lunch.Locator(".mc-event-time")).ToHaveTextAsync("17:30 – 18:30");
        await DragAsync(sample, await PointAsync(sample, 2, 17.75), await PointAsync(sample, 3, 17.95));
        await ExpectTimesAsync(lunch, day.AddHours(24 + 17.5), day.AddHours(24 + 18.5));
        await PressAsync(sample, lunch, "Alt+ArrowDown", "Alt+Shift+ArrowDown");
        await DragAsync(sample, await PointAsync(sample, 3, 17.55), await PointAsync(sample, 3, 17.95));
        await ExpectTimesAsync(lunch, day.AddHours(24 + 17.75), day.AddHours(24 + 18.5));
        await DragAsync(sample, await PointAsync(sample, 3, 17.9), await PointAsync(sample, 3, 15.9));
        await ExpectTimesAsync(lunch, day.AddHours(24 + 15.75), day.AddHours(24 + 16.5));
    }

    [Fact]
    public async Task WhatIsPlacedNearTheEndStartsEarlierAndKeepsItsLength()
    {
        var sample = await OpenAsync();
        var (x, y) = await PointAsync(sample, 5, 17.6);
        var birthday = sample.Item("誕生日");
        var training = sample.Item("研修");
        var day = (await TimesOfAsync(training)).Start.Date.AddDays(3);

        await sample.LiftAsync(sample.Source("資料の作成"), x, y);
        Assert.Equal(2 * HourHeight, (await BoxOfAsync(sample.Previews)).Height, 1f);
        await sample.Page.Mouse.UpAsync();
        await ExpectTimesAsync(Event(sample, "資料の作成"), day.AddHours(16), day.AddHours(18));

        await sample.DropAsync(birthday, x, y);
        await ExpectTimesAsync(birthday, day.AddHours(17), day.AddHours(18));

        await sample.LiftAsync(training, x, y);
        Assert.Equal(10 * HourHeight, (await BoxOfAsync(sample.Previews)).Height, 1f);
        await sample.Page.Mouse.UpAsync();
        await ExpectTimesAsync(training, day.AddHours(8), day.AddHours(24 + 8));
    }

    [Fact]
    public async Task ThePictureIsDrawnFromTheHoursOfTheView()
    {
        var sample = await OpenAsync();
        await sample.Page.GetByLabel("表示範囲外の予定").SelectOptionAsync("1");
        await Expect(sample.Calendar.Locator(".mc-mark[data-count]")).ToHaveCountAsync(2);

        var whole = await PictureAsync("8, 18");
        var part = await PictureAsync("9, 12");
        var visible = await PictureAsync("null, null");

        Assert.Equal(whole, visible);
        Assert.Equal(7 * HourHeight, Height(whole) - Height(part));
        Assert.Equal("9:00 10:00 11:00 12:00 13:00 14:00 15:00 16:00 17:00", whole[1]);
        Assert.Equal("10:00 11:00", part[1]);
        Assert.Equal(("2 1", "2 2 1"), (whole[2], part[2]));

        static int Height(string[] picture) => Int32.Parse(picture[0], CultureInfo.InvariantCulture);

        Task<string[]> PictureAsync(string hours) =>
            sample.Page.EvaluateAsync<string[]>(
                $$"""
                async () => {
                    const script = await import('./_content/MusselCalendar/MusselCalendarExport.js');
                    const root = document.querySelector('.mussel-calendar');
                    await script.exportView(root, -1, 'svg', true, false, 1, 1, {{hours}});
                    const svg = new DOMParser().parseFromString(await script.takeExport(root, -1).text(), 'image/svg+xml').documentElement;
                    const texts = (selector, pattern) => [...svg.querySelectorAll(selector)].map((text) => text.textContent).filter((text) => pattern.test(text)).join(' ');
                    return [svg.getAttribute('height'), texts('text', /^[0-9]+:00$/), texts('text[font-size="11"][font-weight="500"]', /^[0-9]+$/)];
                }
                """);
    }

    private static ILocator Event(SamplePage sample, string title) => sample.Calendar.Locator(".mc-event", new() { HasText = title });

    private static async Task<LocatorBoundingBoxResult> BoxOfAsync(ILocator target) =>
        await target.BoundingBoxAsync().ConfigureAwait(true) ?? throw new InvalidOperationException("The target is not shown.");

    private static async Task<(float X, float Y)> PointAsync(SamplePage sample, int column, double hour)
    {
        var box = await BoxOfAsync(sample.Calendar.Locator(".mc-column").Nth(column)).ConfigureAwait(true);
        return (box.X + (box.Width / 2), box.Y + (float)((hour - First) * HourHeight));
    }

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

    private static async Task PressAsync(SamplePage sample, ILocator item, params string[] keys)
    {
        await sample.CountCallsAsync("OnStepTimeAsync", "OnExtendAsync").ConfigureAwait(true);
        for (var i = 0; i < keys.Length; i++)
        {
            await item.PressAsync(keys[i]).ConfigureAwait(true);
            await sample.Page.WaitForFunctionAsync("calls => window.answered === calls", i + 1).ConfigureAwait(true);
        }
    }

    private static async Task DragAsync(SamplePage sample, (float X, float Y) from, (float X, float Y) to)
    {
        await sample.Page.Mouse.MoveAsync(from.X, from.Y).ConfigureAwait(true);
        await sample.Page.Mouse.DownAsync().ConfigureAwait(true);
        await sample.Page.Mouse.MoveAsync(to.X, to.Y, new() { Steps = 5 }).ConfigureAwait(true);
        await sample.Page.Mouse.UpAsync().ConfigureAwait(true);
    }

    private static async Task ShowHoursAsync(SamplePage sample, bool limited)
    {
        await sample.Page.GetByLabel("表示する時間帯").SelectOptionAsync(limited ? "1" : "0").ConfigureAwait(true);
        await Expect(sample.Calendar).ToHaveAttributeAsync("data-end-hour", limited ? "18" : "24").ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string mode = "server", int height = 900)
    {
        var sample = opened = await app.OpenAsync(string.Empty, mode).ConfigureAwait(true);
        await sample.Page.SetViewportSizeAsync(1280, height).ConfigureAwait(true);
        await sample.ShowAsync("週").ConfigureAwait(true);
        await Expect(sample.Calendar.Locator(".mc-event").First).ToBeVisibleAsync().ConfigureAwait(true);
        await ShowHoursAsync(sample, true).ConfigureAwait(true);
        return sample;
    }
}
