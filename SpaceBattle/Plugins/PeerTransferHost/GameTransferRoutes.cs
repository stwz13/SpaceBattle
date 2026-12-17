using System.Collections.Concurrent;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class GameTransferRoutes(PeerTransferOptions options) : IGameLocation
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<Uri?>> _routes = new(StringComparer.Ordinal);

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
        var pending = new TaskCompletionSource<Uri?>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_routes.TryAdd(id, pending)) throw new TransferConflictException();
        try { await server.Runtime.Transfer(id, target); }
        finally
        {
            if (game is IManagedGameHost { State: GameHostState.Moved }) pending.SetResult(new Uri(address));
            else
            {
                _routes.TryRemove(id, out _);
                pending.SetResult(null);
            }
        }
    }

    public Task<Uri?> Locate(string id, CancellationToken cancellation) =>
        _routes.TryGetValue(id, out var route)
            ? route.Task.WaitAsync(options.RequestTimeout, cancellation)
            : Task.FromResult<Uri?>(null);
}
