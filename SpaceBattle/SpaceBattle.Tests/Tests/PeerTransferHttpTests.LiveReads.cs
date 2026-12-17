using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using System.Text.Json.Nodes;
using System.Net;
using System.Net.Http.Headers;

namespace SpaceBattle.Tests;

public partial class PeerTransferHttpTests
{
    [Fact]
    public async Task Original_address_waits_for_commit_then_forwards_authenticated_reads()
    {
        await using var target = new Host("other", configure: services =>
            services.AddSingleton<IHttpGameProjectionFallback, FuelProjection>());
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = AuthenticationTests.Token("p", "demo");
        await using var source = new Host("demo", () => new PeerHandler(target.Server.CreateHandler(),
            async (request, response) =>
            {
                if (response.StatusCode == HttpStatusCode.Created)
                {
                    waiting.TrySetResult();
                    await release.Task.WaitAsync(Timeout);
                }
                if (request.Method != HttpMethod.Get || request.RequestUri!.AbsolutePath != "/games/demo/state")
                    return response;
                Assert.Equal(token, request.Headers.Authorization?.Parameter);
                Assert.Equal("?after=3", request.RequestUri.Query);
                Assert.False(request.Headers.Contains("Cookie"));
                return response;
            }));
        using var client = source.CreateClient();
        await CreateShip(client, "live", 17);
        var original = Assert.IsAssignableFrom<IManagedGameHost>(source.Runtime.Find("demo"));
        await original.Enqueue(() => Assert.Equal(17, Fuel("live"))).WaitAsync(Timeout);
        var transfer = StartTransfer(client);
        await waiting.Task.WaitAsync(Timeout);
        using var read = new HttpRequestMessage(HttpMethod.Get, "/games/demo/state?after=3");
        read.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        read.Headers.Add("Cookie", "local=only");
        var result = client.SendAsync(read);
        try { Assert.False(result.IsCompleted); }
        finally { release.TrySetResult(); }
        using var moved = await transfer.WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        using var reply = await result.WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        Assert.Equal("17", await reply.Content.ReadAsStringAsync());
        using var loop = new HttpRequestMessage(HttpMethod.Get, "/games/demo/state");
        loop.Headers.Add("X-Game-Transfer-Hops", "8");
        using var rejected = await client.SendAsync(loop);
        Assert.Equal(HttpStatusCode.LoopDetected, rejected.StatusCode);
        using var unauthorized = await client.GetAsync("/games/demo/result");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
    }

    [Fact]
    public async Task Restart_preserves_reads_and_orders_without_recreating_the_source_game()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            await using var target = new Host("other", configure: services =>
                services.AddSingleton<IHttpGameProjectionFallback, FuelProjection>());
            Host Source() => new Host("demo", () => target.Server.CreateHandler(), routesPath: path);
            await using (var source = Source())
            {
                using var first = source.CreateClient();
                await CreateShip(first, "live", 17);
                using var response = await StartTransfer(first);
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }
            await using var restored = Source();
            using var client = restored.CreateClient();
            Assert.DoesNotContain(restored.Runtime.Games, game => game.Id == "demo");
            using var request = new HttpRequestMessage(HttpMethod.Get, "/games/demo/state");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token("p", "demo"));
            using var reply = await client.SendAsync(request);
            Assert.Equal("17", await reply.Content.ReadAsStringAsync());
            await CreateShip(client, "new", 42);
            await Assert.IsAssignableFrom<IManagedGameHost>(target.Runtime.Find("demo"))
                .Enqueue(() => Assert.Equal(42, Fuel("new"))).WaitAsync(Timeout);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Unconfirmed_route_blocks_recreation_and_returns_unavailable()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            await File.WriteAllTextAsync(path, """{"demo":{"Destination":"target","Committed":false}}""");
            await using var source = new Host("demo", () => new HttpClientHandler(), routesPath: path);
            using var client = source.CreateClient();
            Assert.DoesNotContain(source.Runtime.Games, game => game.Id == "demo");
            using var response = await client.GetAsync("/games/demo/state");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        finally { File.Delete(path); }
    }

    private sealed class FuelProjection(IServerApplication server) : IHttpGameProjectionFallback
    {
        public async Task<IResult?> Read(GamePluginService<Func<PlayerIdentity, JsonObject?>> projection,
            PlayerIdentity player, CancellationToken cancellationToken)
        {
            var game = Assert.IsAssignableFrom<IManagedGameHost>(server.Runtime.Find(player.GameId));
            object? fuel = null;
            await game.Execute(() => fuel = Fuel("live")).WaitAsync(cancellationToken);
            return Results.Ok(fuel);
        }
    }
}
