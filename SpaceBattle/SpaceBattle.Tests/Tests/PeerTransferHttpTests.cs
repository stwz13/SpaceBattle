using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class PeerTransferHttpTests
{
    private const string SharedKey = "peer-transfer-test-key-00000000000000";
    private const string Transfer = "/games/demo/transfer";
    private const string Internal = "/internal/game-transfers";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Local_And_Http_Remotes_Respect_The_Same_Arrival_Contract(bool useHttp)
    {
        await using var target = new Host("other");
        await using var source = new Host("demo", () => target.Server.CreateHandler());
        using var targetClient = target.CreateClient();
        var snapshot = await Snapshot(source);
        IRemoteServer remote = useHttp
            ? source.Services.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>()["target"]
            : target.Runtime;

        var aborted = await remote.Receive(snapshot).WaitAsync(Timeout);
        Assert.False(aborted.IsCommitted);
        Assert.DoesNotContain(target.Runtime.Games, game => game.Id == "demo");
        aborted.Abort();
        aborted.Abort();
        Assert.False(aborted.IsCommitted);
        Assert.Throws<InvalidOperationException>(() => aborted.Commit([]));
        Assert.DoesNotContain(target.Runtime.Games, game => game.Id == "demo");

        var arrival = await remote.Receive(snapshot).WaitAsync(Timeout);
        Assert.False(arrival.IsCommitted);
        Assert.DoesNotContain(target.Runtime.Games, game => game.Id == "demo");
        arrival.Commit([]);
        arrival.Commit([new Message("some-other-game", "Ignored", default)]);
        arrival.Abort();
        Assert.True(arrival.IsCommitted);
        Assert.Equal(RunningHostPhase.Instance, Assert.IsAssignableFrom<IManagedGameHost>(target.Runtime.Find("demo")).State);
        Assert.Throws<KeyNotFoundException>(() => remote.Send(new Message("missing", "NoArguments", default)));
        Assert.Throws<KeyNotFoundException>(() => remote.Send(new Message("missing", "NullArgument", JsonSerializer.SerializeToElement<object?>(null))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Two_Hosts_Preserve_Snapshot_Buffer_And_Player_When_Transferring_Over_Http(bool loseCommitResponse)
    {
        await using var target = new Host("other");
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dropped = 0;
        await using var source = new Host("demo", () => new PeerHandler(target.Server.CreateHandler(), async (request, response) =>
        {
            if (response.StatusCode == HttpStatusCode.Created)
            {
                waiting.SetResult();
                await release.Task.WaitAsync(Timeout);
            }
            if (loseCommitResponse && request.RequestUri!.AbsolutePath.EndsWith("/commit", StringComparison.Ordinal)
                && Interlocked.Increment(ref dropped) == 1)
            {
                response.Dispose();
                throw new HttpRequestException("The response was lost after commit.");
            }
            return response;
        }));
        using var client = source.CreateClient();
        var original = (IManagedGameHost)source.Runtime.Find("demo");
        await CreateShip(client, "before", 17);
        await original.Enqueue(() => Assert.Equal(17, Fuel("before"))).WaitAsync(Timeout);

        var transfer = StartTransfer(client);
        try
        {
            await waiting.Task.WaitAsync(Timeout);
            Assert.Equal(MovingHostPhase.Instance, original.State);
            Assert.DoesNotContain(target.Runtime.Games, game => game.Id == "demo");
            await CreateShip(client, "buffered", 23);
        }
        finally { release.TrySetResult(); }

        using var moved = await transfer.WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        if (loseCommitResponse) Assert.Equal(2, dropped);
        Assert.Equal(MovedHostPhase.Instance, original.State);
        var restored = (IManagedGameHost)target.Runtime.Find("demo");
        Assert.Equal(RunningHostPhase.Instance, restored.State);
        await CreateShip(client, "forwarded", 31);
        await restored.Enqueue(() =>
        {
            Assert.Equal(17, Fuel("before"));
            Assert.Equal(23, Fuel("buffered"));
            Assert.Equal(31, Fuel("forwarded"));
        }).WaitAsync(Timeout);
    }

    [Theory]
    [InlineData("wrong-key", HttpStatusCode.Forbidden)]
    [InlineData("target-busy", HttpStatusCode.ServiceUnavailable)]
    [InlineData("transport-failure", HttpStatusCode.BadGateway)]
    [InlineData("prepare-lost", HttpStatusCode.BadGateway)]
    [InlineData("commit-refused", HttpStatusCode.BadGateway)]
    public async Task Source_Resumes_When_Destination_Has_Not_Committed(string failure, HttpStatusCode expected)
    {
        await using var target = new Host("other", key: failure == "wrong-key" ? SharedKey + "invalid" : SharedKey);
        var failures = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var source = new Host("demo", () => new PeerHandler(target.Server.CreateHandler(), (request, response) =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/abort", StringComparison.Ordinal)) failures.TrySetResult();
            if (response.StatusCode == HttpStatusCode.Created && failure is "transport-failure" or "prepare-lost")
            {
                response.Dispose();
                throw new HttpRequestException("The prepare response did not reach the source.");
            }
            return Task.FromResult(response);
        }, request =>
        {
            if (failure == "commit-refused" && request.RequestUri!.AbsolutePath.EndsWith("/commit", StringComparison.Ordinal))
                return HttpStatusCode.RequestEntityTooLarge;
            if (failure == "target-busy" && !request.RequestUri!.AbsolutePath.EndsWith("/abort", StringComparison.Ordinal))
                return HttpStatusCode.ServiceUnavailable;
            if (failure == "transport-failure") throw new HttpRequestException("The target is unavailable.");
            return null;
        }));
        using var client = source.CreateClient();
        using var rejected = await StartTransfer(client).WaitAsync(Timeout);
        Assert.Equal(expected, rejected.StatusCode);
        if (failure is "prepare-lost" or "commit-refused") Assert.True(failures.Task.IsCompletedSuccessfully);
        Assert.DoesNotContain(target.Runtime.Games, game => game.Id == "demo");
        var original = (IManagedGameHost)source.Runtime.Find("demo");
        Assert.Equal(RunningHostPhase.Instance, original.State);
        await CreateShip(client, "resumed", 29);
        await original.Enqueue(() => Assert.Equal(29, Fuel("resumed"))).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Prepared_Party_Is_Invisible_And_After_Expiry_Cannot_Be_Committed()
    {
        var clock = new ManualClock();
        await using var target = new Host("other", clock: clock);
        await using var source = new Host("demo");
        using var client = PeerClient(target);
        var snapshot = await Snapshot(source);
        var first = $"{Internal}/{Guid.NewGuid():D}";
        using var prepared = await client.PutAsJsonAsync(first, new { snapshot });
        Assert.Equal(HttpStatusCode.Created, prepared.StatusCode);
        Assert.DoesNotContain(target.Runtime.Games, game => game.Id == "demo");

        using var forget = await client.DeleteAsync(first);
        Assert.Equal(HttpStatusCode.NoContent, forget.StatusCode);
        using var wrongGame = await client.PutAsJsonAsync(first + "/commit", new[]
        {
            new { gameId = "other", command = "CreateItem", args = new { } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, wrongGame.StatusCode);

        clock.Advance(TimeSpan.FromMinutes(2));
        using var expired = await client.PutAsJsonAsync(first + "/commit", Array.Empty<object>());
        Assert.Equal(HttpStatusCode.Gone, expired.StatusCode);
        using var second = await client.PutAsJsonAsync($"{Internal}/{Guid.NewGuid():D}", new { snapshot });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong-key")]
    public async Task Internal_Routes_Require_A_Separate_Peer_Key(string? key)
    {
        await using var host = new Host("demo");
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        if (key is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var denied = await client.PutAsJsonAsync($"{Internal}/{Guid.NewGuid():D}", new { snapshot = "invalid" });
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"snapshot\":\"{}\"}")]
    [InlineData("{\"snapshot\":\"bad json\"}")]
    public async Task Invalid_Snapshot_Cannot_Reserve_The_Target(string body)
    {
        await using var target = new Host("other");
        await using var source = new Host("demo");
        using var client = PeerClient(target);
        var route = $"{Internal}/{Guid.NewGuid():D}";
        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        using var badRequest = await client.PutAsync(route, content);
        Assert.Equal(HttpStatusCode.BadRequest, badRequest.StatusCode);
        var snapshot = await Snapshot(source);
        using var accepted = await client.PutAsJsonAsync(route, new { snapshot });
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
    }

    [Fact]
    public async Task Invalid_Forwarded_Message_Is_Rejected_Before_Game_Dispatch()
    {
        await using var target = new Host("demo");
        using var client = PeerClient(target);
        using var response = await client.PostAsJsonAsync(Internal + "/messages", new
        {
            gameId = "demo", command = "CreateItem", args = new { }, playerId = " ",
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var missing = await client.PostAsJsonAsync(Internal + "/messages", new
        {
            gameId = "missing", command = "CreateItem", args = new { },
        });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private static Task<HttpResponseMessage> StartTransfer(HttpClient client) => HttpApiTests.Post(client,
        """{"destination":"target"}""", AuthenticationTests.Token("p", "demo", transfer: true), Transfer);

    private static HttpClient PeerClient(Host host)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", SharedKey);
        return client;
    }

    private static async Task<string> Snapshot(Host source)
    {
        using var client = source.CreateClient();
        var game = (IManagedGameHost)source.Runtime.Find("demo");
        var snapshot = await game.PauseAndSnapshot().WaitAsync(Timeout);
        await game.Resume().WaitAsync(Timeout);
        return snapshot;
    }

    private static async Task CreateShip(HttpClient client, string id, int fuel)
    {
        var payload = JsonSerializer.Serialize(new
        {
            gameId = "demo", command = "CreateItem", args = new
            {
                kind = "Ship", id, properties = new
                {
                    Fuel = new { type = "int", value = fuel }, Owner = new { type = "string", value = "p" },
                },
            },
        });
        using var accepted = await HttpApiTests.Post(client, payload, AuthenticationTests.Token("p", "demo"));
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
    }

    private static object Fuel(string id) => Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Storage.Get(id).GetProperty("Fuel");

    private sealed class Host(string game, Func<HttpMessageHandler>? handler = null, string key = SharedKey, TimeProvider? clock = null,
        Action<IServiceCollection>? configure = null, string? routesPath = null)
        : WebApplicationFactory<HttpFixture>
    {
        public IGameRuntime Runtime => Services.GetRequiredService<IBattleApplication>().Runtime;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            var settings = new Dictionary<string, string?>
            {
                ["Server:Jwt:Secret"] = AuthenticationTests.Secret,
                ["Server:World:Games:0"] = game,
                ["Server:Authorization:Players:p:Commands:0"] = "CreateItem",
                ["Server:Authorization:Players:p:Items:0"] = "*",
                ["Server:Snapshots:SnapshotOnStop"] = "false",
                ["Server:Snapshots:RestoreOnStart"] = "false",
                ["Server:World:ItemKinds:Ship:0"] = "Owner",
                ["Server:World:ItemKinds:Ship:1"] = "Fuel",
                ["ServerTransfer:SharedKey"] = key,
                ["ServerTransfer:RequestTimeout"] = "00:00:03",
                ["ServerTransfer:RetryDelay"] = "00:00:00.020",
            };
            settings["ServerTransfer:RoutesPath"] = routesPath ?? Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            if (handler is not null) settings["ServerTransfer:Peers:target"] = "https://target";
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings));
            builder.ConfigureServices(services =>
            {
                if (handler is not null) services.AddHttpClient("PeerTransfer").ConfigurePrimaryHttpMessageHandler(handler);
                if (clock is not null) services.AddShared(clock);
                configure?.Invoke(services);
            });
        }
    }

    private sealed class PeerHandler(HttpMessageHandler inner, Func<HttpRequestMessage, HttpResponseMessage, Task<HttpResponseMessage>> after,
        Func<HttpRequestMessage, HttpStatusCode?>? before = null) : DelegatingHandler(inner)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (before?.Invoke(request) is { } status) return new HttpResponseMessage(status);
            return await after(request, await base.SendAsync(request, cancellationToken));
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        private long _seconds;
        public void Advance(TimeSpan time) => Interlocked.Add(ref _seconds, (long)time.TotalSeconds);
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddSeconds(Interlocked.Read(ref _seconds));
    }
}
