using System.Collections.Concurrent;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class GameTransferRoutes : IGameLocation, IGameIdAdmission
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<Uri?>> _routes = new(StringComparer.Ordinal);

    private readonly PeerTransferOptions options;
    private readonly ITransferRouteStore _store;
    private readonly HashSet<string> _recovered = new(StringComparer.Ordinal);

    public GameTransferRoutes(PeerTransferOptions options, ITransferRouteStore store)
    {
        this.options = options;
        _store = store;
        foreach (var (id, route) in store.Load())
        {
            if (string.IsNullOrWhiteSpace(id) || route is null ||
                !options.Peers.TryGetValue(route.Destination, out var address))
                throw new InvalidDataException("Transfer route requires a configured destination.");
            _recovered.Add(id);
            var entry = new TaskCompletionSource<Uri?>();
            if (route.Committed) entry.SetResult(new Uri(address));
            else entry.SetCanceled();
            _routes[id] = entry;
        }
    }

    public bool HasRecoveredRoutes => _recovered.Count != 0;
    public bool Recovered(string id) => _recovered.Contains(id);
    public string? Denial(string gameId) => _routes.ContainsKey(gameId) ? "Game has an outgoing transfer." : null;

    public async Task Transfer(IServerApplication server, IReadOnlyDictionary<string, IRemoteServer> peers,
        string id, string destination)
    {
        if (!peers.TryGetValue(destination, out var target)) throw new KeyNotFoundException("Unknown destination.");
        var game = server.Runtime.Find(id);
        if (!options.Peers.TryGetValue(destination, out var address))
        {
            await server.Runtime.Transfer(id, target);
            return;
        }
        var pending = new TaskCompletionSource<Uri?>(destination, TaskCreationOptions.RunContinuationsAsynchronously);
        if (_routes.TryAdd(id, pending))
        {
            try { _store.Save(id, new TransferRoute(destination, false)); }
            catch
            {
                _routes.TryRemove(id, out _);
                pending.SetResult(null);
                throw;
            }
        }
        else if (!_routes.TryGetValue(id, out var previous) || !previous.Task.IsCanceled ||
            !Equals(previous.Task.AsyncState, destination) || !_routes.TryUpdate(id, pending, previous))
            throw new TransferConflictException();

        try { await server.Runtime.Transfer(id, target); }
        finally
        {
            try
            {
                if (game is IManagedGameHost { State: GameHostState.Moved })
                {
                    pending.SetResult(new Uri(address));
                    _store.Save(id, new TransferRoute(destination, true));
                }
                else if (game is IManagedGameHost { State: GameHostState.Running } or null)
                {
                    _store.Save(id, null);
                    _routes.TryRemove(id, out _);
                    pending.SetResult(null);
                }
            }
            finally { pending.TrySetCanceled(); }
        }
    }

    public Task<Uri?> Locate(string id, CancellationToken cancellation) =>
        _routes.TryGetValue(id, out var route)
            ? route.Task.WaitAsync(options.RequestTimeout, cancellation)
            : Task.FromResult<Uri?>(null);
}
