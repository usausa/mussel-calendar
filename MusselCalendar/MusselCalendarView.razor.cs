namespace MusselCalendar;

using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselCalendar.Internal;

public sealed partial class MusselCalendarView : IAsyncDisposable
{
    internal const string ModulePath = "./_content/MusselCalendar/MusselCalendar.js";

    private const string DateFormat = "yyyy-MM-dd";

    private const string DateTimeFormat = "yyyy-MM-dd'T'HH:mm:ss";

    private const string DotClass = "mc-dot";

    private const string MarkUpClass = "mc-mark mc-mark-up";

    private const string MarkDownClass = "mc-mark mc-mark-down";

    private const string BlankClass = "mc-year-blank";

    private const int ShortHeight = 36;

    private const int FallbackLanes = 3;

    private const int FallbackMinutes = 60;

    private const int FallbackSlotMinutes = 15;

    private const int FallbackHourHeight = 48;

    private const int MinHeight = 14;

    private const int ShortestMinutes = 15;

    private const int ScheduleMissLimit = 12;

    private const int ScheduleChunk = 60;

    private readonly List<MonthWeek> weeks = [];

    private readonly string idPrefix = $"mc-{Guid.NewGuid():N}";

    private readonly HashSet<string> seenIds = new(StringComparer.Ordinal);

    private readonly HashSet<string> repeatedIds = new(StringComparer.Ordinal);

    private ElementReference element;

    private IJSObjectReference? module;

    private IJSObjectReference? instance;

    private DotNetObjectReference<CalendarScriptBridge>? self;

    private CultureInfo? givenCulture;

    private ITimer? timer;

    private CalendarRange range;

    private HourRange hours = HourRange.Whole;

    private List<CalendarItem> shownItems = [];

    private List<DateOnly> shownDays = [];

    private List<TimeColumn> columns = [];

    private List<BarSegment> allDayBars = [];

    private List<TimedSegment> timed = [];

    private List<(int Before, int After)> outside = [];

    private List<ScheduleDay> schedule = [];

    private int drawnDays;

    private CalendarDayMark?[] marks = [];

    private Dictionary<DateOnly, int> dayCounts = [];

    private int allDayLanes;

    private int fittedLanes = FallbackLanes;

    private int fitKey;

    private TimeZoneInfo? zone;

    private TimeProvider? datedClock;

    private bool dateGiven;

    private bool dated;

    private DateOnly today;

    private DateTime drawnAt;

    private DateTime nextEnd = DateTime.MaxValue;

    private DateOnly? yearFocus;

    private DayOfWeek weekStart;

    private DateOnly month;

    private DateOnly scheduleStart;

    private DateOnly? scheduleEnd;

    private int scheduleMisses;

    private DateOnly? awaitedEnd;

    private bool pendingFit;

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Parameter]
    public CalendarViewKind View { get; set; } = CalendarViewKind.Week;

    [Parameter]
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Parameter]
    public int DayCount { get; set; } = 4;

    [Parameter]
    public int WeekCount { get; set; } = 2;

    [Parameter]
    public DayOfWeek? FirstDayOfWeek { get; set; }

    [Parameter]
    public IReadOnlyCollection<DayOfWeek> HiddenDays { get; set; } = [];

    [Parameter]
    public bool ShowWeekNumbers { get; set; }

    [Parameter]
    public IReadOnlyList<CalendarItem> Items { get; set; } = [];

    [Parameter]
    public IReadOnlyList<CalendarResource> Resources { get; set; } = [];

    [Parameter]
    public Func<DateOnly, CalendarDayMark?>? DayMark { get; set; }

    [Parameter]
    public int SlotMinutes { get; set; } = 15;

    [Parameter]
    public int DefaultMinutes { get; set; } = 60;

    [Parameter]
    public int HourHeight { get; set; } = 48;

    [Parameter]
    public int StartHour { get; set; }

    [Parameter]
    public int EndHour { get; set; } = HourRange.HoursPerDay;

    [Parameter]
    public int ScrollHour { get; set; } = 8;

    [Parameter]
    public bool ShowScrollMarks { get; set; }

    [Parameter]
    public int MonthLanes { get; set; }

    [Parameter]
    public CalendarOverlapMode OverlapMode { get; set; } = CalendarOverlapMode.Columns;

    [Parameter]
    public bool ReadOnly { get; set; }

    [Parameter]
    public bool DimPast { get; set; }

    [Parameter]
    public string AllDayText { get; set; } = "All day";

    [Parameter]
    public string MoreFormat { get; set; } = "+{0}";

    [Parameter]
    public string EmptyText { get; set; } = "No events";

    [Parameter]
    public string ItemCountFormat { get; set; } = "Events: {0}";

    [Parameter]
    public string NeedsActionText { get; set; } = "Not responded";

    [Parameter]
    public string TentativeText { get; set; } = "Maybe";

    [Parameter]
    public string DeclinedText { get; set; } = "Declined";

    [Parameter]
    public string HourFormat { get; set; } = "H:mm";

    [Parameter]
    public string TimeFormat { get; set; } = "H:mm";

    [Parameter]
    public string? MonthDayFormat { get; set; }

    [Parameter]
    public string ScheduleDayFormat { get; set; } = "MMM, ddd";

    [Parameter]
    public string WeekdayFormat { get; set; } = "ddd";

    [Parameter]
    public TimeSpan? SecondaryOffset { get; set; }

    [Parameter]
    public string? TimeZoneText { get; set; }

    [Parameter]
    public string? SecondaryTimeZoneText { get; set; }

    [Parameter]
    public CultureInfo? Culture { get; set; }

    [Parameter]
    public TimeProvider? TimeProvider { get; set; }

    [Parameter]
    public EventCallback<CalendarSelectEventArgs> RangeSelected { get; set; }

    [Parameter]
    public EventCallback<CalendarItemEventArgs> ItemClicked { get; set; }

    [Parameter]
    public EventCallback<CalendarItemChangeEventArgs> ItemChanged { get; set; }

    [Parameter]
    public EventCallback<CalendarMoreEventArgs> MoreClicked { get; set; }

    [Parameter]
    public EventCallback<DateOnly> DayClicked { get; set; }

    [Parameter]
    public EventCallback<DateOnly> MonthClicked { get; set; }

    [Parameter]
    public EventCallback<CalendarDropEventArgs> Dropped { get; set; }

    [Parameter]
    public EventCallback<CalendarRange> ScheduleExtended { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    internal event Action? MinutePassed;

    internal CultureInfo FormatCulture { get; private set; } = CultureInfo.CurrentCulture;

    internal bool IsDisposed { get; private set; }

    private TimeProvider Clock => TimeProvider ?? TimeProvider.System;

    private DateTime Now => BrowserZone.Now(TimeProvider, zone);

    private int Slot => SlotMinutes > 0 ? SlotMinutes : FallbackSlotMinutes;

    private int PixelsPerHour => HourHeight > 0 ? HourHeight : FallbackHourHeight;

    private bool FitsLanes => MonthLanes <= 0;

    private int Lanes => FitsLanes ? fittedLanes : MonthLanes;

    private int FitKey => FitsLanes ? weeks.Count : 0;

    private string FitText => FitsLanes ? "true" : "false";

    private string ViewReadOnlyText => ReadOnly ? "true" : "false";

    private string DropText => Dropped.HasDelegate ? "true" : "false";

    private bool HasUndrawnDays => drawnDays < schedule.Count;

    private bool CanExtendSchedule => (View == CalendarViewKind.Schedule) && (scheduleMisses < ScheduleMissLimit) && (range.End < DateOnly.MaxValue);

    private string? ScheduleMoreText => HasUndrawnDays || CanExtendSchedule ? "true" : null;

    private int? GridScrollHour => View is CalendarViewKind.Day or CalendarViewKind.Week or CalendarViewKind.Days ? ScrollHour : null;

    private bool IsWeekGrid => View is CalendarViewKind.Month or CalendarViewKind.Weeks;

    private bool IsDual => SecondaryOffset.HasValue;

    private bool HasResources => Resources.Count > 0;

    private string? GutterStyle => HasResources ? "grid-row: 1 / span 2" : null;

    private string TimeGridClass => IsDual ? "mc-timegrid mc-dual" : "mc-timegrid";

    private DateOnly YearFocusDay => (yearFocus is { } day) && range.Contains(day) ? day : range.Contains(Date) ? Date : range.Start;

    private string RootClass => AdditionalAttributes?.GetValueOrDefault("class") is { } extra ? $"mussel-calendar {extra}" : "mussel-calendar";

    private string RootStyle
    {
        get
        {
            var style = String.Create(CultureInfo.InvariantCulture, $"--mussel-calendar-hour-height: {PixelsPerHour}px");
            return AdditionalAttributes?.GetValueOrDefault("style") is { } extra ? $"{style}; {extra}" : style;
        }
    }

    private RenderFragment NowLine => builder =>
    {
        builder.OpenComponent<CalendarNowLine>(0);
        builder.AddComponentParameter(1, nameof(CalendarNowLine.View), this);
        builder.CloseComponent();
    };

    public override Task SetParametersAsync(ParameterView parameters)
    {
        dateGiven |= parameters.TryGetValue<DateOnly>(nameof(Date), out _);
        return base.SetParametersAsync(parameters);
    }

    protected override void OnInitialized()
    {
        var second = Clock.GetLocalNow().Second;
        timer = Clock.CreateTimer(OnTick, null, TimeSpan.FromSeconds(60 - second), TimeSpan.FromMinutes(1));
    }

    protected override void OnParametersSet()
    {
        today = DateOnly.FromDateTime(Now);
        if (!dateGiven && (!dated || !ReferenceEquals(TimeProvider, datedClock)))
        {
            dated = true;
            datedClock = TimeProvider;
            Date = today;
        }

        var culture = Culture ?? CultureInfo.CurrentCulture;
        if (!ReferenceEquals(culture, givenCulture))
        {
            givenCulture = culture;
            FormatCulture = CalendarCulture.Gregorian(culture);
        }

        weekStart = FirstDayOfWeek ?? culture.DateTimeFormat.FirstDayOfWeek;
        range = CalendarRange.Of(View, Date, weekStart, View == CalendarViewKind.Weeks ? WeekCount : DayCount, HiddenDays);
        var known = schedule;
        if ((View != CalendarViewKind.Schedule) || (range.Start != scheduleStart))
        {
            scheduleStart = range.Start;
            scheduleEnd = null;
            scheduleMisses = 0;
            drawnDays = 0;
            known = [];
        }
        else if (scheduleEnd is { } end)
        {
            range = new CalendarRange(range.Start, end);
        }

        hours = HourRange.Of(StartHour, EndHour);
        shownDays = CalendarLayout.DaysOf(range.Start, range.Days, View is CalendarViewKind.Week or CalendarViewKind.Days ? HiddenDays : null);
        FindShownItems();
        weeks.Clear();
        columns = [];
        allDayBars = [];
        timed = [];
        outside = [];
        allDayLanes = 0;
        schedule = [];
        dayCounts = [];
        switch (View)
        {
            case CalendarViewKind.Month or CalendarViewKind.Weeks:
                month = CalendarRange.MonthOf(Date);
                BuildMonth();
                break;
            case CalendarViewKind.Schedule:
                schedule = CalendarLayout.BuildSchedule(shownItems, range);
                drawnDays = CalendarLayout.KeepDrawn(known, drawnDays, schedule, ScheduleChunk);
                if ((awaitedEnd is null) && (schedule.Count > known.Count))
                {
                    scheduleMisses = 0;
                }

                break;
            case CalendarViewKind.Year:
                dayCounts = CalendarLayout.CountDays(shownItems, range);
                break;
            default:
                columns = CalendarLayout.ColumnsOf(shownDays, Resources);
                allDayBars = HasResources
                    ? CalendarLayout.BuildResourceBars([.. shownItems.Where(CalendarLayout.InAllDayLane)], shownDays, Resources, out allDayLanes)
                    : CalendarLayout.BuildBars(shownItems.Where(CalendarLayout.InAllDayLane), shownDays, out allDayLanes);
                timed = CalendarLayout.BuildTimed(shownItems, columns, hours, ShortestMinutes, OverlapMode);
                if (ShowScrollMarks && hours.HidesHours)
                {
                    outside = CalendarLayout.CountOutside(shownItems, columns, hours);
                }

                break;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var key = FitKey;
        var fit = (key != fitKey) && (key > 0);
        fitKey = key;
        try
        {
            if (firstRender)
            {
                await AttachAsync().ConfigureAwait(true);
                return;
            }

            if (instance is null)
            {
                pendingFit |= fit;
                return;
            }

            if (fit)
            {
                await instance.InvokeVoidAsync("fit").ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        IsDisposed = true;
        exporter.Dispose();
        timer?.Dispose();
        await ReleaseAsync().ConfigureAwait(true);
        self?.Dispose();
    }

    internal async Task OnSelectAsync(string start, string until, bool allDay, double left, double top, double width, double height, string? resource)
    {
        if (!ReadOnly && TryParse(start, out var begin) && TryParse(until, out var end))
        {
            await RangeSelected.InvokeAsync(new CalendarSelectEventArgs(begin, end, allDay, new CalendarAnchor(left, top, width, height), KnownResource(resource))).ConfigureAwait(true);
        }
    }

    internal async Task OnDropAsync(string? value, string? duration, string start, bool allDay, double left, double top, double width, double height, string? resource)
    {
        if (!ReadOnly && TryParse(start, out var begin) && TryShift(begin, DropTicks(duration, allDay), out var end))
        {
            await Dropped.InvokeAsync(new CalendarDropEventArgs(value, begin, end, allDay, new CalendarAnchor(left, top, width, height), KnownResource(resource))).ConfigureAwait(true);
        }
    }

    internal async Task OnItemClickAsync(string id, double left, double top, double width, double height, string? resource)
    {
        if (Find(id) is { } item)
        {
            await ItemClicked.InvokeAsync(new CalendarItemEventArgs(item, new CalendarAnchor(left, top, width, height), KnownResource(resource))).ConfigureAwait(true);
        }
    }

    internal async Task OnMoveAsync(string id, string start, string? until, bool allDay, string? from, string? to)
    {
        var item = Find(id);
        if ((item is not null) && !item.ReadOnly && !ReadOnly && TryParse(start, out var begin) && TryEnd(item, begin, until, out var end))
        {
            await ItemChanged.InvokeAsync(new CalendarItemChangeEventArgs(item, DateTime.SpecifyKind(begin, item.Start.Kind), end, allDay, MoveResource(item, from, to))).ConfigureAwait(true);
        }
    }

    internal async Task OnResizeAsync(string id, string? start, string? until)
    {
        var item = Find(id);
        if ((item is not null) && !item.ReadOnly && !item.AllDay && !ReadOnly && TryEdge(start, item.Start, out var begin) && TryEdge(until, item.End, out var end) && (end > begin))
        {
            await ItemChanged.InvokeAsync(new CalendarItemChangeEventArgs(item, begin, end, false)).ConfigureAwait(true);
        }
    }

    internal Task OnResizeDaysAsync(string id, bool start, int days) =>
        Find(id) is { } item ? ResizeDaysAsync(item, start, days) : Task.CompletedTask;

    internal Task OnShiftAsync(string id, int days, string? from, string? to) =>
        Find(id) is { } item ? ShiftAsync(item, (Int128)days * TimeSpan.TicksPerDay, MoveResource(item, from, to)) : Task.CompletedTask;

    internal Task OnStepAsync(string id, int direction) =>
        Find(id) is { } item ? ShiftAsync(item, (Int128)StepDays(CalendarLayout.FirstDay(item), direction) * TimeSpan.TicksPerDay, item.ResourceIds) : Task.CompletedTask;

    internal Task OnStepTimeAsync(string id, string date, int direction) =>
        (Find(id) is { AllDay: false } item) && TryParseDate(date, out var day) ? ShiftAsync(item, StepTicks(item, day, direction), item.ResourceIds) : Task.CompletedTask;

    internal async Task OnExtendAsync(string id, string date, int direction)
    {
        var item = Find(id);
        if ((item is not null) && !item.ReadOnly && !item.AllDay && !ReadOnly && TryParseDate(date, out var day) && TryShift(item.End, ExtendTicks(item, day, direction), out var end) && (end != item.End) && ((direction > 0) || (end.Ticks - item.Start.Ticks >= SlotTicks(1))))
        {
            await ItemChanged.InvokeAsync(new CalendarItemChangeEventArgs(item, item.Start, end, false)).ConfigureAwait(true);
        }
    }

    internal Task OnExtendDaysAsync(string id, int direction) =>
        Find(id) is { } item ? ResizeDaysAsync(item, false, StepDays(CalendarLayout.EndDay(item).AddDays(-1), direction)) : Task.CompletedTask;

    internal void OnMonthLanes(int lanes)
    {
        if (!FitsLanes || (lanes < 1) || (lanes == fittedLanes))
        {
            return;
        }

        fittedLanes = lanes;
        if (IsWeekGrid)
        {
            BuildMonth();
            StateHasChanged();
        }
    }

    internal async Task ReportAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (JSDisconnectedException or OperationCanceledException))
        {
            if (!IsDisposed)
            {
                await DispatchExceptionAsync(ex).ConfigureAwait(true);
            }

            throw;
        }
    }

    private async Task AttachAsync()
    {
        try
        {
            module = await Runtime.InvokeAsync<IJSObjectReference>("import", ModulePath).ConfigureAwait(true);
            if (IsDisposed)
            {
                await ReleaseAsync().ConfigureAwait(true);
                return;
            }

            self = DotNetObjectReference.Create(new CalendarScriptBridge(this));
            var attached = await module.InvokeAsync<IJSObjectReference>("attach", element, self).ConfigureAwait(true);
            instance = attached;
            if (IsDisposed)
            {
                await ReleaseAsync().ConfigureAwait(true);
                return;
            }

            if (pendingFit)
            {
                pendingFit = false;
                await ScriptCalls.SendAsync(attached, "fit").ConfigureAwait(true);
            }

            if (!IsDisposed)
            {
                Locate(await attached.InvokeAsync<BrowserZone?>("ready").ConfigureAwait(true));
            }
        }
        catch (JSDisconnectedException)
        {
        }
    }

    private void Locate(BrowserZone? browser)
    {
        if (IsDisposed || (browser is null))
        {
            return;
        }

        zone = BrowserZone.Find(browser.Id, browser.Offset);
        if ((TimeProvider is null) && BrowserZone.DiffersFromServer(zone))
        {
            dated = false;
            OnParametersSet();
            StateHasChanged();
        }
    }

    private Task ReleaseAsync()
    {
        var attached = instance;
        var loaded = module;
        instance = null;
        module = null;
        return ScriptCalls.ReleaseAsync(attached, loaded);
    }

    private void BuildMonth()
    {
        weeks.Clear();
        for (var start = range.Start; start < range.End; start = start.AddDays(7))
        {
            var items = CalendarLayout.InRange(shownItems, new CalendarRange(start, start.AddDays(7)));
            weeks.Add(CalendarLayout.BuildMonthWeek(items, CalendarLayout.DaysOf(start, 7, HiddenDays), Lanes));
        }
    }

    internal async Task OnDayClickAsync(string date)
    {
        if (TryParseDate(date, out var day))
        {
            await DayClicked.InvokeAsync(day).ConfigureAwait(true);
        }
    }

    internal void OnYearFocus(string date)
    {
        if (TryParseDate(date, out var day))
        {
            yearFocus = day;
            StateHasChanged();
        }
    }

    internal async Task OnMoreClickAsync(string date, double left, double top, double width, double height)
    {
        if (!TryParseDate(date, out var day))
        {
            return;
        }

        var items = Items
            .Where(x => (CalendarLayout.FirstDay(x) <= day) && (day < CalendarLayout.EndDay(x)))
            .OrderBy(static x => !x.AllDay)
            .ThenBy(static x => x.Start)
            .ToList();
        await MoreClicked.InvokeAsync(new CalendarMoreEventArgs(day, items, new CalendarAnchor(left, top, width, height))).ConfigureAwait(true);
    }

    internal async Task OnScheduleEndAsync()
    {
        if (HasUndrawnDays)
        {
            drawnDays = CalendarLayout.DrawMore(schedule, drawnDays, ScheduleChunk);
            StateHasChanged();
            return;
        }

        if (!CanExtendSchedule)
        {
            return;
        }

        var known = schedule;
        var end = DateOnly.FromDayNumber(Math.Min(range.End.DayNumber + CalendarRange.ScheduleDays, DateOnly.MaxValue.DayNumber));
        scheduleEnd = end;
        range = new CalendarRange(range.Start, end);
        FindShownItems();
        schedule = CalendarLayout.BuildSchedule(shownItems, range);
        var kept = CalendarLayout.KeepDrawn(known, known.Count, schedule, 0);
        drawnDays = kept;
        awaitedEnd = end;
        try
        {
            await ScheduleExtended.InvokeAsync(range).ConfigureAwait(true);
        }
        finally
        {
            if (awaitedEnd == end)
            {
                awaitedEnd = null;
            }
        }

        if (scheduleEnd == end)
        {
            scheduleMisses = schedule.Count > known.Count ? 0 : scheduleMisses + 1;
            drawnDays = Math.Max(drawnDays, CalendarLayout.DrawMore(schedule, Math.Min(kept, schedule.Count), ScheduleChunk));
        }

        StateHasChanged();
    }

    private void OnTick(object? state) =>
        _ = InvokeAsync(() =>
        {
            var now = Now;
            var day = DateOnly.FromDateTime(now);
            if ((day == today) && (now < nextEnd))
            {
                MinutePassed?.Invoke();
                return;
            }

            today = day;
            StateHasChanged();
        });

    private void Building()
    {
        if (exporter.Building())
        {
            drawnDays = schedule.Count;
        }

        MarkDays();
        nextEnd = DateTime.MaxValue;
        if (!DimPast || (View == CalendarViewKind.Year))
        {
            return;
        }

        drawnAt = Now;
        foreach (var item in shownItems)
        {
            var end = CalendarLayout.EndTime(item);
            if ((end > drawnAt) && (end < nextEnd))
            {
                nextEnd = end;
            }
        }
    }

    private void MarkDays()
    {
        if (columns.Count == 0)
        {
            return;
        }

        if (marks.Length != shownDays.Count)
        {
            marks = new CalendarDayMark?[shownDays.Count];
        }

        for (var i = 0; i < marks.Length; i++)
        {
            marks[i] = DayMark?.Invoke(shownDays[i]);
        }
    }

    private CalendarDayMark? ColumnMark(int column) => marks[column * marks.Length / columns.Count];

    private string PastClass(string css, CalendarItem item) => DimPast && (CalendarLayout.EndTime(item) <= drawnAt) ? css + " mc-past" : css;

    private async Task ShiftAsync(CalendarItem item, Int128 offset, IReadOnlyList<string> resourceIds)
    {
        if ((offset == 0) && ReferenceEquals(resourceIds, item.ResourceIds))
        {
            return;
        }

        if (!item.ReadOnly && !ReadOnly && TryShift(item.Start, offset, out var start) && TryShift(item.End, offset, out var end))
        {
            await ItemChanged.InvokeAsync(new CalendarItemChangeEventArgs(item, start, end, item.AllDay, resourceIds)).ConfigureAwait(true);
        }
    }

    private async Task ResizeDaysAsync(CalendarItem item, bool start, int days)
    {
        if (!item.ReadOnly && !ReadOnly && TryResizeDays(item, start, days, out var begin, out var end) && (end > begin))
        {
            await ItemChanged.InvokeAsync(new CalendarItemChangeEventArgs(item, begin, end, item.AllDay)).ConfigureAwait(true);
        }
    }

    private IReadOnlyList<string> MoveResource(CalendarItem item, string? from, string? to)
    {
        var ids = item.ResourceIds;
        if ((from is null) || (KnownResource(to) is not { } target) || String.Equals(from, target, StringComparison.Ordinal) || !ids.Contains(from) || ids.Contains(target))
        {
            return ids;
        }

        return [.. ids.Select(x => String.Equals(x, from, StringComparison.Ordinal) ? target : x)];
    }

    private string? KnownResource(string? id) =>
        (id is not null) && Resources.Any(x => String.Equals(x.Id, id, StringComparison.Ordinal)) ? id : null;

    private int StepDays(DateOnly first, int direction)
    {
        var step = direction < 0 ? -1 : 1;
        var hidden = View is CalendarViewKind.Week or CalendarViewKind.Days or CalendarViewKind.Month or CalendarViewKind.Weeks ? CalendarRange.HiddenMask(HiddenDays) : 0;
        var number = first.DayNumber + step;
        while ((number > 0) && (number < DateOnly.MaxValue.DayNumber) && CalendarRange.IsHidden(hidden, DateOnly.FromDayNumber(number).DayOfWeek))
        {
            number += step;
        }

        return number - first.DayNumber;
    }

    private long StepTicks(CalendarItem item, DateOnly day, int direction)
    {
        var step = SlotTicks(direction);
        if (!hours.HidesHours)
        {
            return step;
        }

        var end = item.End > item.Start ? item.End.Ticks : item.Start.Ticks + SlotTicks(1);
        return Math.Clamp(step, Math.Min(hours.StartTicks(day) - item.Start.Ticks, 0), Math.Max(hours.EndTicks(day) - end, 0));
    }

    private long ExtendTicks(CalendarItem item, DateOnly day, int direction)
    {
        var step = SlotTicks(direction);
        if (!hours.HidesHours)
        {
            return step;
        }

        var end = item.End.Ticks;
        return direction < 0
            ? Math.Max(step, Math.Min(hours.StartTicks(day) + SlotTicks(1) - end, 0))
            : Math.Min(step, Math.Max(hours.EndTicks(day) - end, 0));
    }

    private long SlotTicks(int direction) => (direction < 0 ? -Slot : Slot) * TimeSpan.TicksPerMinute;

    private CalendarItem? Find(string id) => Items.FirstOrDefault(x => String.Equals(x.Id, id, StringComparison.Ordinal));

    private static bool TryParse(string value, out DateTime time) =>
        DateTime.TryParseExact(value, DateTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    private static bool TryShift(DateTime value, Int128 ticks, out DateTime result)
    {
        var shifted = value.Ticks + ticks;
        var fits = (shifted >= DateTime.MinValue.Ticks) && (shifted <= DateTime.MaxValue.Ticks);
        result = fits ? new DateTime((long)shifted, value.Kind) : default;
        return fits;
    }

    private static bool TryResizeDays(CalendarItem item, bool start, int days, out DateTime begin, out DateTime end)
    {
        var offset = (Int128)days * TimeSpan.TicksPerDay;
        begin = item.Start;
        end = item.End;
        if (item.AllDay)
        {
            var last = CalendarLayout.EndDay(item).ToDateTime(TimeOnly.MinValue, item.End.Kind);
            begin = start ? item.Start.Date : begin;
            end = start && (end > last) ? end : last;
        }

        return start ? TryShift(begin, offset, out begin) : TryShift(end, offset, out end);
    }

    private Int128 DropTicks(string? duration, bool allDay)
    {
        var minutes = DefaultMinutes > 0 ? DefaultMinutes : FallbackMinutes;
        var ticks = Int64.TryParse(duration, NumberStyles.None, CultureInfo.InvariantCulture, out var given) && (given > 0) ? given : (Int128)minutes * TimeSpan.TicksPerMinute;
        return allDay ? Int128.Max((ticks + TimeSpan.TicksPerDay - 1) / TimeSpan.TicksPerDay, 1) * TimeSpan.TicksPerDay : ticks;
    }

    private static bool TryEnd(CalendarItem item, DateTime begin, string? until, out DateTime end) =>
        until is null ? TryShift(item.End, (Int128)begin.Ticks - item.Start.Ticks, out end) : TryEdge(until, item.End, out end);

    private static bool TryEdge(string? value, DateTime current, out DateTime edge)
    {
        if (value is null)
        {
            edge = current;
            return true;
        }

        var read = TryParse(value, out var time);
        edge = DateTime.SpecifyKind(time, current.Kind);
        return read;
    }

    private static bool TryParseDate(string value, out DateOnly day) =>
        DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    private static int WeeksOf(int offset, int days) => (offset + days + 6) / 7;

    private static string IsoDate(DateOnly day) => day.ToString("O", CultureInfo.InvariantCulture);

    private static string IsoDateTime(DateTime value) => value.ToString("s", CultureInfo.InvariantCulture);

    private static string? TimedStart(CalendarItem item) => item.AllDay ? null : IsoDateTime(item.Start);

    private static string? TimedEnd(CalendarItem item) => item.AllDay ? null : IsoDateTime(item.End);

    private string ReadOnlyText(CalendarItem item) => ReadOnly || item.ReadOnly ? "true" : "false";

    private string? KeyOf(CalendarItem item) => repeatedIds.Contains(item.Id) ? null : item.Id;

    private static string ColorStyle(CalendarItem item, CalendarResource? resource = null) =>
        (item.Color is { } color) && CalendarColor.IsSafe(color) ? $"--mc-color: {color};" : ResourceColor(resource);

    private static string ResourceColor(CalendarResource? resource) =>
        (resource?.Color is { } color) && CalendarColor.IsSafe(color) ? $"--mc-color: {color};" : string.Empty;

    private void FindShownItems()
    {
        shownItems = CalendarLayout.InRange(Items, range);
        seenIds.Clear();
        repeatedIds.Clear();
        foreach (var item in shownItems)
        {
            if (!seenIds.Add(item.Id))
            {
                repeatedIds.Add(item.Id);
            }
        }
    }

    private string WeekdayName(DateOnly day) => FormatCulture.DateTimeFormat.GetAbbreviatedDayName(day.DayOfWeek);

    private string WeekdayText(DateOnly day) => day.ToString(WeekdayFormat, FormatCulture);

    private string DayLabel(DateOnly day) => day.ToString("D", FormatCulture);

    private string HourText(int hour) => new DateTime(2000, 1, 1, hour, 0, 0, DateTimeKind.Unspecified).ToString(HourFormat, FormatCulture);

    private string SecondaryHourText(int hour)
    {
        var offset = (int)Math.Round(SecondaryOffset.GetValueOrDefault().TotalMinutes);
        var minutes = (hour * 60) + offset;
        minutes = ((minutes % CalendarLayout.MinutesPerDay) + CalendarLayout.MinutesPerDay) % CalendarLayout.MinutesPerDay;
        var format = offset % 60 == 0 ? HourFormat : TimeFormat;
        return new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Unspecified).AddMinutes(minutes).ToString(format, FormatCulture);
    }

    private string ScheduleDayClass(DateOnly day) => day == today ? "mc-schedule-day mc-today" : "mc-schedule-day";

    private string ScheduleDayText(DateOnly day) => day.ToString(ScheduleDayFormat, FormatCulture);

    private string ScheduleTimeText(CalendarItem item, DateOnly day)
    {
        if (CalendarLayout.CoversDay(item, day))
        {
            return AllDayText;
        }

        var start = day.ToDateTime(TimeOnly.MinValue);
        var startsToday = item.Start >= start;
        var endsToday = item.End <= start.AddDays(1);
        if (startsToday && endsToday)
        {
            return RangeText(item);
        }

        return startsToday ? $"{TimeText(item.Start)} –" : $"– {TimeText(item.End)}";
    }

    private string MonthName(DateOnly day) => FormatCulture.DateTimeFormat.GetMonthName(day.Month);

    private string ShortestDayName(int index) => FormatCulture.DateTimeFormat.GetShortestDayName((DayOfWeek)(((int)weekStart + index) % 7));

    private string DayName(int index) => FormatCulture.DateTimeFormat.GetDayName((DayOfWeek)(((int)weekStart + index) % 7));

    private string? CurrentText(DateOnly day) => day == today ? "date" : null;

    private string YearDayClass(DateOnly day)
    {
        var css = dayCounts.ContainsKey(day) ? "mc-year-day mc-marked" : "mc-year-day";
        return day == today ? css + " mc-today" : css;
    }

    private string YearTabIndex(DateOnly day) => day == YearFocusDay ? "0" : "-1";

    private string YearDayLabel(DateOnly day) =>
        dayCounts.TryGetValue(day, out var count)
            ? $"{DayLabel(day)}, {String.Format(FormatCulture, ItemCountFormat, count)}"
            : DayLabel(day);

    private string TimeText(DateTime value) => value.ToString(TimeFormat, FormatCulture);

    private string RangeText(CalendarItem item) => $"{TimeText(item.Start)} – {TimeText(item.End)}";

    private string MoreText(int count) => String.Format(FormatCulture, MoreFormat, count);

    private bool IsOutside(DateOnly day) => (View == CalendarViewKind.Month) && (day.Month != month.Month);

    private bool NamesMonth(DateOnly day) => (day.Day == 1) || ((View == CalendarViewKind.Weeks) && (day == weeks[0].Days[0]));

    private string MonthDateText(DateOnly day) => NamesMonth(day) ? day.ToString(MonthDayFormat ?? (CalendarCulture.IsDayFirst(FormatCulture) ? "d/M" : "M/d"), FormatCulture) : day.Day.ToString(FormatCulture);

    private string ItemLabel(CalendarItem item)
    {
        var label = item.AllDay
            ? $"{item.Title}, {AllDayText}"
            : $"{item.Title}, {item.Start.ToString("g", FormatCulture)} – {item.End.ToString("g", FormatCulture)}";
        if (!String.IsNullOrEmpty(item.Location))
        {
            label = $"{label}, {item.Location}";
        }

        return ResponseText(item.Response) is { Length: > 0 } response ? $"{label}, {response}" : label;
    }

    private string? ResponseText(CalendarResponse response) =>
        response switch
        {
            CalendarResponse.NeedsAction => NeedsActionText,
            CalendarResponse.Tentative => TentativeText,
            CalendarResponse.Declined => DeclinedText,
            _ => null
        };

    private static string? ResponseName(CalendarItem item) =>
        item.Response switch
        {
            CalendarResponse.NeedsAction => "needs-action",
            CalendarResponse.Tentative => "tentative",
            CalendarResponse.Declined => "declined",
            _ => null
        };

    private string DayHeadClass(DateOnly day) => day == today ? "mc-day-head mc-today" : "mc-day-head";

    private string MonthCellClass(DateOnly day, CalendarDayMark? mark)
    {
        var css = IsOutside(day) ? "mc-cell mc-month-cell mc-outside" : OffClass("mc-cell mc-month-cell", mark);
        css = String.IsNullOrEmpty(mark?.Note) ? css : css + " mc-noted";
        return day == today ? css + " mc-today" : css;
    }

    private string AllDayCellClass(int column) => OffClass("mc-cell mc-allday-cell", ColumnMark(column));

    private static string ColumnClass(CalendarDayMark? mark) => mark switch
    {
        { Off: true } => "mc-column mc-off",
        { WorkStart: { } start, WorkEnd: { } end } when start < end => "mc-column mc-work",
        { WorkStart: { } start, WorkEnd: { } end } when start > end => "mc-column mc-work mc-work-night",
        _ => "mc-column"
    };

    private string? WorkStyle(CalendarDayMark? mark) =>
        (mark is { Off: false, WorkStart: { } start, WorkEnd: { } end }) && (start != end)
            ? $"--mc-work-start: {HoursPercent(start)}%; --mc-work-end: {HoursPercent(end)}%"
            : null;

    private string HoursPercent(TimeOnly time) =>
        Math.Clamp((time.ToTimeSpan().TotalMinutes - hours.StartMinute) * 100 / hours.Minutes, 0, 100).ToString("0.###", CultureInfo.InvariantCulture);

    private string? OutsideText(int column, bool before)
    {
        if (column >= outside.Count)
        {
            return null;
        }

        var count = before ? outside[column].Before : outside[column].After;
        return count > 0 ? count.ToString(CultureInfo.InvariantCulture) : null;
    }

    private static string OffClass(string css, CalendarDayMark? mark) => mark is { Off: true } ? css + " mc-off" : css;

    private string? DateStyle(DateOnly day, CalendarDayMark? mark) => day == today ? null : CalendarColor.DateStyle(mark);

    private string? MonthDateStyle(DateOnly day, CalendarDayMark? mark) => IsOutside(day) ? null : DateStyle(day, mark);

    private static bool IsChip(BarSegment bar) => !bar.Item.AllDay && (CalendarLayout.DayCount(bar.Item) == 1);

    private string BarClass(BarSegment bar)
    {
        var css = bar.IsStart ? "mc-bar" : "mc-bar mc-continues-left";
        css = bar.IsEnd ? css : css + " mc-continues-right";
        return PastClass(css, bar.Item);
    }

    private string MonthBarClass(BarSegment bar) => IsChip(bar) ? PastClass("mc-bar mc-chip", bar.Item) : BarClass(bar);

    private static string BarStyle(BarSegment bar, int columnOffset, int laneOffset) =>
        String.Create(CultureInfo.InvariantCulture, $"grid-column: {bar.Column + columnOffset} / span {bar.Span}; grid-row: {bar.Lane + laneOffset}; {ColorStyle(bar.Item, bar.Resource)}");

    private string? BarKey(BarSegment bar) => bar.Resource is null ? KeyOf(bar.Item) : null;

    private string? DayHeadStyle(int index) =>
        HasResources ? String.Create(CultureInfo.InvariantCulture, $"grid-row: 1; grid-column: {(index * Resources.Count) + 2} / span {Resources.Count}") : null;

    private static string ResourceHeadStyle(int index, CalendarResource resource) =>
        String.Create(CultureInfo.InvariantCulture, $"grid-row: 2; grid-column: {index + 2}; {ResourceColor(resource)}");

    private string EventClass(TimedSegment segment)
    {
        var css = IsShort(segment) ? "mc-event mc-short" : "mc-event";
        css = segment.IsStart ? css : css + " mc-continues-up";
        css = segment.IsEnd ? css : css + " mc-continues-down";
        return PastClass(css, segment.Item);
    }

    private bool IsShort(TimedSegment segment) => (segment.EndMinute - segment.StartMinute) * PixelsPerHour / 60.0 < ShortHeight;

    private bool ShowsLocation(TimedSegment segment) => !String.IsNullOrEmpty(segment.Item.Location) && !IsShort(segment);

    private string EventStyle(TimedSegment segment, CalendarResource? resource)
    {
        var height = Math.Max((segment.EndMinute - segment.StartMinute) * PixelsPerHour / 60.0, MinHeight);
        var top = Math.Max(Math.Min((segment.StartMinute - hours.StartMinute) * PixelsPerHour / 60.0, (hours.Hours * PixelsPerHour) - height), 0);
        var left = segment.Left * 100;
        var width = segment.Width * 100;
        return String.Create(
            CultureInfo.InvariantCulture,
            $"top: {Number(top)}px; height: {Number(height)}px; left: calc({Number(left)}% + 1px); width: calc({Number(width)}% - 4px); z-index: {segment.Layer + 1}; {ColorStyle(segment.Item, resource)}");
    }

    internal string? NowTop()
    {
        var minutes = Now.TimeOfDay.TotalMinutes - hours.StartMinute;
        return (minutes >= 0) && (minutes < hours.Minutes) ? Number(minutes * PixelsPerHour / 60.0) : null;
    }

    private static string Number(double value)
    {
        var rounded = Math.Round(value, 2, MidpointRounding.AwayFromZero);
        return Double.IsInteger(rounded) ? ((int)rounded).ToString(CultureInfo.InvariantCulture) : rounded.ToString(CultureInfo.InvariantCulture);
    }
}
