namespace MusselCalendar;

using Microsoft.JSInterop;

internal sealed class ExportRuntime : IJSRuntime
{
    public ExportRuntime()
    {
        Module = new ExportModule(Image);
    }

    public ExportContent Image { get; } = new();

    public ExportModule Module { get; }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
        identifier == "import" ? new ValueTask<TValue>((TValue)(object)Module) : default;

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
}

internal sealed class ExportModule(ExportContent image) : IJSObjectReference
{
    public List<object?[]> Exports { get; } = [];

    public List<object?[]> Prints { get; } = [];

    public List<int> Takes { get; } = [];

    public List<int> Drops { get; } = [];

    public int Answer { get; set; } = 1;

    public Task Hold { get; set; } = Task.CompletedTask;

    public Task TakeHold { get; set; } = Task.CompletedTask;

    public Task DropHold { get; set; } = Task.CompletedTask;

    public Action? Exporting { get; set; }

    public Exception? ReleaseError { get; set; }

    public ValueTask DisposeAsync() => ReleaseError is { } error ? ValueTask.FromException(error) : ValueTask.CompletedTask;

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        if (identifier == "exportView")
        {
            Exports.Add(args ?? []);
            Exporting?.Invoke();
            return new ValueTask<TValue>(AfterAsync(Hold, () => (TValue)(object)Answer, cancellationToken));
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
            return new ValueTask<TValue>(AfterAsync(TakeHold, () => (TValue)(object)image, cancellationToken));
        }

        if (identifier == "dropExport")
        {
            Drops.Add((int)args![1]!);
            return new ValueTask<TValue>(AfterAsync(DropHold, static () => default(TValue)!, cancellationToken));
        }

        return typeof(TValue) == typeof(IJSObjectReference) ? new ValueTask<TValue>((TValue)(object)this) : default;
    }

    private static async Task<TValue> AfterAsync<TValue>(Task hold, Func<TValue> answer, CancellationToken cancellationToken)
    {
        await hold.WaitAsync(cancellationToken).ConfigureAwait(false);
        return answer();
    }
}

internal sealed class ExportContent : IJSStreamReference
{
    public byte[] Data { get; set; } = [];

    public int Releases { get; private set; }

    public long Length => Data.Length;

    public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) => ValueTask.FromResult<Stream>(new MemoryStream(Data));

    public ValueTask DisposeAsync()
    {
        Releases++;
        return ValueTask.CompletedTask;
    }
}

internal sealed class FailingReference(Exception error) : IJSObjectReference
{
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromException<TValue>(error);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromException<TValue>(error);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
