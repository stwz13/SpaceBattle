using System.Collections.Concurrent;

namespace Platform.Runtime;

/// <summary>Reserve an address while a peer is deciding. Never retain the pool gate between messages.</summary>
public sealed class RecoveryReservations<TMessage, TArrival>(
    Func<Action<IReadOnlyCollection<TMessage>>, Action, TArrival> create, Func<Exception> busy)
{
    private readonly ConcurrentDictionary<string, byte> _held = new(StringComparer.Ordinal);

    public TArrival Prepare(string id, Action<IReadOnlyCollection<TMessage>> activate)
    {
        if (!_held.TryAdd(id, 0)) throw busy();
        void Release() => _held.TryRemove(id, out _);
        try
        {
            return create(messages =>
            {
                activate(messages);
                Release();
            }, Release);
        }
        catch { Release(); throw; }
    }
}
