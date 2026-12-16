using System.Threading.Channels;
using Microsoft.Extensions.Logging;
namespace SpaceBattle.Plugins.BattlePlayback;

public sealed class BattleEventStream : IAsyncDisposable
{
    private long _dropped;
    public long Dropped => Interlocked.Read(ref _dropped);

    private readonly CancellationTokenSource _stop = new();
    private readonly List<Channel<BattleEvent>> _channels = [];
    private readonly List<Task> _workers = [];

    public BattleEventStream(IEnumerable<IBattleObserver> observers, ILogger<BattleEventStream> logger)
    {
        ArgumentNullException.ThrowIfNull(observers);
        ArgumentNullException.ThrowIfNull(logger);
        foreach (var observer in observers)
        {
            var queue = Channel.CreateBounded<BattleEvent>(new BoundedChannelOptions(256)
            {
                SingleReader = true,
                FullMode = BoundedChannelFullMode.DropOldest
            }, _ => Interlocked.Increment(ref _dropped));
            _channels.Add(queue);
            _workers.Add(Deliver(queue.Reader, observer, logger, _stop.Token));
        }
    }

    public void Publish(BattleEvent value)
    {
        foreach (var queue in _channels) queue.Writer.TryWrite(value);
    }

    private static async Task Deliver(ChannelReader<BattleEvent> reader, IBattleObserver observer,
        ILogger logger, CancellationToken token)
    {
        await foreach (var value in reader.ReadAllAsync().ConfigureAwait(false))
        {
            if (token.IsCancellationRequested) return;
            try { await observer.Observe(value, token).WaitAsync(token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (Exception) { logger.LogWarning("Battle observer failed at tick {Tick}", value.Tick); }
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var queue in _channels) queue.Writer.TryComplete();
        var shutdown = Task.WhenAll(_workers.Append(_stop.CancelAsync()));
        try { await shutdown.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false); }
        catch (TimeoutException)
        {
            // A synchronous callback can ignore cancellation. Release its source after it returns.
            _ = shutdown.ContinueWith(_ => _stop.Dispose(), TaskScheduler.Default);
            return;
        }
        _stop.Dispose();
    }
}
