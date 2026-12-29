# MusselCalendar - Calendar for Blazor

[![NuGet](https://img.shields.io/nuget/v/MusselCalendar.svg)](https://www.nuget.org/packages/MusselCalendar/)
[![Demo](https://img.shields.io/badge/demo-WebAssembly-blue.svg)](https://usausa.github.io/mussel-calendar/)

## 🐚 What is this?

Day, week, several weeks, month, year and schedule views for Blazor, made for apps that keep schedules.  
Items are selected, moved and resized with a mouse, touch or the keyboard; the view reports each change, and the application keeps the data.  

| 🗓️ Week | 🖱️ Drag | 📆 Month |
|:-:|:-:|:-:|
| <img src="Document/week.png" width="240" /> | <img src="Document/drag.png" width="240" /> | <img src="Document/month.png" width="240" /> |

| 📋 Schedule | 📅 Year | 🌙 Dark |
|:-:|:-:|:-:|
| <img src="Document/schedule.png" width="240" /> | <img src="Document/year.png" width="240" /> | <img src="Document/dark.png" width="240" /> |

## 🚀 Quick Start

Link the stylesheet in the page head.  

```html
<link rel="stylesheet" href="_content/MusselCalendar/MusselCalendar.css" />
```

Show the items in an interactive component, and apply the changes the view reports. The view fills the height of its parent.  

```razor
@page "/"
@using MusselCalendar

<div style="height: 640px">
    <MusselCalendarView Date="date" Items="items" RangeSelected="OnRangeSelected" ItemChanged="OnItemChanged" />
</div>

@code {
    private readonly List<CalendarItem> items =
    [
        new() { Id = "1", Title = "Meeting", Start = DateTime.Today.AddHours(10), End = DateTime.Today.AddHours(11) },
        new() { Id = "2", Title = "Trip", Start = DateTime.Today, End = DateTime.Today.AddDays(2), AllDay = true }
    ];

    private DateOnly date = DateOnly.FromDateTime(DateTime.Today);

    private void OnRangeSelected(CalendarSelectEventArgs e) =>
        items.Add(new CalendarItem { Id = Guid.NewGuid().ToString(), Title = "New event", Start = e.Start, End = e.End, AllDay = e.AllDay });

    private static void OnItemChanged(CalendarItemChangeEventArgs e)
    {
        e.Item.Start = e.Start;
        e.Item.End = e.End;
        e.Item.AllDay = e.AllDay;
    }
}
```

`View` switches the day, week, N days, N weeks, month, year and schedule views, `CalendarRange.Move` gives the date of the next page, and `MusselMiniMonth` picks a date. Each of them also works alone: `MusselMiniMonth` with `@bind-Date` and `@bind-Month`, and `MusselCalendarView` with `ReadOnly` only to show items.  

```razor
<MusselMiniMonth @bind-Date="date" FirstDayOfWeek="DayOfWeek.Monday" Highlight="CalendarRange.Of(view, date, DayOfWeek.Monday, 4)" />

<MusselCalendarView View="view" Date="date" FirstDayOfWeek="DayOfWeek.Monday" Items="items" />
```

The `Example` project shows a calendar page with popups and the dark theme, and a page that exports and prints the view, on Server and WebAssembly. On Server its first date and its sample items use the clock and time zone of the server.  

## 🎨 Look

| Part | Detail |
|---|---|
| Theme | CSS variables shared with the Mussel family (`--mussel-primary-text`, `--mussel-grid-line` and more), `--mussel-calendar-*` for the calendar, and the dark `mussel-dark` |
| Items | `Color` of each item, with white or dark text by its lightness; timed items of one day are a dot and a time in the month view; `DimPast` fades the ones that have ended |
| Days | `DayMark` gives each day a name for the tooltip, a short text beside its date, a shade for a day off or for the time outside working hours, and a color for its date |
| Overlaps | Side by side (`Columns`) or stacked with an offset (`Stack`) |
| Sizes | `HourHeight`, `--mussel-calendar-gutter` and `--mussel-calendar-lane-height`; month cells fit their lanes to the row height, or `MonthLanes` fixes them; `--mussel-calendar-schedule-date-width` and `--mussel-calendar-schedule-time-width` for the schedule; `--mussel-calendar-mini-day-size` for the mini month |
| Text | `Culture`, `HourFormat`, `TimeFormat`, `MonthDayFormat`, `ScheduleDayFormat`, `WeekdayFormat`, `AllDayText`, `MoreFormat`, `EmptyText`, `ItemCountFormat`, `NeedsActionText`, `TentativeText`, `DeclinedText`, `TimeZoneText` and `SecondaryTimeZoneText` |

## ✅ Supported features

| Category | Detail |
|---|---|
| **Views** | Day, week, N days, N weeks, month, year and a schedule that adds days as it is scrolled, any first day of the week, weekends or other days of the week left out, a time grid of the whole day or of given hours, hour labels of a second time zone, ISO week numbers in the month and the mini month, marks of days off and holidays, days split into columns of people or rooms, and a mini month that marks the shown range |
| **Items** | Timed and all-day items, a location under the time in the time grid, answers to invitations (not responded, maybe and declined) as an outline, stripes and a line through, items over several days or midnight, read-only items or a read-only view, overlaps, hidden counts in month cells, marks that count the items outside the shown part of the time grid and scroll to them, marks of days with items in the year and the current time line |
| **Mouse and touch** | Click or drag to select a range, drag to move, drag either end to resize, moving between the all-day lane and the time grid and between the columns of people, auto scroll, Esc or switching to another window to cancel, a long press to start a drag on touch, and dropping rows of a list of the app (`MusselCalendarDragSource`) to add items |
| **Keyboard** | Enter or Space opens an item, Alt+arrow keys move it, Alt+Shift+Left or Right move it to the next person, Alt+Shift+Up or Down change its end, and arrow keys, Home, End, Page Up and Page Down move between the days of the mini month and the year, which are ARIA grids |
| **Export and print** | SVG, PNG and JPEG of every view as it is shown, the time grid for the hours of its items, the shown hours or given hours, as SVG that looks the same in apps such as Word, and printing on one page, or the schedule over pages by day |
| **Hosting** | Interactive Server, WebAssembly (also trimmed) and Auto |

## 📖 API

See the [API reference](Document/API.md).  

## 🌊 Mussel family

- [MusselChart](https://github.com/usausa/mussel-chart) - Charts
- [MusselSheet](https://github.com/usausa/mussel-sheet) - Input sheet
- [MusselCalendar](https://github.com/usausa/mussel-calendar) - Calendar
- [MusselDiagram](https://github.com/usausa/mussel-diagram) - Diagram editor
- [MusselGantt](https://github.com/usausa/mussel-gantt) - Gantt chart
