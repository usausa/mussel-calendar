namespace Example.Client.Models;

public sealed class SampleCalendar
{
    public SampleCalendar(string name, string color, bool readOnly)
    {
        Name = name;
        Color = color;
        ReadOnly = readOnly;
    }

    public string Name { get; }

    public string Color { get; }

    public bool ReadOnly { get; }

    public bool Visible { get; set; } = true;
}

public sealed class SampleTask
{
    public SampleTask(string id, string title, TimeSpan duration, string lengthText)
    {
        Id = id;
        Title = title;
        Duration = duration;
        LengthText = lengthText;
    }

    public string Id { get; }

    public string Title { get; }

    public TimeSpan Duration { get; }

    public string LengthText { get; }
}

public static class SampleData
{
    public static IReadOnlyList<SampleCalendar> CreateCalendars() =>
    [
        new("仕事", "#3274D9", false),
        new("個人", "#56A64B", false),
        new("祝日", "#E02F44", true)
    ];

    public static IReadOnlyList<SampleTask> CreateTasks() =>
    [
        new("task-1", "メールの返信", TimeSpan.FromMinutes(30), "30 分"),
        new("task-2", "議事録の整理", TimeSpan.FromHours(1), "1 時間"),
        new("task-3", "資料の作成", TimeSpan.FromHours(2), "2 時間"),
        new("task-4", "出張の準備", TimeSpan.FromDays(2), "2 日")
    ];

    public static IEnumerable<CalendarItem> CreateItems(IReadOnlyList<SampleCalendar> calendars, DateOnly today)
    {
        var work = calendars[0];
        var home = calendars[1];
        var holiday = calendars[2];
        var week = CalendarRange.StartOfWeek(today, DayOfWeek.Sunday);
        var builder = new Builder(week);

        yield return builder.Timed(work, "定例会議", 1, 10, 11, "会議室 A");
        yield return builder.Timed(work, "設計レビュー", 1, 10.5, 12, "オンライン", CalendarResponse.NeedsAction);
        yield return builder.Timed(work, "1on1", 1, 11, 11.5, response: CalendarResponse.Tentative);
        yield return builder.Timed(work, "朝会", 1, 9, 9.25, response: CalendarResponse.Declined);
        yield return builder.Timed(home, "ランチ", 2, 12, 13);
        yield return builder.Shared([work, home], "打ち合わせ", 2, 15, 16);
        yield return builder.Timed(work, "研修", 2, 9, 33);
        yield return builder.AllDay(work, "出張", 3, 3, false, CalendarResponse.Tentative);
        yield return builder.Timed(work, "夜間作業", 4, 22, 26);
        yield return builder.Timed(home, "ジム", 4, 19, 20.5);
        yield return builder.AllDay(home, "誕生日", 6, 1, false);
        yield return builder.AllDay(holiday, "祝日(読み取り専用)", 8, 1, true);
        for (var i = 0; i < 5; i++)
        {
            yield return builder.Timed(i % 2 == 0 ? work : home, $"予定 {i + 1}", 10, 9 + (i * 2), 10 + (i * 2));
        }

        yield return builder.AllDay(home, "旅行", 12, 4, false);
        yield return builder.Timed(work, "締め切り", -3, 17, 18);
        for (var i = 6; i <= 52; i++)
        {
            yield return builder.Timed(work, "週次の振り返り", (i * 7) + 5, 16, 17);
        }
    }

    private sealed class Builder
    {
        private readonly DateOnly week;

        private int number;

        public Builder(DateOnly week)
        {
            this.week = week;
        }

        public CalendarItem Timed(SampleCalendar calendar, string title, int day, double startHour, double endHour, string? location = null, CalendarResponse response = CalendarResponse.Accepted)
        {
            var start = week.AddDays(day).ToDateTime(TimeOnly.MinValue);
            return new CalendarItem
            {
                Id = NextId(),
                Title = title,
                Location = location,
                Start = start.AddHours(startHour),
                End = start.AddHours(endHour),
                Color = calendar.Color,
                Response = response,
                ReadOnly = calendar.ReadOnly,
                ResourceIds = [calendar.Name]
            };
        }

        public CalendarItem Shared(IEnumerable<SampleCalendar> calendars, string title, int day, double startHour, double endHour)
        {
            var start = week.AddDays(day).ToDateTime(TimeOnly.MinValue);
            return new CalendarItem
            {
                Id = NextId(),
                Title = title,
                Start = start.AddHours(startHour),
                End = start.AddHours(endHour),
                ResourceIds = [.. calendars.Select(static x => x.Name)]
            };
        }

        public CalendarItem AllDay(SampleCalendar calendar, string title, int day, int days, bool readOnly, CalendarResponse response = CalendarResponse.Accepted)
        {
            var start = week.AddDays(day).ToDateTime(TimeOnly.MinValue);
            return new CalendarItem
            {
                Id = NextId(),
                Title = title,
                Start = start,
                End = start.AddDays(days),
                AllDay = true,
                Color = calendar.Color,
                Response = response,
                ReadOnly = readOnly || calendar.ReadOnly,
                ResourceIds = [calendar.Name]
            };
        }

        private string NextId() => (++number).ToString(CultureInfo.InvariantCulture);
    }
}
