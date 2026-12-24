namespace MusselCalendar.Internal;

using Microsoft.JSInterop;

internal sealed class CalendarScriptBridge(MusselCalendarView view)
{
    [JSInvokable]
    public Task OnSelectAsync(string start, string until, bool allDay, double left, double top, double width, double height, string? resource) =>
        RunAsync(() => view.OnSelectAsync(start, until, allDay, left, top, width, height, resource));

    [JSInvokable]
    public Task OnDropAsync(string? value, string? duration, string start, bool allDay, double left, double top, double width, double height, string? resource) =>
        RunAsync(() => view.OnDropAsync(value, duration, start, allDay, left, top, width, height, resource));

    [JSInvokable]
    public Task OnItemClickAsync(string id, double left, double top, double width, double height, string? resource) =>
        RunAsync(() => view.OnItemClickAsync(id, left, top, width, height, resource));

    [JSInvokable]
    public Task OnMoveAsync(string id, string start, string? until, bool allDay, string? from, string? to) => RunAsync(() => view.OnMoveAsync(id, start, until, allDay, from, to));

    [JSInvokable]
    public Task OnResizeAsync(string id, string? start, string? until) => RunAsync(() => view.OnResizeAsync(id, start, until));

    [JSInvokable]
    public Task OnResizeDaysAsync(string id, bool start, int days) => RunAsync(() => view.OnResizeDaysAsync(id, start, days));

    [JSInvokable]
    public Task OnShiftAsync(string id, int days, string? from, string? to) => RunAsync(() => view.OnShiftAsync(id, days, from, to));

    [JSInvokable]
    public Task OnStepAsync(string id, int direction) => RunAsync(() => view.OnStepAsync(id, direction));

    [JSInvokable]
    public Task OnStepTimeAsync(string id, string date, int direction) => RunAsync(() => view.OnStepTimeAsync(id, date, direction));

    [JSInvokable]
    public Task OnExtendAsync(string id, string date, int direction) => RunAsync(() => view.OnExtendAsync(id, date, direction));

    [JSInvokable]
    public Task OnExtendDaysAsync(string id, int direction) => RunAsync(() => view.OnExtendDaysAsync(id, direction));

    [JSInvokable]
    public void OnMonthLanes(int lanes)
    {
        if (!view.IsDisposed)
        {
            view.OnMonthLanes(lanes);
        }
    }

    [JSInvokable]
    public Task OnDayClickAsync(string date) => RunAsync(() => view.OnDayClickAsync(date));

    [JSInvokable]
    public void OnYearFocus(string date)
    {
        if (!view.IsDisposed)
        {
            view.OnYearFocus(date);
        }
    }

    [JSInvokable]
    public Task OnMoreClickAsync(string date, double left, double top, double width, double height) => RunAsync(() => view.OnMoreClickAsync(date, left, top, width, height));

    [JSInvokable]
    public Task OnScheduleEndAsync() => RunAsync(view.OnScheduleEndAsync);

    private Task RunAsync(Func<Task> operation) => view.IsDisposed ? Task.CompletedTask : view.ReportAsync(operation());
}
