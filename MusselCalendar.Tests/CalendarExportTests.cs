namespace MusselCalendar;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using MusselCalendar.Internal;

public sealed class CalendarExportTests : BunitContext
{
    private static readonly DateOnly Thursday = new(2026, 11, 12);

    private readonly ExportRuntime runtime = new();

    public CalendarExportTests()
    {
        Services.AddSingleton<IJSRuntime>(runtime);
    }

    [Fact]
    public async Task AViewIsNotExportedOrPrintedBeforeItsScriptIsAttached()
    {
        Services.AddSingleton<IJSRuntime>(new LateRuntime());
        var cut = Show(CalendarViewKind.Week, []);

        var svg = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.ExportSvgAsync()));
        var print = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.PrintAsync()));

        Assert.Equal("The view is not shown yet.", svg.Message);
        Assert.Equal("The view is not shown yet.", print.Message);
        Assert.Empty(runtime.Module.Exports);
        Assert.Empty(runtime.Module.Prints);
    }

    [Fact]
    public async Task ADisposedViewIsNotExportedOrPrinted()
    {
        var cut = Show(CalendarViewKind.Week, []);
        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        var image = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.ExportImageAsync()));
        var print = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.PrintAsync()));

        Assert.Equal("The view is disposed.", image.Message);
        Assert.Equal("The view is disposed.", print.Message);
        Assert.Empty(runtime.Module.Exports);
        Assert.Empty(runtime.Module.Prints);
    }

    [Fact]
    public async Task SvgOptionsReachTheScript()
    {
        var cut = Show(CalendarViewKind.Week, []);

        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync(new CalendarSvgExportOptions { Background = CalendarExportBackground.Transparent, EmbedFonts = true }));

        Assert.Equal(("svg", true, false, 1d, 1d), Options(0));
        Assert.Equal(("svg", false, true, 1d, 1d), Options(1));
    }

    [Fact]
    public async Task ImageOptionsReachTheScriptAndAJpegAlwaysHasABackground()
    {
        var cut = Show(CalendarViewKind.Week, []);

        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync());
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { Background = CalendarExportBackground.Transparent, Scale = 2 }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { Format = CalendarImageFormat.Jpeg, Background = CalendarExportBackground.Transparent, Scale = 3, Quality = 0.5 }));

        Assert.Equal(("png", true, true, 1d, 0.92d), Options(0));
        Assert.Equal(("png", false, true, 2d, 0.92d), Options(1));
        Assert.Equal(("jpeg", true, true, 3d, 0.5d), Options(2));
    }

    [Fact]
    public async Task AScaleOrAQualityOutOfItsRangeCountsAsItsDefault()
    {
        var cut = Show(CalendarViewKind.Week, []);

        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { Scale = Double.NaN, Quality = Double.NaN }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { Scale = Double.PositiveInfinity, Quality = Double.NegativeInfinity }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { Scale = 0, Quality = -0.1 }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { Scale = -2, Quality = 1.5 }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { Scale = 0.5, Quality = 0 }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { Scale = 4, Quality = 1 }));

        Assert.Equal([(1d, 0.92d), (1d, 0.92d), (1d, 0.92d), (1d, 0.92d), (0.5d, 0d), (4d, 1d)], runtime.Module.Exports.Select(static args => ((double)args[5]!, (double)args[6]!)));
    }

    [Fact]
    public async Task TheHoursRunFromTheFirstItemOfTheViewToTheEndOfTheHourOfTheLastUnlessTheyAreGivenOrVisible()
    {
        var cut = Show(CalendarViewKind.Week, [Timed("a", Thursday, 9, 30, 70), Timed("b", Thursday.AddDays(1), 13, 0, 80), Timed("c", Thursday.AddDays(7), 6, 0, 600)]);

        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync(new CalendarSvgExportOptions { Hours = CalendarExportHours.Visible }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { StartHour = 7, EndHour = 21 }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { Hours = CalendarExportHours.Visible, StartHour = 0, EndHour = 24 }));

        Assert.Equal([(9d, 15d), (null, null), (7d, 21d), (0d, 24d)], Hours());
    }

    [Theory]
    [InlineData(7, null)]
    [InlineData(null, 21)]
    [InlineData(-1, 21)]
    [InlineData(7, 25)]
    [InlineData(12, 12)]
    [InlineData(21, 7)]
    public async Task GivenHoursOutsideTheDayOrNotInOrderCountAsNotGiven(int? start, int? end)
    {
        var cut = Show(CalendarViewKind.Day, [Timed("a", Thursday, 9, 30, 70)]);

        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync(new CalendarSvgExportOptions { StartHour = start, EndHour = end }));
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync(new CalendarSvgExportOptions { Hours = CalendarExportHours.Visible, StartHour = start, EndHour = end }));

        Assert.Equal([(9d, 11d), (null, null)], Hours());
    }

    [Theory]
    [InlineData(null, null, 8, 16)]
    [InlineData(9, 12, 9, 12)]
    [InlineData(0, 12, 8, 12)]
    [InlineData(12, 24, 12, 18)]
    [InlineData(0, 24, 8, 18)]
    [InlineData(0, 8, 8, 16)]
    [InlineData(18, 24, 8, 16)]
    public async Task TheHoursStayWithinThoseOfTheView(int? start, int? end, double first, double last)
    {
        CalendarItem[] items = [Timed("early", Thursday, 5, 0, 60), Timed("into", Thursday, 7, 0, 90), Timed("inside", Thursday, 15, 0, 45), Timed("late", Thursday, 20, 0, 60)];
        var cut = Show(CalendarViewKind.Week, items);
        cut.Render(static parameters => parameters.Add(static p => p.StartHour, 8).Add(static p => p.EndHour, 18));

        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync(new CalendarSvgExportOptions { StartHour = start, EndHour = end }));
        cut.Render(parameters => parameters.Add(static p => p.Items, [items[0], items[3]]));
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        Assert.Equal([(first, last), (8d, 18d)], Hours());
    }

    [Fact]
    public async Task TheHoursAreTheWholeDayWithoutTimedItemsAndAtLeastAnHourWithThem()
    {
        var day = Thursday.ToDateTime(TimeOnly.MinValue);
        var cut = Show(CalendarViewKind.Day, [new CalendarItem { Id = "trip", Title = "Trip", Start = day, End = day.AddDays(1), AllDay = true }]);
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        cut.Render(parameters => parameters.Add(static p => p.Items, [Timed("a", Thursday, 23, 55, 5)]));
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        cut.Render(parameters => parameters.Add(static p => p.Items, [Timed("a", Thursday, 10, 0, 0)]));
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        Assert.Equal([(0d, 24d), (23d, 24d), (10d, 11d)], Hours());
    }

    [Theory]
    [InlineData(16, 30, 15, 17)]
    [InlineData(16, 30, 30, 17)]
    [InlineData(16, 30, 31, 18)]
    [InlineData(16, 55, 5, 17)]
    [InlineData(17, 0, 0, 18)]
    [InlineData(22, 0, 240, 24)]
    public async Task TheHoursEndWithTheLastItemWhateverTheStep(int hour, int minute, int length, int last)
    {
        var cut = Show(CalendarViewKind.Day, [Timed("a", Thursday, 9, 0, 30), Timed("b", Thursday, hour, minute, length)]);
        foreach (var slot in new[] { 5, 15, 60 })
        {
            cut.Render(parameters => parameters.Add(static p => p.SlotMinutes, slot));
            await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());
        }

        Assert.Equal([(9d, last), (9d, last), (9d, last)], Hours());
    }

    [Fact]
    public async Task TheHoursEndWithThoseOfTheViewWhenTheLastItemGoesOn()
    {
        var cut = Show(CalendarViewKind.Day, [Timed("a", Thursday, 9, 0, 30), Timed("b", Thursday, 17, 30, 90)]);
        cut.Render(static parameters => parameters.Add(static p => p.StartHour, 8).Add(static p => p.EndHour, 18));

        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        Assert.Equal([(9d, 18d)], Hours());
    }

    [Fact]
    public async Task TheContentIsReadFromTheScriptFromItsStart()
    {
        var cut = Show(CalendarViewKind.Week, []);
        runtime.Image.Data = "<svg/>"u8.ToArray();

        var result = await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        Assert.Null(result.Error);
        using var reader = new StreamReader(result.Content!);
        Assert.Equal("<svg/>", await reader.ReadToEndAsync(Xunit.TestContext.Current.CancellationToken));
        Assert.Equal([1], runtime.Module.Takes);
        Assert.Empty(runtime.Module.Drops);
    }

    [Fact]
    public async Task AnImageTooLargeForTheBrowserGivesAnErrorWithoutContent()
    {
        var cut = Show(CalendarViewKind.Week, []);
        runtime.Module.Answer = -1;

        var result = await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new CalendarImageExportOptions { Scale = 100 }));

        Assert.Equal((null, CalendarExportError.TooLarge), (result.Content, result.Error));
        Assert.Empty(runtime.Module.Takes);
        Assert.Equal([1], runtime.Module.Drops);
    }

    [Fact]
    public async Task AnExportOfNothingGivesNeitherContentNorAnError()
    {
        var cut = Show(CalendarViewKind.Week, []);
        runtime.Module.Answer = 0;

        var result = await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        Assert.Equal((null, null), (result.Content, result.Error));
        Assert.Empty(runtime.Module.Takes);
    }

    [Fact]
    public async Task AnExportOrAPrintStartedWithAChangeOfTheViewWaitsUntilTheChangeIsDrawn()
    {
        var cut = Render<ExportHost>();
        var months = new List<int>();
        runtime.Module.Exporting = () => months.Add(cut.FindAll(".mc-month").Count);

        await cut.Find("button.export").ClickAsync(new MouseEventArgs());
        await cut.InvokeAsync(() => cut.Instance.Pending);
        await cut.Find("button.print").ClickAsync(new MouseEventArgs());
        await cut.InvokeAsync(() => cut.Instance.Pending);

        Assert.Equal([1, 0], months);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheDaysOfTheScheduleNotDrawnYetAreDrawnBeforeAnExportOrAPrint(bool print)
    {
        CalendarItem[] items = [.. Enumerable.Range(0, 600).Select(static x => Timed($"{x}", Thursday.AddDays(x / 20), 9, 0, 30))];
        var cut = Show(CalendarViewKind.Schedule, items);
        var days = new List<int>();
        runtime.Module.Exporting = () => days.Add(cut.FindAll(".mc-schedule-day").Count);
        Assert.Equal(3, cut.FindAll(".mc-schedule-day").Count);

        await cut.InvokeAsync(() => print ? cut.Instance.PrintAsync() : cut.Instance.ExportSvgAsync());

        Assert.Equal([30], days);
    }

    [Fact]
    public async Task DisposingTheViewDuringAnExportEndsItWithoutContent()
    {
        var cut = Show(CalendarViewKind.Week, []);
        var hold = new TaskCompletionSource();
        runtime.Module.Hold = hold.Task;
        Task<CalendarExportResult>? pending = null;
        await cut.InvokeAsync(() =>
        {
            pending = cut.Instance.ExportSvgAsync();
        });

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        hold.SetResult();
        var result = await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

        Assert.Single(runtime.Module.Exports);
        Assert.Equal((null, null), (result.Content, result.Error));
        Assert.Empty(runtime.Module.Takes);
    }

    [Fact]
    public async Task CancellingAnExportWhileItsImageIsBuiltDropsTheImage()
    {
        var cut = Show(CalendarViewKind.Week, []);
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());
        runtime.Module.Hold = new TaskCompletionSource().Task;
        runtime.Module.DropHold = new TaskCompletionSource().Task;
        using var cancellation = new CancellationTokenSource();
        Task<CalendarExportResult>? pending = null;
        await cut.InvokeAsync(() =>
        {
            pending = cut.Instance.ExportImageAsync(null, cancellation.Token);
        });
        await cut.WaitForAssertionAsync(() => Assert.Equal(2, runtime.Module.Exports.Count));

        await cut.InvokeAsync(cancellation.CancelAsync);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken));
        runtime.Module.Hold = Task.CompletedTask;
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync(null, Xunit.TestContext.Current.CancellationToken));
        Assert.Equal([1, 2, 3], runtime.Module.Exports.Select(static args => (int)args[1]!));
        Assert.Equal([1, 3], runtime.Module.Takes);
        Assert.Equal([2], runtime.Module.Drops);
    }

    [Fact]
    public async Task CancellingAnExportWhileItsImageIsTakenReleasesTheImage()
    {
        var cut = Show(CalendarViewKind.Week, []);
        var hold = new TaskCompletionSource();
        runtime.Module.TakeHold = hold.Task;
        using var cancellation = new CancellationTokenSource();
        Task<CalendarExportResult>? pending = null;
        await cut.InvokeAsync(() =>
        {
            pending = cut.Instance.ExportSvgAsync(null, cancellation.Token);
        });
        await cut.WaitForAssertionAsync(() => Assert.Equal([1], runtime.Module.Takes));

        await cut.InvokeAsync(cancellation.CancelAsync);
        hold.SetResult();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken));
        Assert.Equal(1, runtime.Image.Releases);
        Assert.Empty(runtime.Module.Drops);
    }

    [Fact]
    public async Task AConnectionLostWhileTheImageIsTakenEndsTheExportWithoutContent()
    {
        var cut = Show(CalendarViewKind.Week, []);
        runtime.Module.TakeHold = Task.FromException(new JSDisconnectedException("gone"));

        var result = await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        Assert.Equal((null, null), (result.Content, result.Error));
        Assert.Equal([1], runtime.Module.Takes);
    }

    [Fact]
    public async Task AScriptThatTheBrowserCannotReleaseDoesNotLoseTheImage()
    {
        var cut = Show(CalendarViewKind.Week, []);
        foreach (var error in new Exception[] { new JSException("failed"), new JSDisconnectedException("gone"), new OperationCanceledException(), new ObjectDisposedException("module") })
        {
            runtime.Module.ReleaseError = error;

            var result = await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

            Assert.NotNull(result.Content);
        }
    }

    [Fact]
    public async Task AnImageThatTheBrowserCannotDropIsLeft()
    {
        foreach (var error in new Exception[] { new JSException("failed"), new JSDisconnectedException("gone"), new OperationCanceledException(), new ObjectDisposedException("module") })
        {
            var module = new FailingReference(error);
            await using (module)
            {
                await ScriptCalls.DropExportAsync(module, 1);
            }
        }
    }

    [Fact]
    public async Task PrintOptionsReachTheScript()
    {
        var cut = Show(CalendarViewKind.Week, [Timed("a", Thursday, 9, 30, 70)]);

        await cut.InvokeAsync(() => cut.Instance.PrintAsync());
        await cut.InvokeAsync(() => cut.Instance.PrintAsync(new CalendarPrintOptions { Hours = CalendarExportHours.Visible, Orientation = CalendarPrintOrientation.Portrait }));
        await cut.InvokeAsync(() => cut.Instance.PrintAsync(new CalendarPrintOptions { StartHour = 7, EndHour = 21, Orientation = CalendarPrintOrientation.Landscape }));

        Assert.Equal([(9d, 11d, "auto"), (null, null, "portrait"), (7d, 21d, "landscape")], runtime.Module.Prints.Select(static args => ((double?)args[1], (double?)args[2], (string)args[3]!)));
        Assert.Empty(runtime.Module.Exports);
    }

    private static CalendarItem Timed(string id, DateOnly day, int hour, int minute, int minutes)
    {
        var start = day.ToDateTime(new TimeOnly(hour, minute));
        return new CalendarItem { Id = id, Title = id, Start = start, End = start.AddMinutes(minutes) };
    }

    private IRenderedComponent<MusselCalendarView> Show(CalendarViewKind view, IReadOnlyList<CalendarItem> items) =>
        Render<MusselCalendarView>(parameters => parameters
            .Add(static p => p.View, view)
            .Add(static p => p.Date, Thursday)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.Items, items));

    private (string Format, bool Background, bool Fonts, double Scale, double Quality) Options(int index)
    {
        var args = runtime.Module.Exports[index];
        return ((string)args[2]!, (bool)args[3]!, (bool)args[4]!, (double)args[5]!, (double)args[6]!);
    }

    private List<(double? Start, double? End)> Hours() =>
        [.. runtime.Module.Exports.Select(static args => ((double?)args[7], (double?)args[8]))];

    public sealed class ExportHost : ComponentBase
    {
        private CalendarViewKind view = CalendarViewKind.Week;

        private MusselCalendarView calendar = default!;

        public Task Pending { get; private set; } = Task.CompletedTask;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "class", "export");
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create(this, () => Start(() => calendar.ExportSvgAsync())));
            builder.CloseElement();
            builder.OpenElement(3, "button");
            builder.AddAttribute(4, "class", "print");
            builder.AddAttribute(5, "onclick", EventCallback.Factory.Create(this, () => Start(() => calendar.PrintAsync())));
            builder.CloseElement();
            builder.OpenComponent<MusselCalendarView>(6);
            builder.AddComponentParameter(7, nameof(MusselCalendarView.View), view);
            builder.AddComponentParameter(8, nameof(MusselCalendarView.Date), Thursday);
            builder.AddComponentParameter(9, nameof(MusselCalendarView.Culture), CultureInfo.InvariantCulture);
            builder.AddComponentReferenceCapture(10, x => calendar = (MusselCalendarView)x);
            builder.CloseComponent();
        }

        private void Start(Func<Task> action)
        {
            view = view == CalendarViewKind.Week ? CalendarViewKind.Month : CalendarViewKind.Week;
            StateHasChanged();
            Pending = action();
        }
    }
}
