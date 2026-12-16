using System.Threading.Channels;
using Microsoft.Extensions.Logging;
namespace SpaceBattle.Plugins.BattlePlayback;

public sealed class BattleEventStream : IAsyncDisposable
{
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
            });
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
            try { await observer.Observe(value, token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (Exception error) { logger.LogWarning(error, "Battle observer failed at tick {Tick}", value.Tick); }
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var queue in _channels) queue.Writer.TryComplete();
        await _stop.CancelAsync().ConfigureAwait(false);
        await Task.WhenAll(_workers).ConfigureAwait(false);
        _stop.Dispose();
    }
}
