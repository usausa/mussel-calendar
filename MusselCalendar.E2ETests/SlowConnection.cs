namespace MusselCalendar.E2ETests;

using System.Text.RegularExpressions;
using System.Threading.Channels;

internal static partial class SlowConnection
{
    public static Task AddAsync(IBrowserContext context, int delay) =>
        context.RouteWebSocketAsync(HubPattern(), socket =>
        {
            var server = socket.ConnectToServer();
            socket.OnMessage(After(delay, server));
            server.OnMessage(After(delay, socket));
        });

    [GeneratedRegex("_blazor")]
    private static partial Regex HubPattern();

    private static Action<IWebSocketFrame> After(int delay, IWebSocketRoute target)
    {
        var frames = Channel.CreateUnbounded<(long Due, IWebSocketFrame Frame)>();
        _ = SendAsync(frames.Reader, target);
        return frame => frames.Writer.TryWrite((Environment.TickCount64 + delay, frame));
    }

    private static async Task SendAsync(ChannelReader<(long Due, IWebSocketFrame Frame)> frames, IWebSocketRoute target)
    {
        await foreach (var (due, frame) in frames.ReadAllAsync().ConfigureAwait(false))
        {
            var wait = due - Environment.TickCount64;
            if (wait > 0)
            {
                await Task.Delay((int)wait).ConfigureAwait(false);
            }

            if (frame.Text is { } text)
            {
                target.Send(text);
            }
            else
            {
                target.Send(frame.Binary!);
            }
        }
    }
}
