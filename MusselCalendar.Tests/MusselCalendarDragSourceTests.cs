namespace MusselCalendar;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

public sealed class MusselCalendarDragSourceTests : BunitContext
{
    public MusselCalendarDragSourceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void TheRootCarriesTheValuesOfTheSourceAndTheAttributesOfTheApp()
    {
        var cut = Render<MusselCalendarDragSource>(static parameters => parameters
            .Add(static p => p.Value, "task-1")
            .Add(static p => p.Duration, TimeSpan.FromMinutes(90))
            .Add(static p => p.Title, "Report")
            .Add(static p => p.Color, "#3274d9")
            .AddUnmatched("class", "task")
            .AddUnmatched("id", "first")
            .AddChildContent("<span>Report</span>"));

        var root = cut.Find("div");
        Assert.Equal("mussel-calendar-drag-source task", root.GetAttribute("class"));
        Assert.Equal("first", root.GetAttribute("id"));
        Assert.Equal("task-1", root.GetAttribute("data-mussel-value"));
        Assert.Equal("54000000000", root.GetAttribute("data-mussel-duration"));
        Assert.Equal("Report", root.GetAttribute("data-mussel-title"));
        Assert.Equal("#3274d9", root.GetAttribute("data-mussel-color"));
        Assert.Equal("Report", root.QuerySelector("span")?.TextContent);
    }

    [Fact]
    public void ALengthThatIsNotPositiveAndAnUnsafeColorAreLeftOut()
    {
        var cut = Render<MusselCalendarDragSource>(static parameters => parameters
            .Add(static p => p.Duration, TimeSpan.Zero)
            .Add(static p => p.Color, "red; position: fixed"));

        var root = cut.Find("div");
        Assert.Equal("mussel-calendar-drag-source", root.GetAttribute("class"));
        Assert.False(root.HasAttribute("data-mussel-value"));
        Assert.False(root.HasAttribute("data-mussel-duration"));
        Assert.False(root.HasAttribute("data-mussel-title"));
        Assert.False(root.HasAttribute("data-mussel-color"));

        cut.Render(static parameters => parameters.Add(static p => p.Duration, TimeSpan.FromMinutes(-30)).Add(static p => p.Color, "url(x)"));
        Assert.False(root.HasAttribute("data-mussel-duration"));
        Assert.False(root.HasAttribute("data-mussel-color"));
    }

    [Fact]
    public async Task TheScriptIsAttachedToTheRootAndReleasedWhenTheSourceIsDisposed()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarDragSource>(static parameters => parameters.Add(static p => p.Value, "task-1"));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("attachSource", runtime.Module.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        Assert.Equal(["attachSource"], runtime.Module.Calls);
        Assert.Equal(["dispose"], instance.Calls);
        Assert.True(instance.Released);
        Assert.True(runtime.Module.Released);
    }

    [Fact]
    public async Task TheScriptThatArrivesAfterTheSourceIsGoneIsReleased()
    {
        var runtime = new LateRuntime();
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarDragSource>(static parameters => parameters.Add(static p => p.Value, "task-1"));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));

        await cut.WaitForAssertionAsync(() => Assert.True(runtime.Module.Released));
        Assert.Empty(runtime.Module.Calls);
    }

    [Fact]
    public async Task DisposingWhileTheScriptIsAttachingReleasesWhatAttachReturns()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Hold = "attachSource", Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselCalendarDragSource>(static parameters => parameters.Add(static p => p.Value, "task-1"));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("attachSource", runtime.Module.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        await cut.InvokeAsync(runtime.Module.Resume.SetResult);

        await cut.WaitForAssertionAsync(() => Assert.True(instance.Released));
        Assert.Equal(["dispose"], instance.Calls);
    }
}
