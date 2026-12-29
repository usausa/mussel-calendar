namespace MusselCalendar.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class LayerE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const string Popovers = ":where([popover]) { inset: 0; margin: auto; border: solid; padding: 0.25em; }";

    private const string PutInADialog = "main => { const dialog = document.createElement('dialog'); dialog.id = 'box'; dialog.style.cssText = 'width: 1100px; height: 800px; padding: 0; margin: 50px auto'; main.replaceWith(dialog); main.style.height = '100%'; dialog.append(main); }";

    private SamplePage? opened;

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task ThePreviewOfADragIsOverAModalDialogAndGoesWithTheDrag()
    {
        var sample = await OpenAsync();
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        await page.Locator(".app-main").EvaluateAsync(PutInADialog);
        await page.EvaluateAsync("() => document.getElementById('box').showModal()");
        await lunch.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
        var box = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y + 48, new() { Steps = 4 });
        var preview = await sample.Previews.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        Assert.True(await page.EvaluateAsync<bool>("() => document.querySelector('.mc-preview').matches(':popover-open')"));
        Assert.InRange(preview.Y, box.Y + 47, box.Y + 49);
        Assert.InRange(preview.Height, box.Height - 1, box.Height + 1);
        Assert.InRange(preview.Width, box.Width - 4, box.Width + 4);

        await page.Mouse.UpAsync();
        await Expect(page.Locator(".mc-preview")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task TheGhostOfATaskIsOnTopAndLooksTheSameWithoutPopovers()
    {
        const string look = "ghost => { const { left, top, width, height } = ghost.getBoundingClientRect(); const style = getComputedStyle(ghost); return [left, top, width, height, style.color, style.backgroundColor, style.padding, style.borderWidth, style.overflow].join('|'); }";
        var sample = await OpenAsync();
        await sample.Page.AddStyleTagAsync(new() { Content = Popovers });
        await sample.LiftAsync(sample.Source("議事録の整理"), 640, 40);
        Assert.True(await sample.Ghost.EvaluateAsync<bool>("ghost => ghost.matches(':popover-open')"));
        var top = await sample.Ghost.EvaluateAsync<string>(look);
        await sample.Page.Keyboard.PressAsync("Escape");
        await Expect(sample.Ghost).ToHaveCountAsync(0);
        await sample.Page.Mouse.UpAsync();

        await sample.Page.EvaluateAsync("() => { delete HTMLElement.prototype.showPopover; }");
        await sample.LiftAsync(sample.Source("議事録の整理"), 640, 40);
        await Expect(sample.Ghost).ToBeVisibleAsync();
        Assert.Equal(top, await sample.Ghost.EvaluateAsync<string>(look));
        Assert.False(await sample.Ghost.EvaluateAsync<bool>("ghost => ghost.hasAttribute('popover')"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ThePreviewLooksTheSameWithoutPopovers(bool item)
    {
        const string look = "() => [...document.querySelectorAll('.mc-preview')].map((preview) => { const { left, top, width, height } = preview.getBoundingClientRect(); const style = getComputedStyle(preview); return [left, top, width, height, style.color, style.backgroundColor, style.padding, style.borderWidth, style.overflow, style.boxShadow, style.fontSize].join('|'); }).join(' ')";
        var sample = await OpenAsync();
        var page = sample.Page;
        await page.AddStyleTagAsync(new() { Content = Popovers });
        await sample.ShowAsync("週");
        var target = sample.Calendar.Locator(item ? ".mc-event" : ".mc-allday-cell").Nth(item ? 1 : 0);
        var top = await LookAsync();
        await page.EvaluateAsync("() => { delete HTMLElement.prototype.showPopover; }");

        Assert.Equal(top, await LookAsync());

        async Task<string> LookAsync()
        {
            await target.HoverAsync().ConfigureAwait(true);
            await page.Mouse.DownAsync().ConfigureAwait(true);
            var box = await target.BoundingBoxAsync().ConfigureAwait(true) ?? throw new InvalidOperationException("The target is not shown.");
            await page.Mouse.MoveAsync(box.X + (box.Width / 2) + box.Width, box.Y + (box.Height / 2), new() { Steps = 4 }).ConfigureAwait(true);
            await Expect(sample.Previews).ToHaveCountAsync(1).ConfigureAwait(true);
            var text = await page.EvaluateAsync<string>(look).ConfigureAwait(true);
            await page.Keyboard.PressAsync("Escape").ConfigureAwait(true);
            await page.Mouse.UpAsync().ConfigureAwait(true);
            return text;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ATimeGridDrawnWhileHiddenAppearsAtTheHourToStartFrom(bool dialog)
    {
        var sample = await OpenAsync();
        var page = sample.Page;
        await sample.ShowAsync("月");
        await page.Locator(".app-main").EvaluateAsync(dialog ? PutInADialog : "main => { main.id = 'box'; main.style.display = 'none'; }");
        await sample.ShowAsync("週");
        await Expect(sample.Calendar.Locator(".mc-body")).ToHaveCountAsync(1);

        await page.EvaluateAsync("dialog => { const box = document.getElementById('box'); if (dialog) { box.showModal(); } else { box.style.display = ''; } }", dialog);

        await page.WaitForFunctionAsync("() => Math.abs(document.querySelector('.mc-body').scrollTop - 376) < 1", null, new() { Timeout = 5_000 });
    }

    [Fact]
    public async Task ATimeGridHiddenAfterItWasScrolledStaysWhereItWas()
    {
        var sample = await OpenAsync();
        var page = sample.Page;
        await sample.ShowAsync("週");
        var body = sample.Calendar.Locator(".mc-body");
        await body.EvaluateAsync("body => { body.scrollTop = 100; }");
        await page.Locator(".app-main").EvaluateAsync("main => { main.id = 'box'; main.style.display = 'none'; }");
        await sample.ShowAsync("4日");
        await sample.ShowAsync("週");
        await page.EvaluateAsync("() => new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)))");
        await page.EvaluateAsync("() => { document.getElementById('box').style.display = ''; }");
        await page.EvaluateAsync("() => new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)))");

        Assert.Equal(100, await body.EvaluateAsync<double>("body => body.scrollTop"));
    }

    [Theory]
    [InlineData("select")]
    [InlineData("shift")]
    public async Task ARangeOfDaysIsCutAtTheVisiblePartOfTheAllDayLane(string kind)
    {
        var sample = await OpenAsync();
        var page = sample.Page;
        await sample.ShowAsync("週");
        await page.AddStyleTagAsync(new() { Content = ".mussel-calendar .mc-allday { max-height: 30px !important; }" });
        var lane = await sample.Calendar.Locator(".mc-allday").BoundingBoxAsync() ?? throw new InvalidOperationException("The lane is not shown.");
        var from = await sample.Calendar.Locator(kind == "select" ? ".mc-allday-cell" : ".mc-allday .mc-bar").First.BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");

        await page.Mouse.MoveAsync(from.X + (from.Width / 2), lane.Y + 12);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + (from.Width / 2) + 30, lane.Y + 12, new() { Steps = 4 });

        var preview = await sample.Previews.First.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        Assert.InRange(preview.Y, lane.Y - 0.5f, lane.Y + 2.5f);
        Assert.InRange(preview.Y + preview.Height, lane.Y + 20, lane.Y + lane.Height + 0.5f);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
    }

    [Theory]
    [InlineData("週", 34)]
    [InlineData("週", -34)]
    [InlineData("月", -400)]
    public async Task ARangeOfDaysKeepsItsLengthWhenThePointerLeavesTheCells(string view, float down)
    {
        var sample = await OpenAsync();
        var page = sample.Page;
        await sample.ShowAsync(view);
        var cells = sample.Calendar.Locator(view == "週" ? ".mc-allday-cell" : ".mc-month-cell");
        var shown = await cells.First.GetAttributeAsync("data-date") ?? string.Empty;
        await page.GetByRole(AriaRole.Button, new() { Name = "次へ" }).ClickAsync();
        await Expect(cells.First).Not.ToHaveAttributeAsync("data-date", shown);
        await Expect(sample.Calendar.Locator(view == "週" ? ".mc-allday .mc-bar" : ".mc-bar", new() { HasText = "祝日" }).First).ToBeVisibleAsync();
        await sample.CountCallsAsync("OnSelectAsync");
        var first = await cells.Nth(2).BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        var last = await cells.Nth(4).BoundingBoxAsync() ?? throw new InvalidOperationException("The cell is not shown.");
        var y = first.Y + (view == "週" ? first.Height / 2 : first.Height - 6);
        var dates = await cells.EvaluateAllAsync<string[]>("cells => cells.map((cell) => cell.dataset.date)");

        await page.Mouse.MoveAsync(first.X + (first.Width / 2), y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(last.X + (last.Width / 2), y, new() { Steps = 6 });
        var inside = await sample.Previews.First.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        await page.Mouse.MoveAsync(last.X + (last.Width / 2), y + down, new() { Steps = 6 });
        var outside = await sample.Previews.First.BoundingBoxAsync() ?? throw new InvalidOperationException("The preview is not shown.");
        await page.Mouse.UpAsync();

        Assert.Equal(inside.Width, outside.Width);
        var sent = await page.EvaluateAsync<string[]>("() => window.sent[0].slice(0, 2)");
        Assert.Equal([$"{dates[2]}T00:00:00", $"{dates[5]}T00:00:00"], sent);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "保存" })).ToHaveCountAsync(1);
    }

    private async Task<SamplePage> OpenAsync() => opened = await app.OpenAsync(string.Empty, "server").ConfigureAwait(true);
}
