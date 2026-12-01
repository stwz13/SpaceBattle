using System.Collections.Concurrent;
using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal interface IIncomingTransfers
{
    Task Prepare(Guid id, PeerPreparation preparation);
    bool Commit(Guid id, PeerMessage[] messages);
    bool Abort(Guid id);
    void Send(PeerMessage message);
    void Forget(Guid id);
}

internal interface ITransferExpiry
{
    void Expire();
    void AbortPending();
}

internal sealed class IncomingTransfers(Func<IRemoteServer> local, PeerTransferOptions options, TimeProvider clock,
    ILogger<IncomingTransfers> log) : IIncomingTransfers, ITransferExpiry
{
    private readonly ConcurrentDictionary<Guid, IncomingTransfer> _transfers = new();

    public async Task Prepare(Guid id, PeerPreparation preparation)
    {
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(preparation.Snapshot) || _transfers.ContainsKey(id))
            throw new MessageFormatException("Invalid transfer preparation.");
        using var snapshot = JsonDocument.Parse(preparation.Snapshot);
        if (snapshot.RootElement.ValueKind != JsonValueKind.Object
            || !snapshot.RootElement.TryGetProperty("gameId", out var game)
            || game.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(game.GetString()))
            throw new MessageFormatException("The snapshot needs a game identifier.");
        var arrival = await local().Receive(preparation.Snapshot).ConfigureAwait(false);
        var transfer = new IncomingTransfer(arrival, game.GetString()!, clock.GetUtcNow() + options.PreparedLifetime, log);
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

internal sealed class TransferExpiryService(ITransferExpiry expiry, PeerTransferOptions options, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.RequestTimeout, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
                expiry.Expire();
        }
        finally { expiry.AbortPending(); }
    }
}

internal sealed class IncomingTransfer(IGameArrival arrival, string gameId, DateTimeOffset deadline, ILogger log)
{
    private readonly object _gate = new();
    private IGameArrival? _prepared = arrival;
    private bool _committed;

    public bool IsFinished { get { lock (_gate) return _prepared is null; } }

    public bool Commit(PeerMessage[] messages, DateTimeOffset now)
    {
        lock (_gate)
        {
            Expire(now);
            if (_prepared is not { } prepared) return _committed;
            var buffer = messages.Select(Read).ToArray();
            try { prepared.Commit(buffer); }
            catch (Exception error)
            {
                log.LogError(error, "Failed to activate transferred game {GameId}.", gameId);
                if (!prepared.IsCommitted) return Abort();
            }
            _committed = true;
            _prepared = null;
            return true;
        }
    }

    public bool Abort()
    {
        lock (_gate)
        {
            _prepared?.Abort();
            _prepared = null;
            return _committed;
        }
    }

    public void Expire(DateTimeOffset now)
    {
        if (now >= deadline) Abort();
    }

    private IMessage Read(PeerMessage message)
    {
        if (message is null || message.GameId != gameId)
            throw new MessageFormatException("A buffered message belongs to another game.");
        return message.Read();
    }
}
