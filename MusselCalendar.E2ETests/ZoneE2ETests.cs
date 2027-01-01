namespace MusselCalendar.E2ETests;

using System.Globalization;
using System.Text.RegularExpressions;

using Microsoft.Playwright;

using static Microsoft.Playwright.Assertions;

public sealed class ZoneE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const string Today = "() => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`; }";

    private static readonly string[] Zones = ["Australia/Darwin", "Asia/Singapore", "UTC", "America/New_York", "America/Los_Angeles"];

    private SamplePage? opened;

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData("server", "Pacific/Kiritimati")]
    [InlineData("server", "Pacific/Pago_Pago")]
    [InlineData("wasm", "Pacific/Kiritimati")]
    [InlineData("wasm", "Pacific/Pago_Pago")]
    public async Task TodayIsTheDayOfTheBrowser(string mode, string zone)
    {
        opened = await app.OpenAsync(string.Empty, mode, zone: zone);
        var today = await opened.Page.EvaluateAsync<string>(Today);
        await opened.ShowAsync("年");

        await Expect(opened.Page.Locator(".mussel-mini-month td[aria-current='date']").First).ToHaveAttributeAsync("data-date", today);
        var year = Int32.Parse(today[..4], CultureInfo.InvariantCulture);
        if ((mode == "server") && (year != DateTime.Today.Year))
        {
            await opened.Page.GetByRole(AriaRole.Button, new() { Name = year > DateTime.Today.Year ? "次へ" : "前へ" }).ClickAsync();
        }

        await Expect(opened.Calendar.Locator("td[aria-current='date']")).ToHaveAttributeAsync("data-date", today);
    }

    [Theory]
    [InlineData("server")]
    [InlineData("wasm")]
    public async Task TheLineOfTheTimeIsAtTheTimeOfTheBrowser(string mode)
    {
        var now = DateTimeOffset.UtcNow;
        var zone = Zones.First(x =>
        {
            var found = TimeZoneInfo.FindSystemTimeZoneById(x);
            return (found.GetUtcOffset(now) != TimeZoneInfo.Local.GetUtcOffset(now)) && (TimeZoneInfo.ConvertTime(now, found).Date == now.LocalDateTime.Date);
        });
        opened = await app.OpenAsync(string.Empty, mode, zone: zone);
        await opened.ShowAsync("日");

        await Expect(opened.Calendar.Locator(".mc-day-head")).ToHaveClassAsync(new Regex(@"\bmc-today\b"));
        await opened.Page.WaitForFunctionAsync("() => { const line = document.querySelector('.mussel-calendar .mc-now'); const now = new Date(); return (line !== null) && (Math.abs(parseFloat(line.style.top) - (((now.getHours() * 60) + now.getMinutes()) * 0.8)) <= 2); }", null, new() { Timeout = 5_000 });
    }
}
