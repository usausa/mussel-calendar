namespace MusselCalendar.E2ETests;

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed partial class ExportE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const int HourHeight = 48;

    private static readonly (string View, string Container, int Columns, string[] Texts)[] Views =
    [
        ("日", ".mc-timegrid", 1, ["終日"]),
        ("週", ".mc-timegrid", 7, ["終日", "朝会", "定例会議"]),
        ("4日", ".mc-timegrid", 4, ["終日"]),
        ("2週", ".mc-month", 0, ["日", "土", "朝会"]),
        ("月", ".mc-month", 0, ["日", "土", "朝会"]),
        ("年", ".mc-year", 0, ["1月", "12月"]),
        ("スケジュール", ".mc-schedule", 0, ["予定 1"])
    ];

    private static readonly string[] Removed = [" class=", " style=", " data-", "vector-effect", "foreignObject", "dominant-baseline", "translate(", "scale(", "<title"];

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
    public async Task EveryViewIsWrittenAsAPlainSvgOfItsWidthAndThePageStaysAsItWas(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var language = await sample.Page.EvaluateAsync<string>("() => document.documentElement.lang");
        var problems = new List<string>();

        foreach (var (view, container, columns, texts) in Views)
        {
            await sample.ShowAsync(view);
            await Expect(sample.Calendar.Locator(container)).ToBeVisibleAsync();
            await Expect(sample.Calendar.Locator(".mc-column")).ToHaveCountAsync(columns);
            var before = await StateAsync(sample);
            var text = await SvgAsync(sample);
            var after = await StateAsync(sample);

            if (!text.StartsWith($"<svg xmlns=\"http://www.w3.org/2000/svg\" xml:lang=\"{language}\" ", StringComparison.Ordinal) || (SvgSize(text)[0] != before.Width))
            {
                problems.Add($"{view}: {before.Width} {SvgSize(text)[0]} {text[..Math.Min(90, text.Length)]}");
            }

            if (before != after)
            {
                problems.Add($"{view}: {before.Width} {before.Top} {before.Marks} / {after.Width} {after.Top} {after.Marks}");
            }

            problems.AddRange(texts.Where(x => !text.Contains($">{x}<", StringComparison.Ordinal)).Select(x => $"{view}: no {x}"));
            problems.AddRange(Removed.Where(x => text.Contains(x, StringComparison.Ordinal)).Select(x => $"{view}: {x}"));
        }

        Assert.Empty(problems);
        await Expect(sample.Page.Locator("[data-mc-export]")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ImagesComeAsPngAndJpegAtTheScaleOnTheColorBehindTheView(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        var svg = await SvgAsync(sample);
        var png = await DownloadAsync(sample, "png", "calendar.png");
        var jpeg = await DownloadAsync(sample, "jpeg", "calendar.jpg");

        var size = SvgSize(svg);
        Assert.Contains($"<rect x=\"0\" y=\"0\" width=\"{size[0]}\" height=\"{size[1]}\" fill=\"#", svg, StringComparison.Ordinal);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], png[..4]);
        Assert.Equal([size[0] * 2, size[1] * 2], PngSize(png));
        Assert.Equal(255, FirstAlpha(png));
        Assert.Equal([0xFF, 0xD8, 0xFF], jpeg[..3]);
        Assert.Equal([size[0] * 2, size[1] * 2], JpegSize(jpeg));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheQueryGivesAnImageAtTheSizeOfTheViewWithoutABackground(string mode)
    {
        var sample = await OpenAsync("?scale=1&background=transparent", mode);

        var svg = await SvgAsync(sample);
        var png = await DownloadAsync(sample, "png", "calendar.png");

        var size = SvgSize(svg);
        Assert.DoesNotContain($"<rect x=\"0\" y=\"0\" width=\"{size[0]}\" height=\"{size[1]}\"", svg, StringComparison.Ordinal);
        Assert.Equal(size, PngSize(png));
        Assert.Equal(0, FirstAlpha(png));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheTimeGridIsWrittenForTheHoursOfItsItemsTheShownHoursOrTheGivenHours(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var shown = await sample.Calendar.Locator(".mc-body").EvaluateAsync<int>("body => body.clientHeight");

        var items = SvgSize(await SvgAsync(sample))[1];
        await HoursAsync(sample, "visible");
        var visible = SvgSize(await SvgAsync(sample))[1];
        await HoursAsync(sample, "fixed");
        var given = SvgSize(await SvgAsync(sample))[1];

        Assert.Equal(10 * HourHeight, items - given);
        Assert.Equal(shown - (14 * HourHeight), visible - given);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task MarksCountTheItemsOutsideTheWrittenHours(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await HoursAsync(sample, "fixed");
        var columns = await sample.Calendar.EvaluateAsync<double[]>("root => { const left = root.getBoundingClientRect().left; return [...root.querySelectorAll('.mc-column')].map(column => column.getBoundingClientRect().right - left); }");
        var live = await sample.Calendar.Locator(".mc-mark[data-count]").CountAsync();

        var svg = await SvgAsync(sample);
        var height = SvgSize(svg)[1];
        var marks = MarkPattern().Matches(svg)
            .Select(x => (Column: Array.FindIndex(columns, right => Double.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture) < right), Down: Double.Parse(x.Groups[2].Value, CultureInfo.InvariantCulture) > height / 2d, Count: x.Groups[3].Value))
            .OrderBy(static x => x.Column)
            .ToArray();

        Assert.Equal([(4, true, "1"), (5, false, "1")], marks);
        await Expect(sample.Calendar.Locator(".mc-mark[data-count]")).ToHaveCountAsync(live);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task HourLabelsThatDoNotFitInTheWrittenHoursAreLeftOut(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var axis = await sample.Calendar.EvaluateAsync<double>("root => root.querySelector('.mc-columns').getBoundingClientRect().left - root.getBoundingClientRect().left");

        var items = HourLabels(await SvgAsync(sample), axis);
        await HoursAsync(sample, "fixed");
        var given = HourLabels(await SvgAsync(sample), axis);
        await HoursAsync(sample, "visible");
        var fitting = await sample.Calendar.Locator(".mc-body").EvaluateAsync<string[]>($"body => {{ body.scrollTop = {8 * HourHeight}; const top = body.getBoundingClientRect().top; const bottom = top + body.clientHeight; return [...body.querySelectorAll('.mc-time')].filter((label) => {{ const box = label.getBoundingClientRect(); return (box.top >= top) && (box.bottom <= bottom); }}).map((label) => label.textContent); }}");
        var visible = HourLabels(await SvgAsync(sample), axis);

        Assert.Equal(Hours(1, 23), items);
        Assert.Equal(Hours(8, 20), given);
        Assert.Equal("9:00", fitting[0]);
        Assert.Equal(fitting, visible);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AnItemCutAtTheTopOfTheWrittenHoursIsWrittenFromTheTopOfWhatIsLeft(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Page.SetViewportSizeAsync(1280, 600);
        await HoursAsync(sample, "visible");
        var top = await sample.Calendar.Locator(".mc-body").EvaluateAsync<double>($"body => {{ body.scrollTop = {(10 * HourHeight) + 32}; return body.scrollTop; }}");
        var cut = sample.Calendar.Locator(".mc-event", new LocatorLocatorOptions { HasText = "定例会議" });
        var before = await cut.EvaluateAsync<string>("item => item.style.paddingTop");

        var svg = await SvgAsync(sample);

        Assert.Equal((10 * HourHeight) + 32, top);
        Assert.Contains("定例", svg, StringComparison.Ordinal);
        Assert.Equal(before, await cut.EvaluateAsync<string>("item => item.style.paddingTop"));
    }

    [Fact]
    public async Task AFadedPastItemIsWrittenAsItIsShown()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await sample.ShowAsync("週");
        var meeting = sample.Calendar.Locator(".mc-event", new() { HasText = "定例会議" }).First;
        await Expect(meeting).ToHaveCSSAsync("background-color", "rgb(50, 116, 217)");
        var before = FadedPattern().Count(await SvgAsync(sample));

        await meeting.EvaluateAsync("element => element.classList.add('mc-past')");

        Assert.Equal(before + 1, FadedPattern().Count(await SvgAsync(sample)));
    }

    [Fact]
    public async Task ATitleWithoutRoomKeepsItsFirstLetterAsOnThePage()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await sample.ShowAsync("週");
        await Expect(sample.Calendar.Locator(".mc-event", new() { HasText = "定例会議" }).First).ToBeVisibleAsync();
        await sample.Page.AddStyleTagAsync(new() { Content = ".mussel-calendar .mc-event { width: 30px !important; }" });

        var svg = await SvgAsync(sample);

        Assert.Contains(">定…</", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(">…</", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("月")]
    [InlineData("2週")]
    public async Task TheLinesUnderTheWeeksAreWrittenWholeAndFadeWithTheirWeek(string view)
    {
        var sample = await OpenAsync(string.Empty, "server");
        await sample.ShowAsync(view);
        await Expect(sample.Calendar.Locator(".mc-week").First).ToBeVisibleAsync();
        await sample.Calendar.Locator(".mc-week").First.EvaluateAsync("element => { element.style.opacity = '0.5'; }");
        await sample.Calendar.Locator(".mc-week").Last.EvaluateAsync("element => { element.style.boxSizing = 'border-box'; element.style.height = '1px'; }");

        var lines = await sample.Page.EvaluateAsync<string[]>(
            """
            async () => {
                const module = await import('./_content/MusselCalendar/MusselCalendarExport.js');
                const root = document.querySelector('.mussel-calendar');
                await module.exportView(root, -1, 'svg', true, false, 1, 1, 0, 24);
                const text = await module.takeExport(root, -1).text();
                const svg = new DOMParser().parseFromString(text, 'image/svg+xml').documentElement;
                const area = root.getBoundingClientRect();
                const boxOf = (rect) => {
                    const [x, y, width, height] = ['x', 'y', 'width', 'height'].map((name) => Number(rect.getAttribute(name)));
                    return { left: x, top: y, right: x + width, bottom: y + height };
                };
                const holds = (outer, inner) => ['left', 'top'].every((side) => outer[side] <= inner[side] + 0.1) && ['right', 'bottom'].every((side) => outer[side] >= inner[side] - 0.1);
                return [...root.querySelectorAll('.mc-week')].map((week) => {
                    const box = week.getBoundingClientRect();
                    const line = { left: box.left - area.left, top: box.bottom - area.top - 1, right: box.right - area.left, bottom: box.bottom - area.top };
                    const rect = [...svg.querySelectorAll('g rect, svg > rect')].find((item) => holds(boxOf(item), line) && holds(line, boxOf(item)));
                    if (!rect) {
                        return 'missing';
                    }

                    let state = 'whole';
                    for (let group = rect.parentElement; group !== svg; group = group.parentElement) {
                        const clip = group.getAttribute('clip-path');
                        if ((clip !== null) && !holds(boxOf(svg.querySelector(`[id="${clip.slice(5, -1)}"] > rect`)), line)) {
                            return 'cut';
                        }

                        if (group.hasAttribute('opacity')) {
                            state = `whole ${group.getAttribute('opacity')}`;
                        }
                    }

                    return state;
                });
            }
            """);

        Assert.Equal(await sample.Calendar.Locator(".mc-week").CountAsync(), lines.Length);
        Assert.Equal("whole 0.5", lines[0]);
        Assert.All(lines[1..], static x => Assert.Equal("whole", x));
    }

    [Fact]
    public async Task TheDragPreviewAndTheDimmedItemAreLeftOut()
    {
        var sample = opened = await app.OpenAsync(string.Empty, "server");
        var page = sample.Page;
        await sample.ShowAsync("週");
        var lunch = sample.Calendar.Locator(".mc-event", new() { HasText = "ランチ" }).First;
        await Expect(lunch).ToBeVisibleAsync();
        await lunch.EvaluateAsync("element => element.scrollIntoView({ block: 'center' })");
        var plain = await ScriptSvgAsync(page);
        var box = await lunch.BoundingBoxAsync() ?? throw new InvalidOperationException("The item is not shown.");
        var (x, y) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + box.Width, y + (2 * HourHeight), new() { Steps = 5 });
        await Expect(sample.Previews).ToHaveCountAsync(1);
        await Expect(lunch).ToHaveClassAsync(new Regex("mc-dragging"));
        var dragging = await ScriptSvgAsync(page);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        Assert.Equal(IdPattern().Replace(plain, "mussel-"), IdPattern().Replace(dragging, "mussel-"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task APrintShowsOnlyThePictureOnOnePageAndEndsAfterThePrint(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var page = sample.Page;
        await RecordPrintsAsync(page);

        await page.Locator("[data-action=print]").ClickAsync();
        await page.WaitForFunctionAsync("() => window.printed.length === 1");

        var printed = await page.EvaluateAsync<int[]>("() => window.printed");
        Assert.Equal([1], printed);
        await Expect(page.Locator("body > .mussel-calendar-print")).ToBeHiddenAsync();
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        await Expect(page.Locator("body > .mussel-calendar-print svg")).ToBeVisibleAsync();
        await Expect(sample.Calendar).ToBeHiddenAsync();
        Assert.Equal(1, PageCount(await page.PdfAsync(new() { Width = "400px", Height = "300px" })));

        await page.EmulateMediaAsync(new() { Media = Media.Screen });
        await page.EvaluateAsync("() => window.dispatchEvent(new Event('afterprint'))");
        await Expect(page.Locator(".mussel-calendar-print")).ToHaveCountAsync(0);
        Assert.Equal(string.Empty, await PrintStyleAsync(page));
        await Expect(sample.Calendar).ToBeVisibleAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheNextPrintTakesThePlaceOfTheLastWithTheGivenOrientation(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var page = sample.Page;
        await RecordPrintsAsync(page);
        await page.Locator("[data-action=print]").ClickAsync();
        await page.WaitForFunctionAsync("() => window.printed.length === 1");
        var whole = await PrintedHeightAsync(page);

        await HoursAsync(sample, "fixed");
        await page.Locator("select[aria-label='用紙方向']").SelectOptionAsync("1");
        await page.Locator("[data-action=print]").ClickAsync();
        await page.WaitForFunctionAsync("() => window.printed.length === 2");

        await Expect(page.Locator("body > .mussel-calendar-print svg")).ToHaveCountAsync(1);
        Assert.Equal(10 * HourHeight, whole - await PrintedHeightAsync(page));
        Assert.Contains("@page { size: portrait; }", await PrintStyleAsync(page), StringComparison.Ordinal);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => [...document.querySelectorAll('style')].filter((style) => style.textContent.includes('.mussel-calendar-print')).length"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task APrintedScheduleGoesOnOverPagesWithADayAPictureUpright(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var page = sample.Page;
        await sample.ShowAsync("スケジュール");
        await Expect(sample.Calendar.Locator(".mc-schedule-day").First).ToBeVisibleAsync();
        await page.WaitForFunctionAsync("() => { const list = document.querySelector('.mc-schedule'); return list.scrollHeight - list.scrollTop >= list.clientHeight * 2; }");
        await RecordPrintsAsync(page);

        await page.Locator("[data-action=print]").ClickAsync();
        await page.WaitForFunctionAsync("() => window.printed.length === 1");

        var days = await sample.Calendar.Locator(".mc-schedule-day, .mc-schedule-empty").CountAsync();
        var printed = await page.EvaluateAsync<int[]>("() => window.printed");
        Assert.Equal([days], printed);
        Assert.Contains("@page { size: portrait; }", await PrintStyleAsync(page), StringComparison.Ordinal);
        Assert.True(PageCount(await page.PdfAsync(new() { Width = "600px", Height = "600px" })) > 1);
    }

    [Fact]
    public async Task ThePrintDialogOpensAfterTheScriptHasReturned()
    {
        var sample = await OpenAsync(string.Empty, "server");

        var counts = await sample.Page.EvaluateAsync<int[]>(
            """
            async () => {
                const module = await import('./_content/MusselCalendar/MusselCalendarExport.js');
                let printed = 0;
                window.print = () => { printed++; };
                module.printView(document.querySelector('.mussel-calendar'), 7, 21, 'auto');
                const before = printed;
                await new Promise((resolve) => setTimeout(resolve, 50));
                return [before, printed];
            }
            """);

        Assert.Equal([0, 1], counts);
    }

    [Fact]
    public async Task AnImageDroppedWhileItIsBuiltIsNotKept()
    {
        var sample = await OpenAsync(string.Empty, "server");

        var sizes = await sample.Page.EvaluateAsync<int[]>(
            """
            async () => {
                const { exportView, takeExport, dropExport } = await import('./_content/MusselCalendar/MusselCalendarExport.js');
                const root = document.querySelector('.mussel-calendar');
                const kept = exportView(root, -1, 'png', true, true, 1, 0.92, 0, 24);
                const dropped = exportView(root, -2, 'png', true, true, 1, 0.92, 0, 24);
                dropExport(root, -2);
                await Promise.all([kept, dropped]);
                return [takeExport(root, -1).size, takeExport(root, -1).size, takeExport(root, -2).size];
            }
            """);

        Assert.True(sizes[0] > 0);
        Assert.Equal([0, 0], sizes[1..]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AnImageTooLargeForTheBrowserGivesTheReason(string mode)
    {
        var sample = await OpenAsync("?scale=100", mode);

        await OpenMenuAsync(sample);
        await sample.Page.Locator("[data-action=export-png]").ClickAsync();

        await Expect(sample.Page.Locator(".export-message")).ToHaveTextAsync("画像が大きすぎるため、ブラウザーで描画できません。");
        await Expect(sample.Page.Locator("[data-mc-export]")).ToHaveCountAsync(0);
    }

    [GeneratedRegex("^<svg[^>]* width=\"([0-9]+)\" height=\"([0-9]+)\"")]
    private static partial Regex SizePattern();

    [GeneratedRegex("#9[89]b[9a]e[bc]", RegexOptions.IgnoreCase)]
    private static partial Regex FadedPattern();

    [GeneratedRegex("mussel-[0-9a-z]+-")]
    private static partial Regex IdPattern();

    [GeneratedRegex("<text x=\"([0-9.]+)\" y=\"([0-9.]+)\"[^>]* font-size=\"11\" font-weight=\"500\"[^>]*>([0-9]+)</text>")]
    private static partial Regex MarkPattern();

    [GeneratedRegex("<text x=\"([0-9.]+)\" y=\"([0-9.]+)\"[^>]*>([0-9]{1,2}:00)</text>")]
    private static partial Regex HourPattern();

    [GeneratedRegex(@"/Type\s*/Page(?![a-zA-Z])")]
    private static partial Regex PagePattern();

    private static int[] SvgSize(string svg)
    {
        var match = SizePattern().Match(svg);
        return [Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), Int32.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)];
    }

    private static string[] HourLabels(string svg, double axis) =>
        [.. HourPattern().Matches(svg).Where(x => Double.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture) < axis).Select(static x => x.Groups[3].Value)];

    private static string[] Hours(int first, int last) =>
        [.. Enumerable.Range(first, last - first + 1).Select(static x => String.Create(CultureInfo.InvariantCulture, $"{x}:00"))];

    private static int PageCount(byte[] pdf) => PagePattern().Count(Encoding.Latin1.GetString(pdf));

    private static int[] PngSize(byte[] png) => [BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4))];

    private static int FirstAlpha(byte[] png)
    {
        using var data = new MemoryStream();
        for (var offset = 8; offset < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset, 4));
            if (png.AsSpan(offset + 4, 4).SequenceEqual("IDAT"u8))
            {
                data.Write(png, offset + 8, length);
            }

            offset += length + 12;
        }

        data.Position = 0;
        using var pixels = new ZLibStream(data, CompressionMode.Decompress);
        var first = new byte[5];
        pixels.ReadExactly(first);
        return png[25] == 6 ? first[4] : 255;
    }

    private static int[] JpegSize(byte[] jpeg)
    {
        var offset = 2;
        while (jpeg[offset + 1] is not (0xC0 or 0xC1 or 0xC2))
        {
            offset += 2 + BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(offset + 2, 2));
        }

        return [BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(offset + 7, 2)), BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(offset + 5, 2))];
    }

    private static async Task<ViewState> StateAsync(SamplePage sample)
    {
        var values = await sample.Calendar.EvaluateAsync<double[]>("async root => { await new Promise(requestAnimationFrame); const scroller = root.querySelector('.mc-body, .mc-schedule, .mc-year'); return [Math.ceil(root.getBoundingClientRect().width - 0.05), scroller?.scrollTop ?? 0, root.querySelectorAll('.mc-mark[data-count]').length]; }").ConfigureAwait(true);
        return new ViewState((int)values[0], values[1], (int)values[2]);
    }

    private static async Task HoursAsync(SamplePage sample, string hours) =>
        await sample.Page.Locator("select[aria-label='出力する時間帯']").SelectOptionAsync(hours).ConfigureAwait(true);

    private static async Task RecordPrintsAsync(IPage page) =>
        await page.EvaluateAsync("() => { window.printed = []; window.print = () => { window.printed.push(document.querySelectorAll('body > .mussel-calendar-print svg').length); }; }").ConfigureAwait(true);

    private static Task<int> PrintedHeightAsync(IPage page) =>
        page.EvaluateAsync<int>("() => Number(document.querySelector('body > .mussel-calendar-print svg').getAttribute('height'))");

    private static Task<string> PrintStyleAsync(IPage page) =>
        page.EvaluateAsync<string>("() => [...document.querySelectorAll('style')].find((style) => style.textContent.includes('.mussel-calendar-print'))?.textContent ?? ''");

    private static Task<string> ScriptSvgAsync(IPage page) =>
        page.EvaluateAsync<string>("async () => { const module = await import('./_content/MusselCalendar/MusselCalendarExport.js'); const root = document.querySelector('.mussel-calendar'); await module.exportView(root, -1, 'svg', true, false, 1, 1, 0, 24); return await module.takeExport(root, -1).text(); }");

    private static async Task OpenMenuAsync(SamplePage sample)
    {
        await Expect(sample.Page.Locator("[data-action=export-svg]")).ToHaveCountAsync(0).ConfigureAwait(true);
        await sample.Page.Locator("[data-action=export] button").ClickAsync().ConfigureAwait(true);
        await Expect(sample.Page.Locator("[data-action=export-svg]")).ToBeVisibleAsync().ConfigureAwait(true);
    }

    private static async Task<string> SvgAsync(SamplePage sample) =>
        Encoding.UTF8.GetString(await DownloadAsync(sample, "svg", "calendar.svg").ConfigureAwait(true));

    private static async Task<byte[]> DownloadAsync(SamplePage sample, string format, string name)
    {
        await OpenMenuAsync(sample).ConfigureAwait(true);
        var download = await sample.Page.RunAndWaitForDownloadAsync(() => sample.Page.Locator($"[data-action=export-{format}]").ClickAsync()).ConfigureAwait(true);
        Assert.Equal(name, download.SuggestedFilename);
        var path = await download.PathAsync().ConfigureAwait(true);
        return await File.ReadAllBytesAsync(path).ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string query, string mode) =>
        opened = await app.OpenAsync($"export{query}", mode).ConfigureAwait(true);

    private readonly record struct ViewState(int Width, double Top, int Marks);
}
