using System.Net;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class CommandPluginTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Repair_Uses_The_Game_Plugin_Scope_And_Keeps_Ownership_After_Restore()
    {
        var snapshot = new MemorySnapshotStore(new());
        await using var source = new Factory();
        using var client = source.CreateClient();
        using var create = await HttpApiTests.Post(client,
            """{"gameId":"demo","command":"CreateItem","args":{"kind":"Ship","id":"s","properties":{"Health":{"type":"int","value":5},"Owner":{"type":"string","value":"owner"}}}}""",
            AuthenticationTests.Token("owner", "demo"));
        Assert.Equal(HttpStatusCode.Accepted, create.StatusCode);
        Assert.Equal(5, await Health(source));

        using var activation = new HttpRequestMessage(HttpMethod.Put, "/games/demo/plugins/repair-v1");
        activation.Headers.Authorization = new("Bearer", Factory.OperatorToken);
        using var activated = await client.SendAsync(activation);
        Assert.Equal(HttpStatusCode.NoContent, activated.StatusCode);
        using var repair = await Repair(client, "owner");
        Assert.Equal(HttpStatusCode.Accepted, repair.StatusCode);
        Assert.Equal(8, await Health(source));
        await source.Runtime.SnapshotAndStop(snapshot).WaitAsync(Timeout);

        await using var target = new Factory("spare");
        using var restored = target.CreateClient();
        await target.Runtime.Restore(snapshot).WaitAsync(Timeout);
        using var denied = await Repair(restored, "other");
        Assert.Equal(HttpStatusCode.Accepted, denied.StatusCode);
        Assert.Equal(8, await Health(target));
        using var allowed = await Repair(restored, "owner");
        Assert.Equal(HttpStatusCode.Accepted, allowed.StatusCode);
        Assert.Equal(11, await Health(target));
    }

    private static Task<HttpResponseMessage> Repair(HttpClient client, string player) => HttpApiTests.Post(client,
        """{"gameId":"demo","command":"Repair","args":{"shipId":"s","amount":3}}""",
        AuthenticationTests.Token(player, "demo"));

    private static async Task<int> Health(Factory factory)
    {
        var host = Assert.IsAssignableFrom<IManagedGameHost>(factory.Runtime.Find("demo"));
        var health = 0;
        await host.Enqueue(() => health = (int)Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage)
            .Get("s").GetProperty("Health")).WaitAsync(Timeout);
        return health;
    }

    private sealed class Factory(string initial = "demo") : WebApplicationFactory<HttpFixture>
    {
        public const string OperatorToken = "local-repair-test-operator";
        public IGameRuntime Runtime => Services.GetRequiredService<IBattleApplication>().Runtime;

        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Server:World:Games:0"] = initial,
                ["Server:Jwt:Secret"] = AuthenticationTests.Secret,
                ["Server:Snapshots:SnapshotOnStop"] = "false",
                ["Server:Snapshots:RestoreOnStart"] = "false",
                ["Server:World:ItemKinds:Ship:0"] = "Health",
                ["Server:World:ItemKinds:Ship:1"] = "Owner",
                ["Server:Authorization:AllowedCommands:2"] = "Repair",
                ["Server:Authorization:CommandTargets:Repair"] = "shipId",
                ["Server:Authorization:Players:owner:Commands:0"] = "CreateItem",
                ["Server:Authorization:Players:owner:Commands:1"] = "Repair",
                ["Server:Authorization:Players:owner:Items:0"] = "s",
                ["Server:Authorization:Players:other:Commands:0"] = "Repair",
                ["Server:Authorization:Players:other:Items:0"] = "s",
                ["Server:GamePlugins:Packages:repair-v1"] = "TestPlugins/RepairPlugin.dll",
                ["Server:GamePlugins:AdminToken"] = OperatorToken
            }));
    }
}
