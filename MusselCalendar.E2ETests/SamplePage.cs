namespace MusselCalendar.E2ETests;

public sealed class SamplePage(IBrowserContext context, IPage page) : IAsyncDisposable
{
    public IPage Page => page;

    public ILocator Calendar => page.Locator(".mussel-calendar");

    public ILocator PopupTitle => page.Locator(".app-popup-title");

    public ILocator Item(string title) => Calendar.Locator("[data-id]").Filter(new() { HasText = title });

    public ILocator Source(string title) => page.Locator(".mussel-calendar-drag-source").Filter(new() { HasText = title });

    public ILocator Previews => page.Locator(".mc-preview:visible");

    public ILocator Ghost => page.Locator(".mussel-calendar-drag-ghost");

    public Task WaitForCalendarAsync() =>
        page.WaitForFunctionAsync(
            "() => { const roots = document.querySelectorAll('.mussel-calendar, .mussel-mini-month, .mussel-calendar-drag-source'); return (roots.length > 0) && [...roots].every((root) => root.hasAttribute('data-attached')); }",
            null,
            new() { Timeout = 30_000 });

    public async Task LiftAsync(ILocator source, float x, float y)
    {
        var box = await source.BoundingBoxAsync().ConfigureAwait(true) ?? throw new InvalidOperationException("The source is not shown.");
        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + (box.Height / 2)).ConfigureAwait(true);
        await page.Mouse.DownAsync().ConfigureAwait(true);
        await page.Mouse.MoveAsync(x, y, new() { Steps = 10 }).ConfigureAwait(true);
    }

    public async Task DropAsync(ILocator source, float x, float y)
    {
        await LiftAsync(source, x, y).ConfigureAwait(true);
        await page.Mouse.UpAsync().ConfigureAwait(true);
    }

    public async Task ShowAsync(string view)
    {
        var toggle = page.GetByRole(AriaRole.Checkbox, new() { Name = view, Exact = true });
        await toggle.ClickAsync().ConfigureAwait(true);
        await Assertions.Expect(toggle).ToBeCheckedAsync().ConfigureAwait(true);
    }

    public static Task TouchAsync(ILocator target, int milliseconds, string end) =>
        target.EvaluateAsync(
            """
            async (element, [hold, end]) => {
                const box = element.getBoundingClientRect();
                const touch = new Touch({ identifier: 1, target: element, clientX: box.left + (box.width / 2), clientY: box.top + Math.min(20, box.height / 2) });
                element.dispatchEvent(new TouchEvent('touchstart', { touches: [touch], targetTouches: [touch], changedTouches: [touch], bubbles: true, cancelable: true }));
                await new Promise(resolve => setTimeout(resolve, hold));
                element.dispatchEvent(new TouchEvent(end, { touches: [], targetTouches: [], changedTouches: [touch], bubbles: true, cancelable: true }));
            }
            """,
            new object[] { milliseconds, end });

    public static async Task TouchAsync(ICDPSession finger, string type, params (float X, float Y)[] points) =>
        await finger.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = type, ["touchPoints"] = points.Select(static x => new Dictionary<string, object> { ["x"] = x.X, ["y"] = x.Y }).ToArray() }).ConfigureAwait(true);

    public static Task<bool[]> DraggingWhileHeldAsync(ILocator target, int[] times) =>
        target.EvaluateAsync<bool[]>(
            """
            async (element, times) => {
                const box = element.getBoundingClientRect();
                const touch = new Touch({ identifier: 1, target: element, clientX: box.left + (box.width / 2), clientY: box.top + Math.min(20, box.height / 2) });
                element.dispatchEvent(new TouchEvent('touchstart', { touches: [touch], targetTouches: [touch], changedTouches: [touch], bubbles: true, cancelable: true }));
                const dragging = [];
                let elapsed = 0;
                for (const time of times) {
                    await new Promise(resolve => setTimeout(resolve, time - elapsed));
                    elapsed = time;
                    dragging.push(element.classList.contains('mc-dragging'));
                }
                element.dispatchEvent(new TouchEvent('touchcancel', { touches: [], targetTouches: [], changedTouches: [touch], bubbles: true, cancelable: true }));
                return dragging;
            }
            """,
            times);

    public Task RejectCallsAsync(params string[] names) =>
        page.EvaluateAsync(
            """
            names => {
                const proto = DotNet.DotNetObject.prototype;
                const invoke = proto.invokeMethodAsync;
                window.rejected = [];
                window.unhandled = 0;
                window.addEventListener('unhandledrejection', () => { window.unhandled++; });
                proto.invokeMethodAsync = function (name, ...args) {
                    if (names.includes(name)) {
                        window.rejected.push(name);
                        return Promise.reject(new Error(name));
                    }
                    return invoke.call(this, name, ...args);
                };
            }
            """,
            names);

    public Task HoldCallsAsync(params string[] names) =>
        page.EvaluateAsync(
            """
            names => {
                const proto = DotNet.DotNetObject.prototype;
                const invoke = proto.invokeMethodAsync;
                window.held = [];
                proto.invokeMethodAsync = function (name, ...args) {
                    if (names.includes(name)) {
                        window.held.push(name);
                        return new Promise(() => { });
                    }
                    return invoke.call(this, name, ...args);
                };
            }
            """,
            names);

    public async Task<long> PauseBeforeTheNextMinuteAsync()
    {
        var now = await page.EvaluateAsync<long>("() => Math.floor(Date.now())").ConfigureAwait(true);
        var minute = ((now / 60_000) + 1) * 60_000;
        if ((minute - now) < 5_000)
        {
            minute += 60_000;
        }

        await page.Clock.PauseAtAsync(DateTimeOffset.FromUnixTimeMilliseconds(minute - 3_000).UtcDateTime).ConfigureAwait(true);
        return minute;
    }

    public async Task PassTheMinuteAsync(long minute)
    {
        await page.Clock.ResumeAsync().ConfigureAwait(true);
        await page.Clock.FastForwardAsync(5_000).ConfigureAwait(true);
        await page.WaitForFunctionAsync(
            "minute => { const at = new Date(minute); const line = document.querySelector('.mussel-calendar .mc-now'); return (line !== null) && (parseFloat(line.style.top) >= (((at.getHours() * 60) + at.getMinutes()) * 0.8) - 0.01); }",
            minute).ConfigureAwait(true);
    }

    public Task CountCallsAsync(params string[] names) =>
        page.EvaluateAsync(
            """
            names => {
                const proto = DotNet.DotNetObject.prototype;
                const invoke = proto.invokeMethodAsync;
                window.sent = [];
                window.answered = 0;
                proto.invokeMethodAsync = function (name, ...args) {
                    if (!names.includes(name)) {
                        return invoke.call(this, name, ...args);
                    }
                    window.sent.push(args);
                    return invoke.call(this, name, ...args).finally(() => { window.answered++; });
                };
            }
            """,
            names);

    public async Task<IReadOnlyList<string>> ErrorsOnScrollAsync()
    {
        var errors = new List<string>();
        page.PageError += (_, error) => errors.Add(error);
        await Calendar.Locator(".mc-body").EvaluateAsync("body => new Promise(resolve => { body.addEventListener('scroll', () => setTimeout(resolve, 100), { once: true }); body.scrollTop += 60; })").ConfigureAwait(true);
        return errors;
    }

    public async Task<int> UnhandledRejectionsAsync(int calls)
    {
        await page.WaitForFunctionAsync("calls => window.rejected.length >= calls", calls).ConfigureAwait(true);
        return await page.EvaluateAsync<int>("() => new Promise(resolve => setTimeout(() => resolve(window.unhandled), 300))").ConfigureAwait(true);
    }

    public ValueTask DisposeAsync() => context.DisposeAsync();
}
