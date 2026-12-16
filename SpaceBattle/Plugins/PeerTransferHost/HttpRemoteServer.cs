using System.Net;
using System.Net.Http.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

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
