using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameRuleAdapterHttpTests
{
    private const string Step = "Plugins.Tests.ShareCharge";
    private const string Order = "ShareCharge";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Registered_Views_Converters_And_Roles_Work_Through_An_Authorized_Fleet_Order()
    {
        var schema = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(schema, """
                {"charge":{"view":"SpaceBattle.Tests.IExternalCharge","property":"Charge","type":"testCharge"}}
                """);
            await using var root = new WebApplicationFactory<HttpFixture>();
            await using var host = root.WithWebHostBuilder(builder => builder.WithTestPackage("test-charge", registration =>
                {
                    const string charge = "Plugins.Tests.Charge";
                    registration.RegisterItemKind(new GamePluginItemKind("Ship", ["Owner", "Received"], false));
                    registration.RegisterGeneratedAdapters([typeof(IExternalCharge)],
                        [new Dependency(typeof(IExternalCharge), nameof(IExternalCharge.Charge), charge)]);
                    registration.RegisterRuleParameter(new GamePluginRule("objects.Ship", value => _ = value.GetProperty("charge").GetInt32()));
                    registration.RegisterDependency(charge, (services, _) =>
                        services.Resolve<System.Text.Json.JsonElement>(GamePluginRule.SettingsKey("objects.Ship")).GetProperty("charge").GetInt32());
                    registration.RegisterCommand(Step, (game, args) => args is [ICommandContext context]
                        ? new ShareChargeCommand(game.Resolve<IExternalCharge>(GeneratedNames.AdapterDependency(typeof(IExternalCharge)), context.GetItem("Source")),
                            game.Resolve<IExternalChargeReceiver>(GeneratedNames.AdapterDependency(typeof(IExternalChargeReceiver)), context.GetItem("Target")))
                        : throw new ArgumentException("A context is required."));
                    registration.RegisterAction(new GamePluginAction(Order, [Step], [Step])
                    {
                        ContextOrder = new FleetContextOrder(Order, "Source", ["Target"])
                    });
                })
                .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                    new Dictionary<string, string?> { ["GameRules:ObjectSchema"] = schema }))
                .ConfigureServices(services => Configure(services)));

            await Play(host, "external-one", 6);
            await Play(host, "external-two", 11);
        }
        finally { File.Delete(schema); }
    }

    [Fact]
    public void Registrations_Reject_Invalid_Views_And_Duplicates()
    {
        Assert.Throws<ArgumentException>(RegisterIoCDependencyGameRuleAdapter.Generate<IExternalChargeReceiver>);
        Assert.Throws<ArgumentException>(() => RegisterIoCDependencyGameRuleAdapter.Explicit<object>(_ => new object()));
        Assert.Throws<ArgumentNullException>(() => RegisterIoCDependencyGameRuleAdapter.Explicit<IExternalChargeReceiver>(null!));
        var registration = RegisterIoCDependencyGameRuleAdapter.Generate<IExternalCharge>();
        Assert.Throws<ArgumentNullException>(() => GameRuleAdapterServices.AddGameRuleAdapter(null!, registration));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddGameRuleAdapter(null!));
        Assert.Throws<ArgumentException>(() => new GameRuleAdapterModule([registration, registration]));
        Assert.Throws<ArgumentNullException>(() => new GameRuleAdapterModule([registration]).Configure(null!));

        var standard = RegisterIoCDependencyGameRuleAdapter.Generate<IRefuelSource>();
        var error = Assert.Throws<InvalidOperationException>(() => TestJwtComposition.Create(new BattleOptions { ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings() }, null,
            () => App.Ioc.Resolve<App.ICommand>("IoC.Register", GeneratedNames.AdapterDependency(typeof(IRefuelSource)),
                (Func<object[], object>)(_ => new object())).Execute(), null, [new GameRuleAdapterModule([standard])]));
        Assert.Contains("already registered", error.Message);
    }

    [Fact]
    public async Task A_Direct_Kind_Registration_Can_Be_Used_In_A_Scope_Without_A_Default()
    {
        await using var fixture = new RuntimeFixture();
        var adapter = Mock.Of<IRefuelSource>();
        var registration = RegisterIoCDependencyGameRuleAdapter.ForKind<IRefuelSource>("Tanker", _ => adapter);
        using (fixture.Scope.Enter()) registration.Execute();
        var key = GeneratedNames.AdapterDependency(typeof(IRefuelSource));
        IGameItem OfKind(string kind) => new GameItem(new Dictionary<string, object> { ["Kind"] = kind });

        Assert.Same(adapter, fixture.Resolve<IRefuelSource>(key, OfKind("Tanker")));
        Assert.Throws<KeyNotFoundException>(() => fixture.Resolve<IRefuelSource>(key, OfKind("Ship")));
    }

    [Fact]
    public async Task Kind_adapter_overrides_the_default_only_for_its_kind_in_a_running_game()
    {
        var standard = Mock.Of<IExternalCharge>();
        var specialized = Mock.Of<IExternalCharge>();
        var module = new GameRuleAdapterModule([
            RegisterIoCDependencyGameRuleAdapter.Explicit<IExternalCharge>(_ => standard),
            RegisterIoCDependencyGameRuleAdapter.ForKind<IExternalCharge>("Tanker", _ => specialized)
        ]);
        var options = new BattleOptions
        {
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
            World = { Games = ["demo"] }
        };
        var application = TestJwtComposition.Create(options, modules: [module]);
        await application.Start();
        try
        {
            await Assert.Single(application.Runtime.Games).Enqueue(() =>
            {
                var key = GeneratedNames.AdapterDependency(typeof(IExternalCharge));
                IExternalCharge Resolve(string kind) => Ioc.Resolve<IExternalCharge>(key,
                    new GameItem(new Dictionary<string, object> { ["Kind"] = kind }));
                Assert.Same(specialized, Resolve("Tanker"));
                Assert.Same(standard, Resolve("Ship"));
            }).WaitAsync(Timeout);
        }
        finally { await application.Stop(); }
    }

    private static void Configure(IServiceCollection services)
    {
        services.AddShared(new GameRuleSchemaView(typeof(IExternalCharge)));
        services.AddGameRuleAdapter(RegisterIoCDependencyGameRuleAdapter.Explicit<IExternalChargeReceiver>(item => new ExternalChargeReceiver(item)));
        services.AddShared<IGameObjectRuleValue>(GameObjectRuleValue<int>.Constant("testCharge", value => value.GetInt32()));
        services.AddShared(new BattleOptions
        {
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
            Authorization =
            {
                AllowedCommands = ["CreateItem", FleetOrderCommand.Name],
                CommandTargets = new() { ["CreateItem"] = "id", [FleetOrderCommand.Name] = "id" },
                Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ => new PlayerAccessOptions
            {
                Commands = ["CreateItem", FleetOrderCommand.Name], Items = ["*"]
            })
            }
        });
    }

    private static async Task Play(WebApplicationFactory<HttpFixture> host, string game, int amount)
    {
        using var first = Player(host, game, "p1");
        using var second = Player(host, game, "p2");
        var rules = $"/games/{game}/rules";
        using var lobby = await first.PostAsJsonAsync(rules + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(rules, new
        {
            plugins = new[] { "test-charge" },
            parameters = new Dictionary<string, object> { ["objects.Ship"] = new { charge = amount } }
        });
        proposal.EnsureSuccessStatusCode();
        foreach (var participant in new[] { first, second })
        {
            using var approved = await participant.PostAsync(rules + "/1/confirm", null);
            approved.EnsureSuccessStatusCode();
        }
        using var result = await first.PostAsync(rules + "/1/start", null);
        result.EnsureSuccessStatusCode();
        await Create(first, game, "source", "p1");
        await Create(first, game, "ally", "p1");
        await Create(second, game, "enemy", "p2");
        await Send(first, game, FleetOrderCommand.Name, new { id = "source", action = Order });
        await Submit(first, game, "enemy");
        await Submit(second, game, "enemy");
        await Submit(first, game, "ally");

        var runtime = host.Services.GetRequiredService<IBattleApplication>().Runtime;
        var instance = Assert.IsAssignableFrom<IManagedGameHost>(runtime.Find(game));
        await instance.Enqueue(() =>
        {
            var store = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
            Assert.Equal(amount, store.Get("ally").GetProperty("Received"));
            Assert.Equal(0, store.Get("enemy").GetProperty("Received"));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<IExternalChargeReceiver>(
                GeneratedNames.AdapterDependency(typeof(IExternalChargeReceiver)), "invalid"));
        }).WaitAsync(Timeout);
    }

    private static HttpClient Player(WebApplicationFactory<HttpFixture> host, string game, string player)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, game));
        return client;
    }

    private static Task Create(HttpClient client, string game, string id, string owner) => Send(client, game, "CreateItem", new
    {
        id, kind = "Ship", properties = new Dictionary<string, object>
        {
            ["Owner"] = new { type = "string", value = owner }, ["Received"] = new { type = "int", value = 0 }
        }
    });

    private static Task Submit(HttpClient client, string game, string target) => Send(client, game, FleetOrderCommand.Name, new
    {
        id = "source", action = Order, roles = new Dictionary<string, string> { ["Target"] = target }
    });

    private static async Task Send(HttpClient client, string gameId, string command, object args)
    {
        using var reply = await client.PostAsJsonAsync("/messages", new { gameId, command, args });
        Assert.Equal(HttpStatusCode.Accepted, reply.StatusCode);
    }

}
