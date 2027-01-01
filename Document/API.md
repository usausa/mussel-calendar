# MusselCalendar API reference

## 🗓️ MusselCalendarView

The calendar component. It fills the height of its parent, and other attributes such as `class`, `style` and `id` go to the root element. The root gets `data-attached` once its script is attached and the calls made before are applied, and loses it when the script is disposed; so do the roots of `MusselMiniMonth` and `MusselCalendarDragSource`.  

| Name | Type | Default | Description |
|---|---|---|---|
| `View` | `CalendarViewKind` | `Week` | `Day`, `Week`, `Days`, `Weeks`, `Month`, `Schedule` or `Year` |
| `Date` | `DateOnly` | today | The day, the first of the N days or of the schedule, or a day in the week, the first of the N weeks, the month or the year to show |
| `DayCount` | `int` | `4` | Days of `Days` |
| `WeekCount` | `int` | `2` | Weeks of `Weeks`, one or more: the cells of the month view from the week of `Date`, without days outside a month |
| `FirstDayOfWeek` | `DayOfWeek?` | `null` | The first day of `Week`, `Weeks`, `Month` and `Year`; the one of the culture when `null` |
| `HiddenDays` | `IReadOnlyCollection<DayOfWeek>` | empty | Days of the week that `Week`, `Days`, `Weeks` and `Month` leave out, such as Saturday and Sunday; `Days` shows `DayCount` days from `Date` without them, and `Day` shows any day. An item over them shows on the shown days; every day given hides none |
| `ShowWeekNumbers` | `bool` | `false` | Writes the week number of each row of `Weeks` and `Month` in a column at its left: the ISO 8601 week of the Thursday of the row, whatever `FirstDayOfWeek` is. The other views do not write it |
| `Items` | `IReadOnlyList<CalendarItem>` | empty | The items to show |
| `Resources` | `IReadOnlyList<CalendarResource>` | empty | People, rooms or calendars that split each day of `Day`, `Week` and `Days` into a column each, in this order |
| `DayMark` | `Func<DateOnly, CalendarDayMark?>?` | `null` | Marks of days, such as days off and holidays; called for each shown day when the view renders |
| `SlotMinutes` | `int` | `15` | The step of selecting, moving and resizing in the time grid, and the shortest length a resize there leaves; zero or negative is taken as `15`. Items shorter than 15 minutes are drawn as 15 minutes whatever the step |
| `DefaultMinutes` | `int` | `60` | The length of a range selected by a click, of an all-day item dropped on the time grid, and of a drag source without `Duration`; zero or negative is taken as `60` |
| `HourHeight` | `int` | `48` | Pixels of an hour; zero or negative is taken as `48` |
| `StartHour`, `EndHour` | `int` | `0`, `24` | The hours of the time grid, such as `8` and `18`; the whole day unless they are from 0 to 24 with `StartHour` before `EndHour`. The other views do not use them |
| `ScrollHour` | `int` | `8` | The hour at the top when the time grid appears and when its hours change; the nearest end when it is not in them |
| `ShowScrollMarks` | `bool` | `false` | Marks at the top and bottom of each column of the time grid with the number of its items wholly above or below what is in sight, also those outside `StartHour` to `EndHour`; a click or a tap on one scrolls to the nearest of them, or to the end of the grid when it has none left there. The all-day lane has none, and they are not tab stops |
| `MonthLanes` | `int` | `0` | Lanes of a cell of `Weeks` and `Month`; `0` fits them to the row height. When a day has more items, the last lane shows how many are hidden |
| `OverlapMode` | `CalendarOverlapMode` | `Columns` | Overlapping timed items side by side (`Columns`) or stacked with an offset (`Stack`) |
| `ReadOnly` | `bool` | `false` | Stops selecting ranges, and moving and resizing items |
| `DimPast` | `bool` | `false` | Fades the items that have ended, an all-day item after its last day, in every view but the year. They are selected and moved as before |
| `AllDayText` | `string` | `All day` | The label of the all-day lane, and the time of items that cover the whole day in the schedule |
| `MoreFormat` | `string` | `+{0}` | The text of the hidden items of a month cell |
| `EmptyText` | `string` | `No events` | The text of a schedule without days with items |
| `ItemCountFormat` | `string` | `Events: {0}` | The count of items added to the label of a day in the year view |
| `NeedsActionText`, `TentativeText`, `DeclinedText` | `string` | `Not responded`, `Maybe`, `Declined` | The `Response` of an item, read last in its label; `Accepted` and an empty text add nothing |
| `HourFormat`, `TimeFormat` | `string` | `H:mm` | Formats of the hour labels and of the times of items, such as `h tt` and `h:mm tt`. A single custom specifier needs `%` (`%H`), because one letter alone is a standard format |
| `MonthDayFormat` | `string?` | `null` | The format of the first day of a month in `Month` and `Weeks`, and of the first day of `Weeks`, such as `MMM d`; unset writes `M/d` or `d/M` in the order of the culture, with the date separator of the culture in place of `/` (`1.12` in de-DE) |
| `ScheduleDayFormat` | `string` | `MMM, ddd` | The format beside each date of the schedule |
| `WeekdayFormat` | `string` | `ddd` | The format of the weekday above each date of the time grid, such as `dddd` or `(ddd)`; the head of `Weeks` and `Month` keeps the abbreviated names. A single custom specifier needs `%` |
| `SecondaryOffset` | `TimeSpan?` | `null` | The difference of a second time zone from the shown hours, such as `-9:00` for UTC beside Japan time; adds its hour labels, none when `null` |
| `TimeZoneText`, `SecondaryTimeZoneText` | `string?` | `null` | Labels above the two columns of hour labels, shown with `SecondaryOffset` |
| `Culture` | `CultureInfo?` | `null` | Weekday names, labels and the first day of the week; the current culture when `null`. Dates are written with the Gregorian calendar, also for cultures whose default calendar is another one |
| `TimeProvider` | `TimeProvider?` | `null` | Today, the current time line and the items of `DimPast`; the system clock in the time zone of the browser when `null` |

On Interactive Server and while prerendering, the time zone of the server is used until the script of the view has started; then the view takes the one of the browser, and is drawn again when its offset is another. A `Date` that is not given follows it. With `TimeProvider`, its time and time zone are used instead, also for the default of `Date`.  
A date made by the app, such as `DateTime.Today`, stays the one of the server.  
The view does not convert time zones: give `SecondaryOffset` for the shown range, as one offset is used for the whole range.  

### Events

| Name | Arguments | Description |
|---|---|---|
| `RangeSelected` | `CalendarSelectEventArgs` | A click or a drag on empty space, with `Start`, `End`, `AllDay`, `Anchor` and `ResourceId` |
| `ItemClicked` | `CalendarItemEventArgs` | A click, a tap, Enter or Space on an item, with `Item`, `Anchor` and `ResourceId` |
| `ItemChanged` | `CalendarItemChangeEventArgs` | A move or a resize, with `Item` and the new `Start`, `End`, `AllDay` and `ResourceIds`; a move in the time grid, or of a timed item from the all-day lane to it, keeps the length and a resize keeps the other end, to the tick |
| `Dropped` | `CalendarDropEventArgs` | A `MusselCalendarDragSource` dropped on the view, with its `Value`, and `Start`, `End`, `AllDay`, `Anchor` and `ResourceId` as in `RangeSelected`; only a view with this set takes a drag source |
| `MoreClicked` | `CalendarMoreEventArgs` | The hidden items of a month cell, with `Day`, every item of the day in `Items`, and `Anchor` |
| `DayClicked` | `DateOnly` | The date of a day header, a month cell, a schedule day or a day of the year view |
| `MonthClicked` | `DateOnly` | The first day of a month whose title was clicked in the year view; the titles are buttons only while this is set |
| `ScheduleExtended` | `CalendarRange` | The schedule added 30 days at its end, with the whole range from `Date`. Load the items of the new days in the handler and await them there |

`ItemChanged` does not change the item. Set the new values on the item to accept them; otherwise the item stays where it was. `Dropped` does not add an item either; add one to `Items` to place it.  
`ResourceId` is the resource of the column, and `null` without `Resources`. A range selected in a column stays in the columns of its resource. A move to a column of another resource gives `ResourceIds` with the resource of the column it left replaced by the new one; when the item already has the new one, or without `Resources`, `ResourceIds` stays as it is.  
Read-only items raise `ItemClicked` only. With `ReadOnly`, every item does so, and `RangeSelected` and `Dropped` are not raised; dates and hidden counts still raise their events.  
The schedule lists the days with items, 30 days from `Date` at first. It draws about 60 items at a time, in whole days. While less than its height is left below, as when it is scrolled to its end, it draws the next ones, and once all are drawn it adds 30 days and raises `ScheduleExtended`, keeping the scroll position. It stops after 12 additions in a row without new days with items, and at the end of the calendar; when a day gets its first item after that, it goes on. A new `Date` or `View` starts it again with 30 days.  
`Anchor` (`CalendarAnchor` with `Left`, `Top`, `Width` and `Height`) is the place of the item, the range, the drop or the hidden count in the viewport, for a popup.  
An exception from a handler reaches `ErrorBoundary`, as with an ordinary Blazor event. The same goes for `DateChanged` and `MonthChanged` of `MusselMiniMonth`.  

### Operations

| Operation | Mouse and pen | Touch | Keyboard |
|---|---|---|---|
| Select a range | Click, or drag on empty space | Tap, or long press and drag | |
| Open an item | Click | Tap | Enter or Space |
| Move an item | Drag | Long press and drag | Alt+Left or Right to the previous or next shown day, Alt+Up or Down by a slot, Alt+Shift+Left or Right to the column of the previous or next resource |
| Change the start | Drag the top edge, or the left edge of a bar | Long press on the edge and drag | |
| Change the end | Drag the bottom edge, or the right edge of a bar | Long press on the edge and drag | Alt+Shift+Up or Down by a slot, or by a shown day for a bar |
| Place a drag source | Drag it to the view | Long press on it and drag | |
| Cancel a drag | Esc | A second finger, for a drag source | |

On touch, a long press is 400 ms, and one released without moving acts as a tap.  
An edge is 6 px for the mouse and the pen and 12 px on touch, and a third of the item at most. An item that goes on before or after midnight has square corners and no edge on that side.  
A bar is an item in the all-day lane, or one of `Weeks` and `Month` other than a timed item within a day. Its edges go to the day under the pointer, also in another week, and leave one day at least. A timed item shown as a bar keeps the times of both ends, and stops at the first day where the end is after the start. A side that goes on to another week, a hidden day or a day not shown has no edge.  
A move in the time grid changes the time by whole slots, so an item at 9:10 dragged straight to the next day stays at 9:10. An item moved or placed past the top or the bottom of the time grid keeps a slot on the day under the pointer.  
An item partly outside `StartHour` to `EndHour` is cut there as at midnight, with its title from the top of what is left, and one wholly outside is not in the time grid; the current time line shows only within them.  
When they hide hours, selecting, moving and resizing in the time grid stay within them: a click selects to `EndHour` at most, a move keeps the length, an end that is already outside goes no further out, and a resize leaves a slot in them. What is dropped on the time grid from elsewhere starts earlier to end by `EndHour`, or at `StartHour` when it is longer than the hours.  
A drag of the view or of a drag source is also cancelled when the window loses focus, such as by switching to another app, and a mouse drag when the pointer moves without the button, as when the page missed the release; a press that has not started a drag then raises no click either. A drag released outside the view, also outside the window, ends as its preview shows.  
When the app shows other days or another view during a drag, the drag goes on there; a resize or a range being selected on the time grid is cancelled when its day is no longer shown, and any drag when the new view has no place for it.  
While a pen is over the view, the root gets `data-pen` and the view does not pan, except in the schedule and the year views, so the pen selects and moves as a mouse does.  
While a move, a resize or a drop waits for its answer, the calendar takes no other drag or key move, and the preview of a drop stays, also while the handler awaits a dialog; a click or a tap still opens an item or selects a slot, and Enter or Space opens an item; when no answer comes within 60 seconds, as when an Interactive Server connection is lost, it takes them again.  
The schedule and the year views do not select or move: items of the schedule open by a click, a tap, Enter or Space, and a day of the year view raises `DayClicked`.  
Each month of the year view is an ARIA grid named by its title. Tab stops at one day of the year; arrow keys move by a day (Left or Right) or a week (Up or Down), Home and End to the first and last day of the week, Page Up and Page Down by a month within the year, and Enter or Space raises `DayClicked`. With `MonthClicked`, Tab also stops at each month title, and Enter or Space on it raises `MonthClicked`. The date of today has `aria-current="date"` in every view.  

A timed item dropped on the all-day lane becomes an all-day item of that day, and an all-day item dropped on the time grid gets `DefaultMinutes`; a timed item of 24 hours or more dropped from the all-day lane on the time grid keeps its length.  
A drag near the top or bottom of the time grid scrolls it once the pointer has been in the time grid away from them, or has moved 4 px (8 px on touch) toward the edge since it came near it; this starts over when the pointer leaves where the drag scrolls, as for the all-day lane. So a drag that passes an edge on its way in, or starts near one and moves away, does not scroll it. On touch, moving before the long press scrolls the page.  
A drag source goes to the time grid and the all-day lane of `Day`, `Week` and `Days`, and to the cells of `Weeks` and `Month`. On the time grid it starts at the top of the slot under the pointer, or earlier to end by `EndHour` when hours are hidden, and keeps `Duration`; on days it is an all-day item of `Duration` rounded up to whole days, one day at least. One of 24 hours or more dropped on the time grid shows in the all-day lane once added. A drop that would end after the last day of the calendar raises nothing.  

## 🖐️ MusselCalendarDragSource

Wraps HTML of the app, such as a row of a list, so that it can be dragged to a view. It does not name a view: the view under the pointer takes it. Other attributes such as `class` and `id` go to the root element, which has the class `mussel-calendar-drag-source`.  

| Name | Type | Default | Description |
|---|---|---|---|
| `Value` | `string?` | `null` | Passed to `Dropped`. It is written in the DOM, so pass an ID and look the data up in the handler |
| `Duration` | `TimeSpan?` | `null` | The length of the item; `DefaultMinutes` of the view when `null`, zero or negative |
| `Title` | `string?` | `null` | The text of the preview on the time grid and of the ghost; without it, the preview is a range and there is no ghost |
| `Color` | `string?` | `null` | The color of the preview and the ghost, with the limits of `Color` of `CalendarItem` |
| `ChildContent` | `RenderFragment?` | `null` | The content to drag from |

Over a view that takes it, a preview shows where it goes: in the look of an item on the time grid, and as a range on days. Elsewhere, a ghost of one lane with `Title` follows the pointer; it has the class `mussel-calendar-drag-ghost` and is added to `body`. Both are in the top layer of the page, over a modal `dialog`. When nothing takes the drop, or the drag is cancelled, the ghost returns to the source in 200 ms, or disappears at once with reduced motion or when the source is not shown.  
On touch, the root gets `data-armed` from the long press until the drag ends, for the look of the app.  
While a pen is over it, the root gets `data-pen` and does not pan, so the pen drags it as a mouse does.  

## 📅 MusselMiniMonth

A small month to pick a date, also without `MusselCalendarView`. Other attributes such as `class` and `id` go to the root element.  

| Name | Type | Default | Description |
|---|---|---|---|
| `Date`, `DateChanged` | `DateOnly` | today | The selected date; works with `@bind-Date` |
| `Month`, `MonthChanged` | `DateOnly` | the month of `Date` | The shown month (its first day); works with `@bind-Month`. When `Month` is given, a new `Date` does not change the shown month |
| `FirstDayOfWeek` | `DayOfWeek?` | `null` | The first day of the week; the one of the culture when `null` |
| `ShowWeekNumbers` | `bool` | `false` | Writes the week number of each row as in the view, in a row header at its left |
| `Highlight` | `CalendarRange?` | `null` | Days to mark, such as the range of the calendar view |
| `DayMark` | `Func<DateOnly, CalendarDayMark?>?` | `null` | Marks of days as in the view; the label and the color of the date are used |
| `PreviousText`, `NextText` | `string` | `Previous month`, `Next month` | Labels of the arrow buttons |
| `Culture` | `CultureInfo?` | `null` | The month title, weekday names and the first day of the week; the current culture when `null`, written with the Gregorian calendar |
| `TimeProvider` | `TimeProvider?` | `null` | Today; the system clock in the time zone of the browser when `null` |

The time zone of the browser is taken as in the view. Without `Month`, the shown month follows a `Date` that is not given, unless the user has moved to another month by then.  
The arrow buttons change the shown month without changing `Date`. `MonthChanged` reports every change of the shown month: by the buttons, by the keys, and, without `Month`, by a new `Date` in another month.  
The days are an ARIA grid like the date picker of the WAI-ARIA Authoring Practices, named by the title, which is announced when the month changes. Tab stops at one day (the selected date, or the first day of the shown month); arrow keys move by a day or a week, Home and End to the first and last day of the week, Page Up and Page Down by a month and with Shift by a year, and Enter or Space selects. Moving out of the shown month shows the month of the day. The selected date has `aria-selected` and today `aria-current="date"`.  

## 📌 CalendarItem

| Name | Description |
|---|---|
| `Id` | Required and unique in `Items`. Items that share an `Id` are still drawn, and events name the first of them |
| `Title` | Required. The title, and the time of an item in the schedule, are also shown as tooltips |
| `Location` | A short text such as a place. The time grid writes it under the time of an item tall enough for three lines, with a tooltip, and every item reads it after its time; the other views do not write it |
| `Start`, `End` | Local times; `End` is not included, so an all-day item of one day ends at 0:00 of the next day |
| `AllDay` | Shows the item in the all-day lane |
| `Color` | A CSS color of up to 64 characters; `--mussel-calendar-event` when `null`, empty, longer, with `url(`, or with characters other than ASCII letters and digits, space and `# ( ) , . % - /`. A value of these characters that is not a color makes the background transparent |
| `Response` | `Accepted` (the default), `NeedsAction`, `Tentative` or `Declined`, such as the answer to an invitation; `Tentative` also suits a hold. `NeedsAction` is drawn as an outline in the color, `Tentative` with diagonal stripes, and `Declined` as a faded outline with a line through its text; the dots of the month view and the schedule become a ring, stripes and a faded ring. Every item reads it last; leave declined items out of `Items` to hide them |
| `ReadOnly` | The item cannot be moved or resized |
| `ResourceIds` | `Id`s of the resources whose columns show the item. With `Resources`, `Day`, `Week` and `Days` show only the items with one of them; the other views show every item |

Timed items of 24 hours or more are shown in the all-day lane, and timed items over midnight are split by day.  

## 👥 CalendarResource

A person, a room or a calendar shown side by side in `Day`, `Week` and `Days`.  

| Name | Description |
|---|---|
| `Id` | Required and unique in `Resources`; the value of `ResourceIds` and `ResourceId` |
| `Title` | Required. The name above its columns, also shown as a tooltip |
| `Color` | A CSS color with the limits of `Color` of `CalendarItem`, for the band under the name and for items without `Color` in its columns |

Each day gets one column per resource in the order of `Resources`, under the header of the day, and the columns share the width of the view. An all-day item over several days is cut at each day. An item without `Color` takes `Color` of the resource of each column, so one item in two columns can have two colors.  

## 🏷️ CalendarDayMark

| Name | Description |
|---|---|
| `Label` | The name of the day, such as a holiday; the tooltip of its date, which screen readers read after the date |
| `Note` | A short text written beside the date, such as another calendar or a closing day: at the right of the date in `Weeks` and `Month`, below it in `Day`, `Week` and `Days`, and below the weekday in the schedule. A tooltip shows the whole text where it is cut, and cells narrower than 64 px leave it out. The year view and `MusselMiniMonth` do not write it |
| `Off` | A day off; its month cell, unless outside the month, its column of the time grid and its cell of the all-day lane get `--mussel-calendar-off` |
| `Color` | A CSS color of its date, with the limits of `Color` of `CalendarItem`; the usual color when `null` or outside the limits |
| `WorkStart`, `WorkEnd` | Working hours; the rest of the shown hours of its column in the time grid gets `--mussel-calendar-off` under the hour lines. A `WorkStart` later than `WorkEnd` is a shift past midnight, and the time from `WorkEnd` to `WorkStart` is shaded. Nothing more is shaded when one is missing, when they are equal, or on a day off |

The dates of today, of the selected day of `MusselMiniMonth` and of days outside the month keep their look; days outside the month still get `Label` and `Note`. The views do not write `Label` as text; show the names of holidays as items, such as read-only all-day items.  

## 📐 CalendarRange

The days a view shows.  

| Name | Description |
|---|---|
| `new CalendarRange(start, until)` | The days from `start` to the day before `until` |
| `Start`, `End`, `Days` | The first day, the day after the last, and the number of days |
| `StartTime`, `EndTime` | `Start` and `End` at 0:00 |
| `Contains(day)` | Whether the range has the day |
| `Of(view, day, firstDayOfWeek, count)` | The range of a view, with `count` days of `Days` or weeks of `Weeks`; a month covers whole weeks, the schedule its first 30 days from the day, and a year January to December; at the end of the calendar the range moves back so that `End` fits |
| `Move(view, day, direction, count)` | The date of the previous (`-1`) or next (`1`) page; at the ends of the calendar it stays on the first or last page that `Of` shows, and the month and year views keep the day |
| `Of(view, day, firstDayOfWeek, count, hiddenDays)`, `Move(view, day, direction, count, hiddenDays)` | The same with `HiddenDays` of the view; `Days` counts and moves `count` days without them |
| `StartOfWeek(day, firstDayOfWeek)` | The first day of the week of the day, but not before 0001-01-01 |

For a view without `FirstDayOfWeek`, pass the first day of its culture.  

```csharp
var firstDayOfWeek = (culture ?? CultureInfo.CurrentCulture).DateTimeFormat.FirstDayOfWeek;
var range = CalendarRange.Of(CalendarViewKind.Weeks, date, firstDayOfWeek, weekCount);
```

## 🖼️ Export

`MusselCalendarView` has `ExportSvgAsync(options, cancellationToken)` and `ExportImageAsync(options, cancellationToken)`, which return a `CalendarExportResult`: `Content` (a `Stream` at its start that the app disposes, or `null` when nothing was exported) and `Error` (`CalendarExportError.TooLarge` for an image larger than the canvas of the browser allows). A view that takes no space on the page, such as one inside `display: none`, returns neither.  
Until JS is attached to the view, and after the view is disposed, both throw `InvalidOperationException`. An export still running when the view is disposed returns a result without `Content` and `Error`.  
The current `View` is exported as it is shown, at the width of the view on the page, once the renders already queued are drawn; when the same handler changes parameters of the view, call `StateHasChanged` before the export. The time grid of `Day`, `Week` and `Days` is as tall as the exported hours, with every lane of the all-day row, and leaves out the hour labels that do not fit in it, such as 7:00 and 21:00 for the hours from 7 to 21. An item that starts before the exported hours shows its title, time and location from the top of what is left. With `ShowScrollMarks`, the marks of the time grid count the items outside the exported hours. The schedule has every day it has loaded, drawn yet or not, and the year view every month; `Weeks` and `Month` keep their size on the page, with their hidden counts. The current time line, today and the items of `DimPast` are drawn as shown, and the view on the page does not scroll.  
The marks of the pointer and the focus, the range being selected, the preview of a drop and the faded look of the item being dragged are left out; an item that waits for the answer to its move is drawn where it is.  
Classes, styles and `data-*` attributes are not exported: colors, lines and text formats are written as attributes, positions in pixels, gradients such as the stripes of `Tentative` items as shapes, and the HTML of the view as SVG text and shapes, so the SVG looks the same without the CSS and in apps such as Word. The language of the page goes in `xml:lang`, so a generic font such as `sans-serif` is the one of the page.  

| `CalendarSvgExportOptions` | Default | Description |
|---|---|---|
| `Hours` | `Items` | `CalendarExportHours` of the time grid: `Items` (from the hour of the start of the first timed item of the shown days to the end of the hour of the last, an hour at least, within `StartHour` to `EndHour` of the view, or all of these without timed items in them) or `Visible` (the hours shown on the screen) |
| `StartHour`, `EndHour` | `null` | The hours of the time grid in place of `Hours`, such as `7` and `21`; used only when both are given, from 0 to 24, with `StartHour` before `EndHour`, and only as far as the view shows them. When it shows none of them, `Hours` is used |
| `Background` | `Theme` | `CalendarExportBackground`: `Theme` (the background of the view as it shows on the page) or `Transparent` (without it; days off, items and the other colors are drawn) |
| `EmbedFonts` | `false` | Embeds the fonts the page loaded with `@font-face` and the view uses |

`CalendarImageExportOptions` has the same members except `EmbedFonts` (fonts are always embedded), and also `Format` (`CalendarImageFormat`: `Png` or `Jpeg`, `Png` by default), `Scale` (`1`) and `Quality` (`0.92`, JPEG only). A `Scale` that is not a finite number above 0 counts as `1`, and a `Quality` that is not a number from 0 to 1 counts as `0.92`. JPEG always uses the `Theme` background.  
The hours apply to `Day`, `Week` and `Days` only. Items over midnight count on each day they show, so one from 22:00 to 2:00 makes `Items` from 0 to 24 when both days are shown.  

## 🖨️ Print

`PrintAsync(options, cancellationToken)` prints the picture of `ExportSvgAsync` with the `Theme` background. It is fitted to one page, and the schedule goes on over pages, broken between days. It returns before the print dialog of the browser opens.  
The picture is added to the end of `body` as an element with the class `mussel-calendar-print`, shown only in print, with a style that hides the other children of `body` in print; both are removed after the print, or at the next print. The view and the rest of the page stay as they are, so the app needs no print stylesheet.  
Until JS is attached to the view, and after the view is disposed, it throws `InvalidOperationException`; one still running when the view is disposed returns without printing.  

| `CalendarPrintOptions` | Default | Description |
|---|---|---|
| `Hours`, `StartHour`, `EndHour` | `Items`, `null`, `null` | The hours of the time grid, as in the export |
| `Orientation` | `Auto` | `CalendarPrintOrientation`: `Auto` (`Landscape` when the picture is wider than tall), `Portrait` or `Landscape`, set as `size` of `@page`. The colors, the paper and the margins are chosen in the print dialog |

While the print dialog is open, the browser may stop the scripts of the page. On Interactive Server, a dialog open longer than the server timeout of the client (30 seconds by default) loses the connection, which comes back when the dialog closes; one open longer than `DisconnectedCircuitRetentionPeriod` of the server (3 minutes by default) loses the state of the page.  

## 🎨 Theme

Link `_content/MusselCalendar/MusselCalendar.css` in the page head. Colors come from CSS variables, which an app changes from any selector and in any file order. `mussel-dark` on a container or on the view itself switches to the dark values and to dark scrollbars (`color-scheme: dark`), the same class as the other Mussel libraries. A value an app sets on the element with `mussel-dark`, or on an element inside it, is used in both themes, so include `.mussel-dark` in the selector to change a dark value. A shared color set above that element, such as on `:root`, gives way to the dark values.  

These are shared with the other Mussel libraries. Their light defaults follow the look of each library, so set them on a container to give several libraries the same colors.  

| Variable | Use |
|---|---|
| `--mussel-primary-text`, `--mussel-muted-text` | Text and labels, as the defaults of `--mussel-calendar-text` and `--mussel-calendar-muted`; `MusselMiniMonth` reads them directly |
| `--mussel-grid-line` | Grid lines, as the default of `--mussel-calendar-line` |
| `--mussel-font-family` | Font family of both views |

These are for the calendar only. Set them on `.mussel-calendar` or on a `class` given to the view; the view declares them on its own element, so a value on a container does not reach it. `MusselMiniMonth` takes `--mussel-calendar-today`, `--mussel-calendar-today-text`, `--mussel-calendar-hover`, `--mussel-calendar-range` and `--mussel-calendar-mini-day-size` on its root.  

| Variable | Use |
|---|---|
| `--mussel-calendar-line` | Grid lines |
| `--mussel-calendar-text`, `--mussel-calendar-muted` | Text and labels |
| `--mussel-calendar-background`, `--mussel-calendar-outside` | The background, and days outside the month |
| `--mussel-calendar-off` | Days off and the time outside working hours of `DayMark` |
| `--mussel-calendar-today`, `--mussel-calendar-today-text` | The date of today, the focus ring and the marks of the year view |
| `--mussel-calendar-now` | The current time line |
| `--mussel-calendar-event` | Items without `Color` |
| `--mussel-calendar-event-text` | The text of items drawn on their color, that is bars and items of the time grid; unset, white when the OKLCH lightness of the color of each item is below 0.75 and dark gray (`oklch(0.38 0 0)`) otherwise, or white in browsers without relative colors. The lightness does not count transparency, so set this for translucent colors. Items faded by `DimPast` do not use it |
| `--mussel-calendar-hover` | Dates, chips, hidden counts, marks of `ShowScrollMarks`, schedule items and days of the year view under the pointer |
| `--mussel-calendar-range`, `--mussel-calendar-range-border` | The range while selecting |
| `--mussel-calendar-gutter` | The width of the hour labels; twice with `SecondaryOffset` |
| `--mussel-calendar-lane-height` | Lanes of the all-day row and month cells |
| `--mussel-calendar-schedule-date-width`, `--mussel-calendar-schedule-time-width` | The date and the time columns of the schedule |
| `--mussel-calendar-mini-day-size` | A day of `MusselMiniMonth`; the columns and the digits follow |

The preview of a drop takes `--mussel-calendar-event`, `--mussel-calendar-event-text` and `--mussel-font-family` of the view. The ghost of a drag source takes them and `--mussel-calendar-lane-height` from the source, so set them on the source or a container of it.  

## 🚧 Not supported yet

Repeat rules, a time zone per item, reminders and saving. The view shows `CalendarItem`s in local time, and these belong to the application.
