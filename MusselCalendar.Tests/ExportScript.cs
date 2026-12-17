namespace MusselCalendar;

using Microsoft.JSInterop;

internal sealed class ExportRuntime : IJSRuntime
{
    public ExportModule Module { get; } = new();

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
        identifier == "import" ? new ValueTask<TValue>((TValue)(object)Module) : default;

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
}

internal sealed class ExportModule : IJSObjectReference
{
    private readonly ExportContent reference;

    public ExportModule()
    {
        reference = new ExportContent(this);
    }

    public List<object?[]> Exports { get; } = [];

    public List<object?[]> Prints { get; } = [];

    public List<int> Takes { get; } = [];

    public int Answer { get; set; } = 1;

    public byte[] Content { get; set; } = [];

    public Task Hold { get; set; } = Task.CompletedTask;

    public Action? Exporting { get; set; }

    public ValueTask DisposeAsync() => reference.DisposeAsync();

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        if (identifier == "exportView")
        {
            Exports.Add(args ?? []);
            Exporting?.Invoke();
            return new ValueTask<TValue>(Hold.ContinueWith(_ => (TValue)(object)Answer, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default));
        }

        if (identifier == "printView")
        {
            Prints.Add(args ?? []);
            Exporting?.Invoke();
            return default;
        }

        if (identifier == "takeExport")
        {
            Takes.Add((int)args![1]!);
            return new ValueTask<TValue>((TValue)(object)reference);
        }

        return typeof(TValue) == typeof(IJSObjectReference) ? new ValueTask<TValue>((TValue)(object)this) : default;
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
}

internal sealed class ExportContent(ExportModule module) : IJSStreamReference
{
    public long Length => module.Content.Length;

    public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) => ValueTask.FromResult<Stream>(new MemoryStream(module.Content));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
