using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace IdeaBoard.App.Presentation;

/// <summary>
/// Merges committed domain changes and query-input changes into one push stream that MVUX feeds
/// project via Feed.AsyncEnumerable. Every listener gets an immediate first tick, then one tick per bump.
/// </summary>
public sealed class RefreshSignal
{
    private readonly Lock _gate = new();
    private readonly List<Channel<long>> _listeners = [];
    private long _version;

    public void Bump()
    {
        lock (_gate)
        {
            _version++;
            foreach (var listener in _listeners)
            {
                listener.Writer.TryWrite(_version);
            }
        }
    }

    public async IAsyncEnumerable<long> Listen([EnumeratorCancellation] CancellationToken ct = default)
    {
        var channel = Channel.CreateUnbounded<long>(new UnboundedChannelOptions { SingleReader = true });
        lock (_gate)
        {
            _listeners.Add(channel);
            channel.Writer.TryWrite(_version);
        }
        try
        {
            await foreach (var version in channel.Reader.ReadAllAsync(ct))
            {
                // Coalesce bursts: only surface the newest pending version.
                var latest = version;
                while (channel.Reader.TryRead(out var next))
                {
                    latest = next;
                }
                yield return latest;
            }
        }
        finally
        {
            lock (_gate)
            {
                _listeners.Remove(channel);
            }
        }
    }
}
