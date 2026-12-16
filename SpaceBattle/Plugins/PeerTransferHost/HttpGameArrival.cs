using System.Net;
using System.Net.Http.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class HttpGameArrival(IPeerTransferConnection connection, string route, TimeSpan retryDelay) : IGameArrival
{
    private readonly object _gate = new();
    private bool _committed;
    private bool _aborted;

    public bool IsCommitted { get { lock (_gate) return _committed; } }

    public async Task Prepare(string snapshot)
    {
        try
        {
            var status = await connection.Send(HttpMethod.Put, route, JsonContent.Create(new PeerPreparation(snapshot)))
                .ConfigureAwait(false);
            PeerTransferConnection.Require(status, HttpStatusCode.Created);
        }
        catch (IOException)
        {
            await AbortPeer().ConfigureAwait(false);
            throw;
        }
    }

    public void Commit(IReadOnlyCollection<IMessage> buffered)
    {
        ArgumentNullException.ThrowIfNull(buffered);
        lock (_gate)
        {
            if (_committed) return;
            if (_aborted) throw new InvalidOperationException("The transfer was aborted.");
            var messages = buffered.Select(PeerMessage.From).ToArray();
            _committed = Confirm(messages).GetAwaiter().GetResult();
            _aborted = !_committed;
            Forget().GetAwaiter().GetResult();
            if (_aborted) throw new IOException("The target aborted the transfer before committing.");
        }
    }

    public void Abort()
    {
        lock (_gate)
        {
            if (_committed || _aborted) return;
            AbortPeer().GetAwaiter().GetResult();
            _aborted = true;
        }
    }

    private async Task<bool> Confirm(PeerMessage[] messages)
    {
        const int attempts = 3;
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                var status = await connection.Send(HttpMethod.Put, route + PeerTransferRoutes.Commit,
                    JsonContent.Create(messages)).ConfigureAwait(false);
                if (status == HttpStatusCode.NoContent) return true;
                if (status == HttpStatusCode.Gone) return false;
                if ((int)status is >= 400 and < 500)
                {
                    var outcome = await connection.Send(HttpMethod.Put, route + PeerTransferRoutes.Abort).ConfigureAwait(false);
                    if (outcome == HttpStatusCode.NoContent) return true;
                    if (outcome == HttpStatusCode.Gone) return false;
                }
            }
            catch (IOException) { }
            // A missing acknowledgement cannot prove the game was not activated.
            if (attempt < attempts) await Task.Delay(retryDelay).ConfigureAwait(false);
        }
        throw new TransferOutcomeUnknownException();
    }

    private async Task AbortPeer()
    {
        try
        {
            if (await connection.Send(HttpMethod.Put, route + PeerTransferRoutes.Abort).ConfigureAwait(false)
                == HttpStatusCode.Gone) await Forget().ConfigureAwait(false);
        }
        catch (IOException) { }
    }

    private async Task Forget()
    {
        try { await connection.Send(HttpMethod.Delete, route).ConfigureAwait(false); }
        catch (IOException) { }
    }
}
