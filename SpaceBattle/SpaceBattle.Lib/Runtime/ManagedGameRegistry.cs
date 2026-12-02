using System.Collections.Concurrent;
namespace SpaceBattle.Lib;

public sealed class ManagedGameRegistry(ConcurrentDictionary<string, IGameHost> hosts) : IManagedGameRegistry
{
    private readonly ConcurrentDictionary<string, IGameHost> _hosts = hosts ?? throw new ArgumentNullException(nameof(hosts));

    public IReadOnlyCollection<IManagedGameHost> Games => _hosts.Values.OfType<IManagedGameHost>().ToArray();
    public IGameHost Find(string id) => _hosts.TryGetValue(id, out var host)
        ? host : throw new KeyNotFoundException($"Game '{id}' was not found.");
    public IManagedGameHost FindManaged(string id) => Find(id) is IManagedGameHost host
        ? host : throw new InvalidOperationException($"Game '{id}' is not managed.");
    public bool Contains(string id) => _hosts.ContainsKey(id);
    public void Add(string id, IGameHost host)
    {
        if (!_hosts.TryAdd(id, host)) throw new ArgumentException($"Game '{id}' already exists.");
    }
    public bool Remove(string id) => _hosts.TryRemove(id, out _);
}
