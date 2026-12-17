namespace MusselCalendar.Internal;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

internal readonly record struct ExportTarget(IJSRuntime Runtime, ElementReference? Root, Action Render, Func<CalendarExportHours, int?, int?, (double Start, double End)?> HoursOf);
