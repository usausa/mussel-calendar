namespace MusselCalendar.E2ETests;

using System.Globalization;

using static Microsoft.Playwright.Assertions;

public sealed class AnswerE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const int Delay = 150;

    private SamplePage? opened;

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(400)]
    public async Task EnterAfterAKeyPastTheEndOfTheSmallMonthSelectsTheDayTheKeyWentTo(int wait)
    {
        var sample = await OpenAsync();
        var page = sample.Page;
        var next = await FocusTheLastDayAsync(page);

        await page.Keyboard.PressAsync("ArrowRight");
        await Task.Delay(wait, TestContext.Current.CancellationToken);
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator(".mm-selected")).ToHaveAttributeAsync("data-date", next);
        await page.WaitForFunctionAsync("next => (document.activeElement.dataset.date === next)", next, new() { Timeout = 5_000 });
    }

    [Fact]
    public async Task HeldArrowsInTheSmallMonthGoADayPerKeyWithoutAJump()
    {
        var sample = await OpenAsync();
        var page = sample.Page;
        var next = await FocusTheLastDayAsync(page);
        await sample.CountCallsAsync("OnFocusDateAsync");
        await page.EvaluateAsync("() => { window.focused = []; document.addEventListener('focusin', (e) => window.focused.push(e.target.dataset.date)); }");

        for (var i = 0; i < 12; i++)
        {
            await page.Keyboard.PressAsync("ArrowRight");
            await Task.Delay(30, TestContext.Current.CancellationToken);
        }

        await page.WaitForFunctionAsync("() => (window.sent.length === 12) && (window.answered === 12)");
        await Task.Delay(3 * Delay, TestContext.Current.CancellationToken);
        var focused = await page.EvaluateAsync<string[]>("() => window.focused");
        Assert.Equal(DateOnly.ParseExact(next, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(11).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), await page.EvaluateAsync<string>("() => document.activeElement.dataset.date"));
        Assert.Equal(focused.Order(StringComparer.Ordinal), focused);
    }

    [Fact]
    public async Task AClickWhileAKeyOfTheSmallMonthWaitsStartsTheNextKeyFromTheClickedDay()
    {
        var sample = await OpenAsync();
        var page = sample.Page;
        await FocusTheLastDayAsync(page);
        await sample.CountCallsAsync("OnFocusDateAsync", "OnSelectDateAsync");
        var tenth = page.Locator(".mm-day:not(.mm-outside)").Nth(9);
        var date = await tenth.GetAttributeAsync("data-date") ?? string.Empty;

        await page.Keyboard.PressAsync("ArrowRight");
        await tenth.ClickAsync();
        await page.Keyboard.PressAsync("ArrowRight");

        var sent = await page.EvaluateAsync<string[]>("() => window.sent.map((args) => args[0])");
        Assert.Equal(DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), sent[1]);
    }

    [Fact]
    public async Task TheAnswerToAKeyMoveLeavesTheFocusTheUserHasMovedElsewhere()
    {
        var sample = await OpenAsync();
        var page = sample.Page;
        await sample.ShowAsync("週");
        await page.EvaluateAsync("() => { const input = document.createElement('input'); input.id = 'memo'; document.querySelector('.app-toolbar').prepend(input); }");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        var start = await lunch.GetAttributeAsync("data-start") ?? string.Empty;

        await lunch.PressAsync("Alt+ArrowDown");
        await page.Locator("#memo").ClickAsync();
        await page.Locator("#memo").PressSequentiallyAsync("abcdefgh", new() { Delay = 80 });
        await Expect(lunch).Not.ToHaveAttributeAsync("data-start", start);

        await Expect(page.Locator("#memo")).ToHaveValueAsync("abcdefgh");
        await Expect(page.Locator("#memo")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task TheAnswerToAKeyMoveReturnsTheFocusToAnItemDrawnAgain()
    {
        var sample = opened = await app.OpenAsync(string.Empty, "server");
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        var day = await lunch.EvaluateAsync<string>("item => item.parentElement.dataset.date");

        await lunch.PressAsync("Alt+ArrowRight");

        await Expect(sample.Calendar.Locator($".mc-column[data-date='{day}'] .mc-event", new() { HasText = "ランチ" })).ToHaveCountAsync(0);
        await Expect(lunch).ToBeFocusedAsync();
    }

    [Fact]
    public async Task TheFocusFollowsABarWhoseElementIsTakenByAnotherItem()
    {
        var sample = opened = await app.OpenAsync(string.Empty, "server");
        var page = sample.Page;
        await page.GetByLabel("カレンダーの並べ方").SelectOptionAsync("1");
        await sample.ShowAsync("週");
        var training = sample.Calendar.Locator(".mc-bar", new() { HasText = "研修" }).First;
        var id = await training.GetAttributeAsync("data-id") ?? string.Empty;
        await training.FocusAsync();
        for (var i = 0; i < 3; i++)
        {
            var first = await training.GetAttributeAsync("data-first") ?? string.Empty;
            await page.Keyboard.PressAsync("Alt+ArrowRight");
            await Expect(training).Not.ToHaveAttributeAsync("data-first", first);
            await Expect(sample.Calendar.Locator(".mc-bar:focus")).ToHaveAttributeAsync("data-id", id);
        }
    }

    [Fact]
    public async Task TheFocusStaysOnThePartOfTheItemThatWasMoved()
    {
        var sample = opened = await app.OpenAsync(string.Empty, "server");
        await sample.ShowAsync("週");
        var night = sample.Calendar.Locator(".mc-event", new() { HasText = "夜間作業" });
        await Expect(night).ToHaveCountAsync(2);
        var start = await night.Last.GetAttributeAsync("data-start") ?? string.Empty;

        await night.Last.PressAsync("Alt+ArrowDown");

        await Expect(night.Last).Not.ToHaveAttributeAsync("data-start", start);
        await Expect(night.Last).ToBeFocusedAsync();
    }

    [Fact]
    public async Task ItemsOpenAndRangesAreSelectedWhileAMoveWaitsButNothingElseMoves()
    {
        var sample = opened = await app.OpenAsync(string.Empty, "server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        var meeting = sample.Calendar.Locator(".mc-event", new() { HasText = "打ち合わせ" }).First;
        await lunch.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
        await sample.HoldCallsAsync("OnStepTimeAsync", "OnMoveAsync");
        await lunch.PressAsync("Alt+ArrowDown");

        await meeting.ClickAsync();
        await Expect(sample.PopupTitle).ToHaveTextAsync("打ち合わせ");
        await page.GetByRole(AriaRole.Button, new() { Name = "閉じる" }).ClickAsync();
        await Expect(sample.PopupTitle).ToHaveCountAsync(0);

        await meeting.PressAsync("Enter");
        await Expect(sample.PopupTitle).ToHaveTextAsync("打ち合わせ");
        await page.GetByRole(AriaRole.Button, new() { Name = "閉じる" }).ClickAsync();
        await Expect(sample.PopupTitle).ToHaveCountAsync(0);

        var box = await meeting.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y + 48, new() { Steps = 4 });
        Assert.Equal(0, await sample.Previews.CountAsync());
        await page.Mouse.UpAsync();
        await meeting.PressAsync("Alt+ArrowDown");
        await Expect(sample.PopupTitle).ToHaveCountAsync(0);
        var held = await page.EvaluateAsync<string[]>("() => window.held");
        Assert.Equal(["OnStepTimeAsync"], held);

        await page.Mouse.ClickAsync(x, box.Y + box.Height + 30);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "保存" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task ATapOpensAnItemWhileAMoveWaitsAndALongPressDoesNotDrag()
    {
        var sample = opened = await app.OpenAsync(string.Empty, "server", touch: true);
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        var meeting = sample.Calendar.Locator(".mc-event", new() { HasText = "打ち合わせ" }).First;
        await sample.HoldCallsAsync("OnStepTimeAsync");
        await lunch.PressAsync("Alt+ArrowDown");

        var dragging = await SamplePage.DraggingWhileHeldAsync(meeting, [300, 600]);
        await SamplePage.TouchAsync(meeting, 50, "touchend");

        Assert.Equal([false, false], dragging);
        await Expect(sample.PopupTitle).ToHaveTextAsync("打ち合わせ");
    }

    private static async Task<string> FocusTheLastDayAsync(IPage page)
    {
        var last = page.Locator(".mm-day:not(.mm-outside)").Last;
        await last.FocusAsync().ConfigureAwait(true);
        return DateOnly.ParseExact(await last.GetAttributeAsync("data-date").ConfigureAwait(true) ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private async Task<SamplePage> OpenAsync() => opened = await app.OpenAsync(string.Empty, "server", delay: Delay).ConfigureAwait(true);
}
