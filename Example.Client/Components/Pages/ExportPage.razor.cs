namespace Example.Client.Components.Pages;

using Example.Client.Models;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

public sealed partial class ExportPage
{
    private const string FixedHours = "fixed";

    private static readonly CalendarDayMark Holiday = new() { Label = "祝日", Off = true, Color = "#d93025" };

    private static readonly CalendarDayMark DayOff = new() { Off = true };

    private readonly DateOnly date = DateOnly.FromDateTime(DateTime.Today);

    private readonly List<CalendarItem> items = [];

    private readonly HashSet<DateOnly> holidays = [];

    private MusselCalendarView calendar = default!;

    private CalendarViewKind view = CalendarViewKind.Week;

    private string hours = "items";

    private CalendarPrintOrientation orientation;

    private string? message;

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [SupplyParameterFromQuery(Name = "scale")]
    public double? Scale { get; set; }

    [SupplyParameterFromQuery(Name = "background")]
    public string? Background { get; set; }

    private double ImageScale => Scale ?? 2;

    private CalendarExportBackground BackgroundMode => Background == "transparent" ? CalendarExportBackground.Transparent : CalendarExportBackground.Theme;

    private CalendarExportHours HoursMode => hours == "visible" ? CalendarExportHours.Visible : CalendarExportHours.Items;

    private int? StartHour => hours == FixedHours ? 7 : null;

    private int? EndHour => hours == FixedHours ? 21 : null;

    protected override void OnInitialized()
    {
        var calendars = SampleData.CreateCalendars();
        foreach (var item in SampleData.CreateItems(calendars, date))
        {
            items.Add(item);
            if (item.ResourceIds.Contains(calendars[2].Name))
            {
                holidays.Add(DateOnly.FromDateTime(item.Start));
            }
        }
    }

    private CalendarDayMark? MarkOf(DateOnly day)
    {
        if (holidays.Contains(day))
        {
            return Holiday;
        }

        return day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? DayOff : null;
    }

    private void OnHoursChanged(ChangeEventArgs e) => hours = (string?)e.Value ?? string.Empty;

    private void OnOrientationChanged(ChangeEventArgs e) =>
        orientation = (CalendarPrintOrientation)Int32.Parse((string)e.Value!, CultureInfo.InvariantCulture);

    private Task ExportSvgAsync() =>
        SaveAsync(() => calendar.ExportSvgAsync(new CalendarSvgExportOptions { Background = BackgroundMode, Hours = HoursMode, StartHour = StartHour, EndHour = EndHour }), "calendar.svg", "image/svg+xml");

    private Task ExportImageAsync(CalendarImageFormat format)
    {
        var png = format == CalendarImageFormat.Png;
        return SaveAsync(() => calendar.ExportImageAsync(new CalendarImageExportOptions { Format = format, Background = BackgroundMode, Scale = ImageScale, Hours = HoursMode, StartHour = StartHour, EndHour = EndHour }), png ? "calendar.png" : "calendar.jpg", png ? "image/png" : "image/jpeg");
    }

    private async Task PrintAsync()
    {
        message = null;
        try
        {
            await calendar.PrintAsync(new CalendarPrintOptions { Hours = HoursMode, StartHour = StartHour, EndHour = EndHour, Orientation = orientation });
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSException)
        {
            message = "印刷できませんでした。";
        }
    }

    private async Task SaveAsync(Func<Task<CalendarExportResult>> export, string fileName, string type)
    {
        message = null;
        CalendarExportResult result;
        try
        {
            result = await export();
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSException)
        {
            message = "エクスポートできませんでした。";
            return;
        }

        if (result.Error == CalendarExportError.TooLarge)
        {
            message = "画像が大きすぎるため、ブラウザーで描画できません。";
            return;
        }

        if (result.Content is not { } content)
        {
            return;
        }

        await using (content)
        {
            using var stream = new DotNetStreamReference(content, true);
            try
            {
                await using var module = await Runtime.InvokeAsync<IJSObjectReference>("import", "./js/download.js");
                await module.InvokeVoidAsync("download", fileName, type, stream);
            }
            catch (JSDisconnectedException)
            {
            }
        }
    }
}
