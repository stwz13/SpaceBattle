using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal interface IPeerTransferConnection
{
    Task<HttpStatusCode> Send(HttpMethod method, string route, HttpContent? content = null);
}

internal sealed class PeerTransferConnection(IHttpClientFactory clients, Uri origin, string sharedKey) : IPeerTransferConnection
{
    public const string ClientName = "PeerTransfer";

    public async Task<HttpStatusCode> Send(HttpMethod method, string route, HttpContent? content = null)
    {
        using var client = clients.CreateClient(ClientName);
        using var request = new HttpRequestMessage(method, new Uri(origin, route)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sharedKey);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            return response.StatusCode;
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            throw new IOException("The transfer peer did not respond.", error);
        }
    }

    public static void Require(HttpStatusCode actual, HttpStatusCode expected)
    {
        if (actual == expected) return;
        throw actual switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new UnauthorizedAccessException("The transfer peer refused the request."),
            HttpStatusCode.ServiceUnavailable => new ServerOverloadedException("The transfer peer is busy."),
            HttpStatusCode.Conflict => new TransferConflictException(),
            HttpStatusCode.NotFound => new KeyNotFoundException("The transfer peer could not find the game."),
            _ => new IOException($"The transfer peer returned HTTP {(int)actual}."),
        };
    }
}

internal sealed class HttpRemoteServer(IPeerTransferConnection connection, TimeSpan retryDelay) : IRemoteServer
{
    public async Task<IGameArrival> Receive(string snapshot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot);
        var arrival = new HttpGameArrival(connection, PeerTransferRoutes.Session(Guid.NewGuid()), retryDelay);
        await arrival.Prepare(snapshot).ConfigureAwait(false);
        return arrival;
    }

    public void Send(IMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var status = connection.Send(HttpMethod.Post, PeerTransferRoutes.Root + PeerTransferRoutes.Messages,
            JsonContent.Create(PeerMessage.From(message))).GetAwaiter().GetResult();
        PeerTransferConnection.Require(status, HttpStatusCode.NoContent);
    }
}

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
        while (true)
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
            await Task.Delay(retryDelay).ConfigureAwait(false);
        }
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
