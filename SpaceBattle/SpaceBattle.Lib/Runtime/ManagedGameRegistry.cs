using System.Collections.Concurrent;

namespace SpaceBattle.Lib;

public sealed class ManagedGameRegistry : IManagedGameRegistry
{
    private readonly ConcurrentDictionary<string, IGameHost> _hosts;
    private readonly HashSet<string> _activating;
    internal Action<IManagedGameHost> OnActivated { get; set; } = static _ => { };
    public bool RemoveCurrent(IManagedGameHost host) => _hosts.TryRemove(new(host.Id, host));
    internal bool IsCurrent(IManagedGameHost host) => ReferenceEquals(_hosts.GetValueOrDefault(host.Id), host);

    public ManagedGameRegistry(ConcurrentDictionary<string, IGameHost> hosts)
    {
        _hosts = hosts ?? throw new ArgumentNullException(nameof(hosts));
        _activating = new HashSet<string>(hosts.Comparer);
    }

    public IReadOnlyCollection<IManagedGameHost> Games
    {
        get
        {
            lock (_activating)
                return _hosts.Where(game => !_activating.Contains(game.Key)).Select(game => game.Value)
                    .OfType<IManagedGameHost>().ToArray();
        }
    }

    public IGameHost Find(string id)
    {
        lock (_activating)
        {
            if (_activating.Contains(id)) throw Missing(id);
            return FindRegistered(id);
        }
    }

    // Error recovery can address a host while activation still owns its reservation.
    public IManagedGameHost FindManaged(string id) => FindRegistered(id) is IManagedGameHost host
        ? host : throw new InvalidOperationException($"Game '{id}' is not managed.");

    private IGameHost FindRegistered(string id) => _hosts.TryGetValue(id, out var host) ? host : throw Missing(id);
    private static KeyNotFoundException Missing(string id) => new($"Game '{id}' was not found.");

    public bool Contains(string id) => _hosts.ContainsKey(id);

    public void Add(string id, IGameHost host)
    {
        if (!_hosts.TryAdd(id, host)) throw new ArgumentException($"Game '{id}' already exists.");
    }

    public bool Remove(string id)
    {
        lock (_activating)
        {
            if (_hosts.TryGetValue(id, out var host) && host is ITransferGuard { Frozen: true }) return false;
            return !_activating.Contains(id) && _hosts.TryRemove(id, out _);
        }
    }

    public async Task RegisterAfterActivation(string id, IManagedGameHost host, Func<Task> activate)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(activate);
        lock (_activating)
        {
            Add(id, host);
            _activating.Add(id);
        }
        var activated = false;
        try
        {
            await activate().ConfigureAwait(false);
            activated = true;
        }
        finally
        {
            lock (_activating)
            {
                if (!activated) _hosts.TryRemove(id, out _);
                _activating.Remove(id);
                if (activated) OnActivated(host);
            }
        }
    }
}
