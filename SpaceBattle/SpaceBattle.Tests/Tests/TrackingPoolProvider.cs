using System.Collections.Concurrent;
using Microsoft.Extensions.ObjectPool;

namespace SpaceBattle.Tests;

internal sealed class TrackingPoolProvider(int capacity = 1) : ObjectPoolProvider
{
    private readonly DefaultObjectPoolProvider _inner = new() { MaximumRetained = capacity };
    public ConcurrentQueue<object> Rentals { get; } = new();
    public ConcurrentQueue<object> Returns { get; } = new();

    public override ObjectPool<T> Create<T>(IPooledObjectPolicy<T> policy) =>
        new TrackingPool<T>(_inner.Create(policy), this);

    private sealed class TrackingPool<T>(ObjectPool<T> inner, TrackingPoolProvider provider) : ObjectPool<T> where T : class
    {
        public override T Get()
        {
            var item = inner.Get();
            provider.Rentals.Enqueue(item);
            return item;
        }

        public override void Return(T item)
        {
            inner.Return(item);
            provider.Returns.Enqueue(item);
        }
    }
}
