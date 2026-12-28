using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    private const string GameId = "battle-demo";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task A_Shot_Continues_After_Restore_And_The_Last_Hit_Ends_The_Battle()
    {
        await using var host = new Factory();
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        using var anonymous = host.CreateClient();
        using var wrongGame = Player(host, "p1", "other");
        using var unauthorized = await anonymous.GetAsync($"/games/{GameId}/result");
        using var forbidden = await wrongGame.GetAsync($"/games/{GameId}/result");
        using var missing = await first.GetAsync($"/games/{GameId}/result");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        await Start(first, second);
        var game = Game(host);
        Assert.Equal(new BattleProgress(false, false, null), await Result(first));
        await Ship(first, "s1", "p1", 0);
        await Ship(first, "ally", "p1", 1);
        await Ship(second, "s2", "p2", 1_000_000_000, health: 1);
        await game.Enqueue(() => { }).WaitAsync(Timeout);
        await Shoot(first);
        await Eventually(async () =>
        {
            var hasMoved = false;
            await game.Enqueue(() =>
            {
                var projectile = Items().GetSnapshot().SingleOrDefault(IsProjectile);
                hasMoved = projectile is not null && ((Vector)projectile.GetProperty("Position")).Coordinates[0] > 0;
                Assert.Equal(false, Items().Get("ally").GetProperty("Destroyed"));
            }).WaitAsync(Timeout);
            return hasMoved;
        });
        Assert.Equal(new BattleProgress(true, false, null), await Result(first));

        var store = new MemorySnapshotStore(new());
        await host.Application.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        await using var destination = new Factory();
        using var winner = Player(destination, "p1");
        await destination.Application.Runtime.Restore(store).WaitAsync(Timeout);
        var restored = Game(destination);
        await restored.Enqueue(() =>
        {
            var projectile = Assert.Single(Items().GetSnapshot(), IsProjectile);
            Assert.Equal("p1", projectile.GetProperty("Owner"));
            var position = (Vector)projectile.GetProperty("Position");
            Items().Get("s2").SetProperty("Position", position + new Vector(6, 0));
        }).WaitAsync(Timeout);
        await Eventually(async () => await Result(winner) == new BattleProgress(true, true, "p1"));

        await Shoot(winner);
        await restored.Enqueue(() =>
        {
            Assert.Equal(1, Items().Get("s1").GetProperty("Ammo"));
            Assert.Equal(0, Items().Get("s2").GetProperty("Health"));
            Assert.Equal(true, Items().Get("s2").GetProperty("Destroyed"));
            Assert.Equal(3, Items().GetSnapshot().Count);
        }).WaitAsync(Timeout);

        var finished = new MemorySnapshotStore(new());
        await destination.Application.Runtime.SnapshotAndStop(finished).WaitAsync(Timeout);
        await using var finalHost = new Factory();
        using var spectator = Player(finalHost, "p2");
        await finalHost.Application.Runtime.Restore(finished).WaitAsync(Timeout);
        Assert.Equal(new BattleProgress(true, true, "p1"), await Result(spectator));
        await Game(finalHost).Enqueue(() => Assert.Empty(Game(finalHost).Game.Pending)).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Restore_Checks_A_Path_That_Was_Not_Yet_Consumed_By_The_Tick()
    {
        await using var host = new Factory();
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        var game = Game(host);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 5);
        await Eventually(async () => (await Result(first))?.HasStarted == true);
        await game.Enqueue(() =>
        {
            var items = Items();
            var factory = Ioc.Resolve<IProjectileFactory>(ShootingDependencies.Factory, items.Get("s1"));
            var projectile = factory.Create(new Vector(10, 0), new Angle(0), 3, 1);
            items.Add((string)projectile.GetProperty("Id"), projectile);
            Ioc.Resolve<global::Platform.Runtime.ICommand>(MovementDependencies.RecordPath, projectile,
                new MovementSegment(new Vector(0, 0), new Vector(10, 0))).Execute();
            game.Game.Paused = true;
        }).WaitAsync(Timeout);

        var store = new MemorySnapshotStore(new());
        await host.Application.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        await using var destination = new Factory();
        using var winner = Player(destination, "p1");
        await destination.Application.Runtime.Restore(store).WaitAsync(Timeout);
        await Eventually(async () =>
        {
            var hit = false;
            await Game(destination).Enqueue(() => hit = (int)Items().Get("s2").GetProperty("Health") == 9).WaitAsync(Timeout);
            return hit;
        });
        await Game(destination).Enqueue(() =>
        {
            Assert.DoesNotContain(Items().GetSnapshot(), IsProjectile);
            Assert.Equal(9, Items().Get("s2").GetProperty("Health"));
            Assert.False((bool)Items().Get("s2").GetProperty("Destroyed"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Two_Fleet_Moves_Record_The_Actual_Path_Even_When_The_Ship_Returns_To_Its_Start()
    {
        await using var host = MultiStepMovementHost();
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 100);
        await Ship(second, "s2", "p2", 5);
        await Game(host).Enqueue(() =>
        {
            var shooter = Items().Get("s1");
            var target = Items().Get("s2");
            Tick();
            target.SetProperty("Position", new Vector(5, -5));
            target.SetProperty("Direction", new Angle(2));
            target.SetProperty("Speed", 10);
            var projectile = AddProjectile(shooter, new Vector(10, 0));
            Ioc.Resolve<global::Platform.Runtime.ICommand>(MovementDependencies.RecordPath, projectile,
                new MovementSegment(new Vector(0, 0), new Vector(10, 0))).Execute();

            Order("p2", "s2", "Movement");
            Order("p2", "s2", "Rotation");
            Order("p2", "s2", "Movement");
            Assert.Equal(new Vector(5, -5), target.GetProperty("Position"));

            Tick();
            Assert.Equal(9, target.GetProperty("Health"));
            Assert.DoesNotContain(Items().GetSnapshot(), IsProjectile);
        }).WaitAsync(Timeout);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Continuous_Movement_Restores_Before_Processing_Queued_Fleet_Orders(bool queuedStop)
    {
        await using var source = new Factory();
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 100);
        var game = Game(source);
        await Send(first, FleetOrderCommand.Name, new { id = "s1", action = "StartMovement" });
        await game.Enqueue(() =>
        {
            game.Game.Paused = true;
            var ship = Items().Get("s1");
            ship.SetProperty("Direction", new Angle(2));
            ship.SetProperty("Fuel", int.MaxValue);
            var previous = (Vector)ship.GetProperty("Position");
            Order("p1", "s1", "Movement");
            Tick();
            Assert.Equal(previous + new Vector(0, 3), ship.GetProperty("Position"));
            Assert.Equal(int.MaxValue - 1, ship.GetProperty("Fuel"));
            if (queuedStop)
                game.Game.Post(new InterpretMessageCommand(new IoCMessageInterpreter(), FleetOrder("p1", "s1", "StopMovement")));
        }).WaitAsync(Timeout);

        var snapshots = new MemorySnapshotStore(new());
        await source.Application.Runtime.SnapshotAndStop(snapshots).WaitAsync(Timeout);
        await using var destination = new Factory();
        using var player = Player(destination, "p1");
        await destination.Application.Runtime.Restore(snapshots).WaitAsync(Timeout);
        var restored = Game(destination);
        await restored.Enqueue(() =>
        {
            var ship = Items().Get("s1");
            var previous = (Vector)ship.GetProperty("Position");
            Tick();
            Assert.Equal(previous + new Vector(0, queuedStop ? 0 : 3), ship.GetProperty("Position"));
        }).WaitAsync(Timeout);

        await Send(player, FleetOrderCommand.Name, new { id = "s1", action = "StopMovement" });
        await restored.Enqueue(() =>
        {
            var ship = Items().Get("s1");
            var position = ship.GetProperty("Position");
            Tick();
            Assert.Equal(position, ship.GetProperty("Position"));

            ship.SetProperty("Fuel", 0);
            Order("p1", "s1", "StartMovement");
            Tick();
            ship.SetProperty("Fuel", 2);
            Tick();
            Assert.Equal(position, ship.GetProperty("Position"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Projectile_Uses_Agreed_Speed_And_Expires_After_Its_Last_Tick()
    {
        await using var host = new Factory(projectileMaxTicks: 2);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second, new
        {
            parameters = new Dictionary<string, object> { ["Shooting.Projectile"] = new { speed = 7, damage = 1 } }
        });
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 100);
        await Game(host).Enqueue(() =>
        {
            Order("p1", "s1", "Shooting");
            var projectile = Assert.Single(Items().GetSnapshot(), IsProjectile);
            Tick();
            Assert.Equal(new Vector(7, 0), projectile.GetProperty("Position"));
            Tick();
            Assert.Equal(new Vector(14, 0), projectile.GetProperty("Position"));
            Assert.DoesNotContain(Items().GetSnapshot(), IsProjectile);
        }).WaitAsync(Timeout);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public async Task Movement_Uses_The_Position_Stored_By_The_Selected_Item_Factory(bool clamped, int expectedX)
    {
        var factory = new Mock<IGameItemFactory>();
        factory.Setup(value => value.Create(It.IsAny<IEnumerable<KeyValuePair<string, object>>>()))
            .Returns((IEnumerable<KeyValuePair<string, object>> properties) =>
                new ClampedPositionItem(new GameItemFactory().Create(properties)));
        await using var host = new Factory(itemFactory: clamped ? factory.Object : null);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 100);
        await Game(host).Enqueue(() => Assert.Equal(2, Items().GetSnapshot().Count)).WaitAsync(Timeout);

        await Send(first, FleetOrderCommand.Name, new { id = "s1", action = "Movement" });
        await Game(host).Enqueue(() =>
        {
            var ship = Items().Get("s1");
            Assert.Equal(clamped, ship is ClampedPositionItem);
            Assert.Equal(new Vector(expectedX, 0), ship.GetProperty("Position"));
            Assert.Equal(int.MaxValue - 1, ship.GetProperty("Fuel"));
        }).WaitAsync(Timeout);
    }

    private static void Tick() => Ioc.Resolve<global::Platform.Runtime.ICommand>(GameTickDependencies.Step).Execute();

    private static void Order(string player, string itemId, string action) =>
        Ioc.Resolve<global::Platform.Runtime.ICommand>(MessageDependencies.CommandKey(FleetOrderCommand.Name),
            FleetOrder(player, itemId, action)).Execute();

    private static AuthenticatedMessage FleetOrder(string player, string itemId, string action)
    {
        var args = JsonSerializer.SerializeToElement(new { id = itemId, action });
        return new AuthenticatedMessage(new Message(GameId, FleetOrderCommand.Name, args), player);
    }

    private static IGameItem AddProjectile(IGameItem shooter, Vector position)
    {
        var factory = Ioc.Resolve<IProjectileFactory>(ShootingDependencies.Factory, shooter);
        var projectile = factory.Create(position, new Angle(0), 3, 1);
        Items().Add((string)projectile.GetProperty("Id"), projectile);
        return projectile;
    }

    private static async Task Start(HttpClient first, HttpClient second, object? rules = null)
    {
        var path = $"/games/{GameId}/rules";
        using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(path, CurrentBattleTestConfiguration.Rules(rules));
        proposal.EnsureSuccessStatusCode();
        using var confirm1 = await first.PostAsync(path + "/1/confirm", null);
        using var confirm2 = await second.PostAsync(path + "/1/confirm", null);
        confirm1.EnsureSuccessStatusCode();
        confirm2.EnsureSuccessStatusCode();
        using var start = await first.PostAsync(path + "/1/start", null);
        Assert.True(start.IsSuccessStatusCode, await start.Content.ReadAsStringAsync());
    }

    private static async Task Ship(HttpClient client, string id, string owner, int x, int health = 10) =>
        await Send(client, "CreateItem", new
        {
            id,
            kind = "Ship",
            properties = new Dictionary<string, object>
            {
                ["Owner"] = new { type = "string", value = owner },
                ["Position"] = new { type = "vector", value = new[] { x, 0 } },
                ["Direction"] = new { type = "angle", value = 0 },
                ["AngularVelocity"] = new { type = "angle", value = 4 },
                ["Speed"] = new { type = "int", value = 3 },
                ["Fuel"] = new { type = "int", value = int.MaxValue },
                ["FuelConsumption"] = new { type = "int", value = 1 },
                ["Destroyed"] = new { type = "bool", value = false },
                ["Health"] = new { type = "int", value = health },
                ["Ammo"] = new { type = "int", value = 2 },
                ["ProjectileSpeed"] = new { type = "int", value = 3 },
                ["ProjectileDamage"] = new { type = "int", value = 1 }
            }
        });

    private static Task Shoot(HttpClient client) => Send(client, FleetOrderCommand.Name, new { id = "s1", action = "Shooting" });

    private static async Task Send(HttpClient client, string command, object args)
    {
        using var response = await client.PostAsJsonAsync("/messages", new { gameId = GameId, command, args });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private static bool IsProjectile(IGameItem item) => Equals(item.GetProperty("Kind"), "Projectile");

    private static async Task Eventually(Func<Task<bool>> completed)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!await completed())
            await Task.Delay(10, timeout.Token);
    }

    private static Task<BattleProgress?> Result(HttpClient client) => client.GetFromJsonAsync<BattleProgress>($"/games/{GameId}/result");

    private static IManagedGameHost Game(Factory host) =>
        Assert.IsAssignableFrom<IManagedGameHost>(host.Application.Runtime.Find(GameId));
    private static IGameItemStorage Items() => Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);

    private static HttpClient Player(WebApplicationFactory<HttpFixture> host, string player, string game = GameId)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, game));
        return client;
    }

    private sealed class ClampedPositionItem(IGameItem inner) : IGameItem
    {
        public object GetProperty(string name) => inner.GetProperty(name);

        public void SetProperty(string name, object value)
        {
            if (name == nameof(IMoving.Position) && value is Vector position)
                value = new Vector(Math.Min(2, position.Coordinates[0]), position.Coordinates[1]);
            inner.SetProperty(name, value);
        }
    }

    private sealed class ItemFactoryExtension(IGameItemFactory itemFactory) : IServerExtension
    {
        public void Configure(ServerExtensionRegistration registration) => registration.UseGameItemFactory(itemFactory);
    }

    private sealed class Factory(int projectileMaxTicks = 100_000, IGameItemFactory? itemFactory = null,
        string? pathPlugin = null) : WebApplicationFactory<HttpFixture>
    {
        public IBattleApplication Application => Services.GetRequiredService<IBattleApplication>();

        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.WithLongRunningBattle()
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Server:GamePlugins:Packages:single-step-v1"] = pathPlugin ?? "SingleStepPathsPlugin.dll",
                ["Server:GamePlugins:Settings:shooting-v1"] = JsonSerializer.Serialize(new { maxTicks = projectileMaxTicks })
            })).ConfigureServices(services =>
        {
            if (itemFactory is not null)
                services.AddShared<IServerExtension>(new ItemFactoryExtension(itemFactory));
            services.AddShared(new ServerOptions
            {
                ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
                Authorization =
                {
                    AllowedCommands = ["CreateItem", FleetOrderCommand.Name],
                    CommandTargets = new() { ["CreateItem"] = "id", [FleetOrderCommand.Name] = "id" },
                    Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
                    new PlayerAccessOptions { Commands = ["CreateItem", FleetOrderCommand.Name], Items = ["*"] })
                }
            });
        });
    }
}
