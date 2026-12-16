using SpaceBattle.Lib;

namespace SpaceBattle.Http;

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
