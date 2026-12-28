namespace Example.Client.Components.Pages;

using Example.Client.Models;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

public sealed partial class CalendarPage
{
    private const string DefaultColor = "#039be5";

    private const int DayCount = 4;

    private const int WeekCount = 2;

    private static readonly CalendarDayMark Holiday = new() { Label = "祝日", Off = true, Color = "#d93025" };

    private static readonly CalendarDayMark DayOff = new() { Off = true };

    private static readonly CalendarDayMark WorkDay = new() { WorkStart = new TimeOnly(9, 0), WorkEnd = new TimeOnly(18, 0) };

    private static readonly DayOfWeek[] Weekend = [DayOfWeek.Saturday, DayOfWeek.Sunday];

    private readonly IReadOnlyList<SampleCalendar> calendars = SampleData.CreateCalendars();

    private readonly List<CalendarItem> items = [];

    private readonly List<SampleTask> tasks = [.. SampleData.CreateTasks()];

    private readonly HashSet<DateOnly> holidays = [];

    private CalendarViewKind view = CalendarViewKind.Month;

    private DateOnly date = DateOnly.FromDateTime(DateTime.Today);

    private DayOfWeek firstDayOfWeek = DayOfWeek.Sunday;

    private CalendarOverlapMode overlapMode = CalendarOverlapMode.Columns;

    private bool weekendHidden;

    private bool weekNumbers;

    private bool sideBySide;

    private bool secondary;

    private bool readOnly;

    private bool workHours;

    private bool dayHours;

    private bool scrollMarks;

    private bool dimPast;

    private bool rokuyo;

    private CalendarRange? scheduleRange;

    private CalendarSelectEventArgs? draft;

    private string draftTitle = string.Empty;

    private SampleCalendar? draftCalendar;

    private CalendarItemEventArgs? selected;

    private CalendarMoreEventArgs? more;

    private IReadOnlyCollection<DayOfWeek> HiddenDays => weekendHidden ? Weekend : [];

    private int Count => view == CalendarViewKind.Weeks ? WeekCount : DayCount;

    private CalendarRange Range =>
        (view == CalendarViewKind.Schedule) && (scheduleRange is { } extended) ? extended : CalendarRange.Of(view, date, firstDayOfWeek, Count, HiddenDays);

    private List<CalendarItem> VisibleItems => [.. items.Where(x => x.ResourceIds.Any(id => CalendarOf(id)?.Visible == true))];

    private List<CalendarResource> Resources =>
        sideBySide ? [.. calendars.Where(static x => x.Visible).Select(static x => new CalendarResource { Id = x.Name, Title = x.Name, Color = x.Color })] : [];

    private SampleCalendar HolidayCalendar => calendars[2];

    private IEnumerable<SampleCalendar> ShownWritableCalendars => calendars.Where(static x => x.Visible && !x.ReadOnly);

    private SampleCalendar? TaskCalendar => ShownWritableCalendars.FirstOrDefault();

    private string TaskColor => (TaskCalendar ?? calendars[0]).Color;

    private TimeSpan LocalOffset => TimeZoneInfo.Local.GetUtcOffset(Range.StartTime);

    private TimeSpan? SecondaryOffset => secondary ? -LocalOffset : null;

    private string LocalZoneText
    {
        get
        {
            var offset = LocalOffset.Duration();
            var sign = LocalOffset < TimeSpan.Zero ? "-" : "+";
            return offset.Minutes == 0
                ? String.Create(CultureInfo.InvariantCulture, $"UTC{sign}{offset.Hours}")
                : String.Create(CultureInfo.InvariantCulture, $"UTC{sign}{offset.Hours}:{offset.Minutes:00}");
        }
    }

    private string Title
    {
        get
        {
            var culture = CultureInfo.CurrentCulture;
            var range = Range;
            var first = range.Start;
            if (view == CalendarViewKind.Day)
            {
                return first.ToString("yyyy年M月d日 (ddd)", culture);
            }

            if (view == CalendarViewKind.Month)
            {
                return first.AddDays(6).ToString("yyyy年M月", culture);
            }

            if (view == CalendarViewKind.Year)
            {
                return first.ToString("yyyy年", culture);
            }

            var last = range.End.AddDays(-1);
            if (view == CalendarViewKind.Schedule)
            {
                return $"{first.ToString("yyyy年M月d日", culture)} – {last.ToString(first.Year == last.Year ? "M月d日" : "yyyy年M月d日", culture)}";
            }

            if (first.Month == last.Month)
            {
                return first.ToString("yyyy年M月", culture);
            }

            return $"{first.ToString("yyyy年M月", culture)} – {last.ToString(first.Year == last.Year ? "M月" : "yyyy年M月", culture)}";
        }
    }

    protected override void OnInitialized()
    {
        foreach (var item in SampleData.CreateItems(calendars, DateOnly.FromDateTime(DateTime.Today)))
        {
            items.Add(item);
            if (item.ResourceIds.Contains(HolidayCalendar.Name))
            {
                holidays.Add(DateOnly.FromDateTime(item.Start));
            }
        }
    }

    private CalendarDayMark? MarkOf(DateOnly day)
    {
        var mark = DayTypeOf(day);
        return rokuyo ? Noted(mark, day) : mark;
    }

    private static CalendarDayMark Noted(CalendarDayMark? mark, DateOnly day) => new()
    {
        Label = mark?.Label,
        Note = Rokuyo.Of(day),
        Off = mark?.Off ?? false,
        Color = mark?.Color,
        WorkStart = mark?.WorkStart,
        WorkEnd = mark?.WorkEnd
    };

    private CalendarDayMark? DayTypeOf(DateOnly day)
    {
        if (HolidayCalendar.Visible && holidays.Contains(day))
        {
            return Holiday;
        }

        if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            return DayOff;
        }

        return workHours ? WorkDay : null;
    }

    private void Show(CalendarViewKind kind, DateOnly day)
    {
        if ((kind != view) || (day != date))
        {
            scheduleRange = null;
        }

        view = kind;
        date = day;
    }

    private void ShowView(CalendarViewKind kind) => Show(kind, date);

    private void GoTo(DateOnly day) => Show(view, day);

    private void GoToday() => GoTo(DateOnly.FromDateTime(DateTime.Today));

    private void Move(int direction) => GoTo(CalendarRange.Move(view, date, direction, Count, HiddenDays));

    private void OnFirstDayChanged(ChangeEventArgs e) =>
        firstDayOfWeek = (DayOfWeek)Int32.Parse((string)e.Value!, CultureInfo.InvariantCulture);

    private void OnOverlapChanged(ChangeEventArgs e) =>
        overlapMode = (CalendarOverlapMode)Int32.Parse((string)e.Value!, CultureInfo.InvariantCulture);

    private void OnWeekendChanged(ChangeEventArgs e) => weekendHidden = (string?)e.Value == "1";

    private void OnWeekNumbersChanged(ChangeEventArgs e) => weekNumbers = (string?)e.Value == "1";

    private void OnLayoutChanged(ChangeEventArgs e) => sideBySide = (string?)e.Value == "1";

    private void OnSecondaryChanged(ChangeEventArgs e) => secondary = (string?)e.Value == "1";

    private void OnReadOnlyChanged(ChangeEventArgs e) => readOnly = (string?)e.Value == "1";

    private void OnWorkHoursChanged(ChangeEventArgs e) => workHours = (string?)e.Value == "1";

    private void OnDayHoursChanged(ChangeEventArgs e) => dayHours = (string?)e.Value == "1";

    private void OnScrollMarksChanged(ChangeEventArgs e) => scrollMarks = (string?)e.Value == "1";

    private void OnDimPastChanged(ChangeEventArgs e) => dimPast = (string?)e.Value == "1";

    private void OnRokuyoChanged(ChangeEventArgs e) => rokuyo = (string?)e.Value == "1";

    private void OnScheduleExtended(CalendarRange range) => scheduleRange = range;

    private void OnDayClicked(DateOnly day) => Show(CalendarViewKind.Day, day);

    private void OnMonthClicked(DateOnly first) => Show(CalendarViewKind.Month, first);

    private void CreateNow()
    {
        var now = DateTime.Now;
        var start = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Unspecified).AddHours(1);
        Open(new CalendarSelectEventArgs(start, start.AddHours(1), false, new CalendarAnchor(280, 120, 0, 0)));
    }

    private void OnRangeSelected(CalendarSelectEventArgs e) => Open(e);

    private void Open(CalendarSelectEventArgs e)
    {
        Close();
        draft = e;
        draftTitle = string.Empty;
        if ((e.ResourceId is { } id) && (CalendarOf(id) is { ReadOnly: false } calendar))
        {
            draftCalendar = calendar;
        }
        else if (draftCalendar is not { Visible: true, ReadOnly: false })
        {
            draftCalendar = TaskCalendar;
        }
    }

    private void OnDraftKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
        {
            SaveDraft();
        }
        else if (e.Key == "Escape")
        {
            Close();
        }
    }

    private void SaveDraft()
    {
        if ((draft is null) || (draftCalendar is not { } calendar))
        {
            return;
        }

        var item = new CalendarItem
        {
            Id = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture),
            Title = String.IsNullOrWhiteSpace(draftTitle) ? "(タイトルなし)" : draftTitle.Trim(),
            Start = draft.Start,
            End = draft.End,
            AllDay = draft.AllDay,
            Color = calendar.Color,
            ResourceIds = [calendar.Name]
        };
        items.Add(item);
        Close();
    }

    private void OnItemClicked(CalendarItemEventArgs e)
    {
        Close();
        selected = e;
    }

    private void OnItemChanged(CalendarItemChangeEventArgs e)
    {
        var item = e.Item;
        if (e.ResourceIds.Any(id => !item.ResourceIds.Contains(id) && (CalendarOf(id)?.ReadOnly ?? true)))
        {
            return;
        }

        item.Start = e.Start;
        item.End = e.End;
        item.AllDay = e.AllDay;
        if (!item.ResourceIds.SequenceEqual(e.ResourceIds))
        {
            item.ResourceIds = e.ResourceIds;
            item.Color = e.ResourceIds.Count == 1 ? CalendarOf(e.ResourceIds[0])?.Color : null;
        }
    }

    private void OnDropped(CalendarDropEventArgs e)
    {
        var task = tasks.Find(x => String.Equals(x.Id, e.Value, StringComparison.Ordinal));
        var calendar = e.ResourceId is { } id ? CalendarOf(id) : TaskCalendar;
        if ((task is null) || (calendar is not { ReadOnly: false }))
        {
            return;
        }

        items.Add(new CalendarItem
        {
            Id = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture),
            Title = task.Title,
            Start = e.Start,
            End = e.End,
            AllDay = e.AllDay,
            Color = calendar.Color,
            ResourceIds = [calendar.Name]
        });
        tasks.Remove(task);
    }

    private void OnMoreClicked(CalendarMoreEventArgs e)
    {
        Close();
        more = e;
    }

    private void OpenFromMore(CalendarItem item)
    {
        var anchor = more?.Anchor ?? default;
        Close();
        selected = new CalendarItemEventArgs(item, anchor);
    }

    private void DeleteSelected()
    {
        if (selected is not null)
        {
            items.Remove(selected.Item);
        }

        Close();
    }

    private void Close()
    {
        draft = null;
        selected = null;
        more = null;
    }

    private static string CalendarName(CalendarItem item) => String.Join("・", item.ResourceIds);

    private SampleCalendar? CalendarOf(string name) => calendars.FirstOrDefault(x => String.Equals(x.Name, name, StringComparison.Ordinal));

    private static string PopupStyle(CalendarAnchor anchor)
    {
        var left = anchor.Left + anchor.Width + 8;
        return String.Create(CultureInfo.InvariantCulture, $"left: clamp(8px, {left:0}px, calc(100vw - 336px)); top: clamp(8px, {anchor.Top:0}px, calc(100vh - 280px));");
    }

    private static string RangeText(DateTime start, DateTime end, bool allDay)
    {
        var culture = CultureInfo.CurrentCulture;
        if (allDay)
        {
            var last = end.AddDays(-1);
            return last.Date == start.Date
                ? start.ToString("M月d日 (ddd)", culture)
                : $"{start.ToString("M月d日 (ddd)", culture)} – {last.ToString("M月d日 (ddd)", culture)}";
        }

        return (start.Date == end.Date) || (end == start.Date.AddDays(1))
            ? $"{start.ToString("M月d日 (ddd)", culture)} {start.ToString("H:mm", culture)} – {end.ToString("H:mm", culture)}"
            : $"{start.ToString("M月d日 (ddd) H:mm", culture)} – {end.ToString("M月d日 (ddd) H:mm", culture)}";
    }
}
