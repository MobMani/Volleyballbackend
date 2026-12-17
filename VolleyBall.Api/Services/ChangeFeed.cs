using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Services;

/// <summary>
/// Live updates for /api/events (server-sent events, built into every browser). After each change
/// every open app gets a "changed" event naming what changed, e.g. "auction,players", and fetches
/// just that from /api/state. "private" (the phone numbers) is only a name here: the organiser's
/// app then fetches it with their log-in.
/// </summary>
public class ChangeFeed
{
    public static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(25);

    private readonly Lock _lock = new();
    private readonly List<Channel<string>> _subscribers = [];

    public ChangeFeed(DataStore data) => data.Changed += areas => Publish(string.Join(",", areas));

    public int Subscribers { get { lock (_lock) return _subscribers.Count; } }

    private void Publish(string areas)
    {
        lock (_lock)
            foreach (var s in _subscribers) s.Writer.TryWrite(areas);
    }

    /// <summary>Events for one open app, until it disconnects. A comment-like "ping" keeps proxies from closing it.</summary>
    public async IAsyncEnumerable<SseItem<string>> Subscribe([EnumeratorCancellation] CancellationToken ct)
    {
        // A phone that stops reading only misses old events; it still gets the newest ones.
        var channel = Channel.CreateBounded<string>(new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropOldest });
        lock (_lock) _subscribers.Add(channel);
        try
        {
            yield return new SseItem<string>("", "ready");
            while (!ct.IsCancellationRequested)
            {
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
                wait.CancelAfter(KeepAlive);
                string? areas = null;
                try
                {
                    areas = await channel.Reader.ReadAsync(wait.Token);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                }
                yield return areas is null ? new SseItem<string>("", "ping") : new SseItem<string>(areas, "changed");
            }
        }
        finally
        {
            lock (_lock) _subscribers.Remove(channel);
        }
    }
}
