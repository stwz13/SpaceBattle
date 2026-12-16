using System.Collections.Concurrent;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class IncomingTransfers(Func<IRemoteServer> local, PeerTransferOptions options, TimeProvider clock,
    ILogger<IncomingTransfers> log, IGameInputFacade input) : IIncomingTransfers, ITransferExpiry
{
    private readonly ConcurrentDictionary<Guid, IncomingTransfer> _transfers = new();

    public async Task Prepare(Guid id, PeerPreparation preparation)
    {
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(preparation.Snapshot) || _transfers.ContainsKey(id))
            throw new MessageFormatException("Invalid transfer preparation.");
        var gameId = input.ReadSnapshot(preparation.Snapshot).GameId;
        if (string.IsNullOrWhiteSpace(gameId))
            throw new MessageFormatException("The snapshot needs a game identifier.");
        var arrival = await local().Receive(preparation.Snapshot).ConfigureAwait(false);
        var transfer = new IncomingTransfer(arrival, gameId, clock.GetUtcNow() + options.PreparedLifetime, log);
        if (_transfers.TryAdd(id, transfer)) return;
        arrival.Abort();
        throw new MessageFormatException("The transfer already exists.");
    }

    public bool Commit(Guid id, PeerMessage[] messages) => Find(id).Commit(messages, clock.GetUtcNow());
    public bool Abort(Guid id) => Find(id).Abort();
    public void Send(PeerMessage message) => local().Send(message.Read());

    public void Forget(Guid id)
    {
        if (_transfers.TryGetValue(id, out var transfer) && transfer.IsFinished)
            _transfers.TryRemove(new KeyValuePair<Guid, IncomingTransfer>(id, transfer));
    }

    private IncomingTransfer Find(Guid id) => _transfers.TryGetValue(id, out var transfer)
        ? transfer : throw new KeyNotFoundException("Unknown incoming transfer.");

    public void Expire()
    {
        var now = clock.GetUtcNow();
        foreach (var transfer in _transfers.Values) transfer.Expire(now);
    }

    public void AbortPending()
    {
        foreach (var transfer in _transfers.Values) transfer.Abort();
    }
}
