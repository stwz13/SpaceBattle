using System.Net;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class PeerTransferHttpTests
{
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Forbidden, HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Conflict, HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError, HttpStatusCode.BadGateway)]
    public async Task Peer_Preparation_Failures_Map_To_Player_Responses_And_Resume_The_Game(
        HttpStatusCode peerStatus, HttpStatusCode playerStatus)
    {
        await using var target = new Host("other");
        await using var source = new Host("demo", () => new PeerHandler(target.Server.CreateHandler(),
            (_, response) => Task.FromResult(response), request => request.Method == HttpMethod.Put ? peerStatus : null));
        using var client = source.CreateClient();

        using var response = await StartTransfer(client).WaitAsync(Timeout);

        Assert.Equal(playerStatus, response.StatusCode);
        Assert.Equal(RunningHostPhase.Instance, Assert.IsAssignableFrom<IManagedGameHost>(source.Runtime.Find("demo")).State);
        Assert.DoesNotContain(target.Runtime.Games, game => game.Id == "demo");
    }
}
