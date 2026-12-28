using System.Collections.Concurrent;
using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>Template Method. A source stays fenced until its exact preparation is resolved.</summary>
public abstract class InstanceHandoff<TSource, TPeer, TImage, TArrival>
    where TSource : class where TPeer : class where TArrival : class, IPreparedTransfer
{
    private readonly ConcurrentDictionary<string, byte> _active = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (TSource Host, TArrival Arrival, TPeer Peer)> _pending = new(StringComparer.Ordinal);

    protected abstract TSource Find(string id);
    protected abstract Task<TImage> Freeze(TSource source);
    protected abstract Task<TArrival> Prepare(TPeer peer, TImage image);
    protected abstract void Publish(TSource source, TArrival arrival, TPeer peer);
    protected abstract Task Resume(TSource source);
    protected abstract Exception Conflict();

    public async Task MoveAsync(string id, TPeer destination)
    {
        if (!_active.TryAdd(id, 0)) throw Conflict();
        try
        {
            if (_pending.TryGetValue(id, out var prior) && !ReferenceEquals(prior.Peer, destination))
                throw Conflict();
            await MoveCore(id, destination).ConfigureAwait(false);
        }
        finally { _active.TryRemove(id, out _); }
    }

    private async Task MoveCore(string id, TPeer destination)
    {
        TSource? source = null;
        TArrival? arrival = null;
        try
        {
            if (_pending.TryRemove(id, out var pending))
            {
                source = pending.Host;
                arrival = pending.Arrival;
            }
            else
            {
                source = Find(id);
                var image = await Freeze(source).ConfigureAwait(false);
                arrival = await Prepare(destination, image).ConfigureAwait(false);
            }
            Publish(source, arrival, destination);
        }
        catch (UncertainCommitException) when (source is not null && arrival is not null)
        {
            _pending[id] = (source, arrival, destination);
            throw;
        }
        catch (Exception failure)
        {
            try
            {
                if (arrival?.IsCommitted == true) Publish(source!, arrival, destination);
                else
                {
                    try { arrival?.Abort(); }
                    finally { if (source is not null) await Resume(source).ConfigureAwait(false); }
                }
            }
            catch (Exception recovery)
            {
                throw new AggregateException("Transfer recovery failed.", failure, recovery);
            }
            throw;
        }
    }
}
