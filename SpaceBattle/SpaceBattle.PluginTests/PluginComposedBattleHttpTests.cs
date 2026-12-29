using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

public sealed class PluginComposedBattleHttpTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private static readonly Dictionary<string, string> Packages = new()
    {
        ["battle"] = "BattleRulesPlugin", ["presentation"] = "BattlePresentationPlugin", ["movement"] = "MovementPlugin", ["single"] = "SingleStepPathsPlugin",
        ["multi"] = "MultiStepMovementPlugin", ["rotation"] = "RotationPlugin", ["shooting"] = "ShootingPlugin",
        ["refuel"] = "RefuelPlugin", ["collisions"] = "CollisionPlugin", ["damage"] = "DamagePlugin",
        ["meteors"] = "MeteorsPlugin", ["limits"] = "BattleLimitsPlugin", ["fleet"] = "StartingFleetPlugin"
    };

    [Fact]
    public void The_Host_And_Runtime_Have_No_Assembly_Reference_To_A_Mechanic()
    {
        var assemblies = new[] { typeof(HttpApplication).Assembly, typeof(IGamePlugin).Assembly };
        var mechanics = Packages.Values.Append("LegacyBattleHost").Append("BattleContracts").Append("BattlePresentationHost").ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(assemblies.SelectMany(assembly => assembly.GetReferencedAssemblies()),
            reference => mechanics.Contains(reference.Name!));
        Assert.Null(typeof(IGamePlugin).Assembly.GetType("SpaceBattle.Lib.IProjectileFactory"));
        Assert.Null(typeof(IGamePlugin).Assembly.GetType("SpaceBattle.Lib.IProjectileLifecycle"));
        Assert.Null(typeof(BattleOptions).GetProperty("ProjectileMaxTicks"));
        Assert.Null(typeof(IGamePlugin).Assembly.GetType("SpaceBattle.Lib.ICommandPlugin"));
        Assert.Null(typeof(IGamePluginRegistration).GetMethod("SetTickPhases"));
    }

    [Fact]
    public async Task Selected_Dlls_Run_In_Their_Own_Game_And_Restore_With_The_Same_Implementation()
    {
        await using var host = new Factory();
        using var single = host.Player("single", "p1");
        using var multi = host.Player("multi", "p1");
        using var singleOpponent = host.Player("single", "p2");
        using var multiOpponent = host.Player("multi", "p2");
        await Start(single, singleOpponent, "single", "single");
        await Start(multi, multiOpponent, "multi", "multi");

        var bare = host.App.Runtime.Games.Single(game => game.Id == "unconfigured");
        await bare.Enqueue(() =>
        {
            Assert.Null((ScopeExecution.TryResolve<Func<BattleProgress?>>(BattleServices.CurrentProgress.Key, out var read) ? read() : null));
            Assert.ThrowsAny<Exception>(() => App.Ioc.Resolve<global::Platform.Runtime.ICommand>(MovementDependencies.Move, new GameItem(new Dictionary<string, object>())));
        }).WaitAsync(Timeout);
        var first = host.App.Runtime.Games.Single(game => game.Id == "single");
        var second = host.App.Runtime.Games.Single(game => game.Id == "multi");
        await first.Enqueue(() => MoveTwice(acceptsTwo: false)).WaitAsync(Timeout);
        await second.Enqueue(() => MoveTwice(acceptsTwo: true)).WaitAsync(Timeout);

        var store = new MemorySnapshotStore(new());
        var saved = await host.App.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        Assert.NotNull(JsonNode.Parse(saved["single"])!["extensions"]!["pluginState"]!["movementSegments"]);
        Assert.NotNull(JsonNode.Parse(saved["multi"])!["extensions"]!["pluginState"]!["multiStepMovement"]);
        Assert.Null(JsonNode.Parse(saved["single"])!["extensions"]!["actionRules"]!["movementSegments"]);

        await using var replacement = new Factory("restore-host");
        using var client = replacement.CreateClient();
        await replacement.App.Runtime.Restore(store).WaitAsync(Timeout);
        var restored = replacement.App.Runtime.Games.Single(game => game.Id == "multi");
        await restored.Enqueue(() =>
        {
            var ship = Items().Get("ship");
            Assert.Equal(new Vector(2, 0), ship.GetProperty("Position"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task The_Selected_Combat_Dlls_Carry_Out_Orders_And_Determine_The_Winner()
    {
        await using var host = new Factory();
        using var player = host.Player("combat", "p1");
        using var opponent = host.Player("combat", "p2");
        await Start(player, opponent, "combat", "single");
        var game = host.App.Runtime.Games.Single(game => game.Id == "combat");
        await game.Enqueue(() =>
        {
            var creator = App.Ioc.Resolve<IItemCreator>(ItemDependencies.Creator);
            var first = creator.Create("Ship", "attacker", Ship("p1", 0));
            var target = creator.Create("Ship", "target", Ship("p2", 2));
            creator.Create("Tanker", "tanker", new Dictionary<string, object>
            {
                ["Owner"] = "p1", ["FuelReserve"] = 20, ["RefuelAmount"] = 3
            });
            var refuel = new AuthenticatedMessage(new Message("combat", FleetOrderCommand.Name, JsonSerializer.SerializeToElement(new
            {
                id = "tanker", action = "Refuel", roles = new { Target = "attacker" }
            })), "p1");
            App.Ioc.Resolve<global::Platform.Runtime.ICommand>(MessageDependencies.CommandKey(FleetOrderCommand.Name), refuel).Execute();
            Assert.Equal(53, first.GetProperty("Fuel"));

            var orders = App.Ioc.Resolve<IAuthorizedActionFactory>(AuthorizationDependencies.Factory);
            orders.Create("p2", "Rotation", target).Execute();
            Assert.Equal(new Angle(1), target.GetProperty("Direction"));
            orders.Create("p1", "Shooting", first).Execute();
            Assert.Equal(0, first.GetProperty("Ammo"));
            game.Game.Paused = true;
        }).WaitAsync(Timeout);
        var playerIdentity = new PlayerIdentity("p1", "combat", CanTransfer: false);
        var programTurns = host.Services.GetRequiredService<IProgramTurnReader>();
        var turn = await programTurns.ReadTurn(playerIdentity, CancellationToken.None).WaitAsync(Timeout);
        var ships = turn.Data["ships"].EnumerateArray().ToArray();
        Assert.Contains(ships, ship => ship.GetProperty("id").GetString() == "attacker");
        Assert.DoesNotContain(ships, ship => ship.GetProperty("id").GetString() == "target");
        await game.Execute(() =>
        {
            App.Ioc.Resolve<global::Platform.Runtime.ICommand>(GameTickDependencies.Step).Execute();
            Assert.Equal(true, Items().Get("target").GetProperty("Destroyed"));
            Assert.Equal("p1", App.Ioc.Resolve<Func<BattleOutcome?>>(BattleMechanicDependencies.Outcome.Key)()?.Winner);
        }).WaitAsync(Timeout);
        await Assert.ThrowsAsync<InvalidOperationException>(() => programTurns.ReadTurn(playerIdentity, CancellationToken.None));
        var state = await player.GetFromJsonAsync<JsonElement>("/games/combat/state");
        Assert.Equal("p1", state.GetProperty("progress").GetProperty("winner").GetString());
        var result = await player.GetFromJsonAsync<JsonElement>("/games/combat/result");
        Assert.Equal("p1", result.GetProperty("winner").GetString());
    }

    [Fact]
    public async Task A_Ship_Mask_Extends_The_Two_Grid_Search_And_The_Shot_Hits_The_Edge()
    {
        var catalog = Path.Combine(AppContext.BaseDirectory, "extended-collision-trees.json");
        await using var host = new Factory(collisionCatalog: catalog);
        using var player = host.Player("wide", "p1");
        using var opponent = host.Player("wide", "p2");
        await Start(player, opponent, "wide", "single");

        var game = host.App.Runtime.Games.Single(game => game.Id == "wide");
        await game.Execute(() =>
        {
            game.Game.Paused = true;
            var creator = App.Ioc.Resolve<IItemCreator>(ItemDependencies.Creator);
            var attacker = creator.Create("Ship", "attacker", Ship("p1", 0));
            var properties = Ship("p2", 2);
            properties["Position"] = new Vector(2, 1);
            var target = creator.Create("Ship", "target", properties);
            var orders = App.Ioc.Resolve<IAuthorizedActionFactory>(AuthorizationDependencies.Factory);
            orders.Create("p1", "Shooting", attacker).Execute();

            var pairs = App.Ioc.Resolve<ICollisionPairDetector>(CollisionDependencies.PairDetector.Key);
            var source = new GameItem(new Dictionary<string, object>());
            Assert.Equal(0.75m, pairs.FirstContact(source, new(new Vector(0, 0), new Vector(2, 0)),
                target, new(new Vector(2, 1), new Vector(2, 1))));
            App.Ioc.Resolve<global::Platform.Runtime.ICommand>(GameTickDependencies.Step).Execute();
            Assert.Equal(true, target.GetProperty("Destroyed"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Starting_Fleet_And_Battle_Limits_Are_Provided_By_The_Selected_Dlls()
    {
        await using var host = new Factory();
        using var player = host.Player("timed", "p1");
        using var opponent = host.Player("timed", "p2");
        const string route = "/games/timed/rules";
        using var lobby = await player.PostAsJsonAsync(route + "/lobby", new[] { "p1", "p2" });
        Assert.Equal(HttpStatusCode.Created, lobby.StatusCode);
        using var proposal = await player.PutAsJsonAsync(route, new
        {
            actions = new { }, plugins = new[] { "battle", "movement", "single", "shooting", "damage", "collisions", "fleet", "limits" },
            parameters = new Dictionary<string, object>
            {
                ["Fleet.Starting"] = new { fleets = new { p1 = new[] { "fighter" }, p2 = new[] { "fighter" } } },
                ["Battle.Limits"] = new { battleRounds = 1, projectileRounds = 1 }
            }
        });
        Assert.True(proposal.IsSuccessStatusCode, await proposal.Content.ReadAsStringAsync());
        await Confirm(player, opponent, route + "/1");
        using var started = await player.PostAsync(route + "/1/start", null);
        Assert.True(started.IsSuccessStatusCode, await started.Content.ReadAsStringAsync());
        var game = host.App.Runtime.Games.Single(game => game.Id == "timed");
        await game.Enqueue(() => Assert.Equal(2, Items().GetSnapshot().Count)).WaitAsync(Timeout);
        using var timeout = new CancellationTokenSource(Timeout);
        BattleOutcome? outcome = null;
        while (outcome?.IsFinished != true)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
            await game.Enqueue(() => outcome = App.Ioc.Resolve<Func<BattleOutcome?>>(BattleMechanicDependencies.Outcome.Key)()).WaitAsync(timeout.Token);
        }
        Assert.True(outcome.HasStarted);
        Assert.Null(outcome.Winner);
    }

    private static Dictionary<string, object> Ship(string owner, int position) => new()
    {
        ["Owner"] = owner, ["Position"] = new Vector(position, 0), ["Direction"] = new Angle(0),
        ["Speed"] = 1, ["Fuel"] = 50, ["FuelConsumption"] = 1, ["Health"] = 1,
        ["AngularVelocity"] = new Angle(1), ["Ammo"] = 1, ["ProjectileSpeed"] = 2,
        ["ProjectileDamage"] = 1, ["Destroyed"] = false
    };

    [Fact]
    public async Task Conflicting_And_Missing_Providers_Are_Rejected()
    {
        await using var host = new Factory();
        using var player = host.Player("conflict", "p1");
        using var opponent = host.Player("conflict", "p2");

        using var lobby = await player.PostAsJsonAsync("/games/conflict/rules/lobby", new[] { "p1", "p2" });
        Assert.Equal(HttpStatusCode.Created, lobby.StatusCode);
        using var conflict = await player.PutAsJsonAsync("/games/conflict/rules", new
        {
            actions = new { }, plugins = new[] { "battle", "movement", "single", "multi" }
        });
        Assert.False(conflict.IsSuccessStatusCode);
        Assert.Contains("IoC key", await conflict.Content.ReadAsStringAsync());

        using var incomplete = await player.PutAsJsonAsync("/games/conflict/rules", new
        {
            actions = new { }, plugins = new[] { "battle", "movement" }
        });
        if (incomplete.IsSuccessStatusCode)
        {
            await Confirm(player, opponent, "/games/conflict/rules/1");
            using var refused = await player.PostAsync("/games/conflict/rules/1/start", null);
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Contains(MovementDependencies.HasPendingPath.Key, await refused.Content.ReadAsStringAsync());
        }
        else
            Assert.Contains(MovementDependencies.HasPendingPath.Key, await incomplete.Content.ReadAsStringAsync());
        Assert.DoesNotContain(host.App.Runtime.Games, game => game.Id == "conflict");
    }

    private static async Task Start(HttpClient player, HttpClient opponent, string gameId, string paths)
    {
        var route = $"/games/{gameId}/rules";
        using var lobby = await player.PostAsJsonAsync(route + "/lobby", new[] { "p1", "p2" });
        Assert.Equal(HttpStatusCode.Created, lobby.StatusCode);
        using var proposed = await player.PutAsJsonAsync(route, new
        {
            actions = new { }, plugins = new[] { "battle", "presentation", "movement", paths, "rotation", "shooting", "refuel", "collisions", "damage" }
        });
        Assert.True(proposed.IsSuccessStatusCode, await proposed.Content.ReadAsStringAsync());
        await Confirm(player, opponent, route + "/1");
        using var started = await player.PostAsync(route + "/1/start", null);
        Assert.True(started.IsSuccessStatusCode, await started.Content.ReadAsStringAsync());
    }

    private static async Task Confirm(HttpClient player, HttpClient opponent, string route)
    {
        using var first = await player.PostAsync(route + "/confirm", null);
        using var second = await opponent.PostAsync(route + "/confirm", null);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }

    private static IGameItemStorage Items() => App.Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);

    private static void MoveTwice(bool acceptsTwo)
    {
        // Keep the writes within the same tick, with no scheduler race.
        var ship = App.Ioc.Resolve<IItemCreator>(ItemDependencies.Creator).Create("Ship", "ship", new Dictionary<string, object>
        {
            ["Owner"] = "p1", ["Position"] = new Vector(0, 0), ["Direction"] = new Angle(0),
            ["Speed"] = 1, ["Fuel"] = 50, ["FuelConsumption"] = 1, ["Health"] = 10
        });
        var move = App.Ioc.Resolve<IAuthorizedActionFactory>(AuthorizationDependencies.Factory);
        move.Create("p1", "Movement", ship).Execute();
        if (acceptsTwo) move.Create("p1", "Movement", ship).Execute();
        else Assert.Throws<InvalidOperationException>(() => move.Create("p1", "Movement", ship).Execute());
        Assert.Equal(new Vector(acceptsTwo ? 2 : 1, 0), ship.GetProperty("Position"));
    }

    [Theory]
    [InlineData("live")]
    [InlineData("restore")]
    [InlineData("transfer")]
    public async Task Flight_Continues_With_The_Same_Owner_And_Result(string mode)
    {
        await using var source = new Factory(manualTicks: true);
        using var player = source.Player("duel", "p1");
        using var opponent = source.Player("duel", "p2");
        await Start(player, opponent, "duel", "single");
        var original = source.App.Runtime.Games.Single(g => g.Id == "duel");
        await original.Execute(() =>
        {
            var creator = App.Ioc.Resolve<IItemCreator>(ItemDependencies.Creator);
            var first = creator.Create("Ship", "attacker", Ship("p1", 0));
            creator.Create("Ship", "target", Ship("p2", 4));
            App.Ioc.Resolve<IAuthorizedActionFactory>(AuthorizationDependencies.Factory)
                .Create("p1", "Shooting", first).Execute();
            Step();
            CheckFlight();
        }).WaitAsync(Timeout);

        await using var other = new Factory("destination", manualTicks: true);
        using var viewer = other.Player("duel", "p1");
        if (mode == "restore")
        {
            var store = new MemorySnapshotStore(new());
            await source.App.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
            await other.App.Runtime.Restore(store).WaitAsync(Timeout);
        }
        if (mode == "transfer")
            await source.App.Runtime.Transfer("duel", other.App.Runtime).WaitAsync(Timeout);

        var active = mode == "live" ? original : other.App.Runtime.Games.Single(g => g.Id == "duel");
        await active.Execute(() =>
        {
            CheckFlight();
            var target = Items().Get("target");
            var actions = App.Ioc.Resolve<IAuthorizedActionFactory>(AuthorizationDependencies.Factory);
            Assert.Throws<UnauthorizedAccessException>(() => actions.Create("p1", "Rotation", target).Execute());
            Assert.Equal(new Angle(0), target.GetProperty("Direction"));
            actions.Create("p2", "Rotation", target).Execute();
            Step();
            Assert.Equal(new Angle(1), target.GetProperty("Direction"));
            Assert.Equal(0, target.GetProperty("Health"));
            Assert.Equal(true, target.GetProperty("Destroyed"));
            Assert.Equal(2, Items().GetSnapshot().Count);
            Assert.Equal("p1", App.Ioc.Resolve<Func<BattleOutcome?>>(BattleMechanicDependencies.Outcome.Key)()?.Winner);
        }).WaitAsync(Timeout);
        var client = mode == "live" ? player : viewer;
        var result = await client.GetFromJsonAsync<JsonElement>("/games/duel/result");
        Assert.Equal("p1", result.GetProperty("winner").GetString());
    }

    private static void CheckFlight()
    {
        Assert.Equal(0, Items().Get("attacker").GetProperty("Ammo"));
        Assert.Equal(1, Items().Get("target").GetProperty("Health"));
        var projectile = Assert.Single(Items().GetSnapshot(), item =>
            Equals(item.GetProperty(SerializationDependencies.KindProperty), "Projectile"));
        Assert.Equal(new Vector(2, 0), projectile.GetProperty("Position"));
        Assert.Equal("p1", projectile.GetProperty("Owner"));
    }

    private static void Step() => App.Ioc.Resolve<global::Platform.Runtime.ICommand>(GameTickDependencies.Step).Execute();

    // Drive the real phases explicitly, without the scheduler racing the snapshot.
    private sealed class ManualTicks : IBattleExtension, IGameRunnerFactory
    {
        public void Configure(BattleExtensionRegistration registration) => registration.UseGameRunnerFactory(this);
        public IGameRunner Create(IGame game, ICommandTarget thread, Func<bool>? canRun) =>
            new ManualRunner(new GameRunner(game, thread, canRun));

        private sealed class ManualRunner(IGameRunner inner) : IGameRunner
        {
            public void Post(global::Platform.Runtime.ICommand command)
            {
                if (command is not ITransientGameCommand) inner.Post(command);
            }

            public void Execute() => inner.Execute();
            public void Wake() => inner.Wake();
        }
    }

    private sealed class Factory(string scaffoldId = "unconfigured", string? collisionCatalog = null, bool manualTicks = false) : WebApplicationFactory<HttpFixture>
    {
        public IBattleApplication App => Services.GetRequiredService<IBattleApplication>();

        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureServices(services =>
            {
                if (manualTicks) services.AddShared<IBattleExtension>(new ManualTicks());
            }).ConfigureAppConfiguration((_, configuration) =>
            {
                var settings = Packages.ToDictionary(entry => "Server:GamePlugins:Packages:" + entry.Key,
                    entry => (string?)("TestPlugins/" + entry.Value + ".dll"));
                settings["Server:GamePlugins:SharedAssemblies:BattleContracts"] = typeof(BattleOutcome).Assembly.Location;
                if (collisionCatalog is not null)
                    settings["Server:GamePlugins:Settings:collisions"] = JsonSerializer.Serialize(new { catalogPath = collisionCatalog });
                settings["Server:World:Games:0"] = scaffoldId;
                settings["Server:Snapshots:SnapshotOnStop"] = "false";
                settings["Server:BattleResultsPath"] = "";
                settings["Server:Snapshots:RestoreOnStart"] = "false";
                settings["Server:Authorization:Players:p1:Items:0"] = "*";
                settings["Server:Authorization:Players:p2:Items:0"] = "*";
                settings["Server:Jwt:Secret"] = "plugin-composition-integration-test-signing-key";
                configuration.AddInMemoryCollection(settings);
            });

        public HttpClient Player(string game, string player)
        {
            var client = CreateClient();
            var issuer = Services.GetRequiredService<IPlayerTokenIssuer>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                issuer.Issue(player, game).AccessToken);
            return client;
        }
    }
}
