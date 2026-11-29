using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class BattleResultHttpTests
{
    private const string GameId = "battle-demo";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Confirmed_Limits_Expire_A_Missed_Missile_And_Finish_As_A_Draw_After_Restore()
    {
        var clock = new ManualClock();
        await using var host = new Factory(clock);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        var path = $"/games/{GameId}/rules";
        using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(path, new
        {
            parameters = new Dictionary<string, object>
            {
                ["Battle.Limits"] = new { battleSeconds = 20, projectileSeconds = 3 },
            },
        });
        proposal.EnsureSuccessStatusCode();
        foreach (var participant in new[] { first, second })
        {
            using var confirm = await participant.PostAsync(path + "/1/confirm", null);
            confirm.EnsureSuccessStatusCode();
        }
        using var start = await first.PostAsync(path + "/1/start", null);
        start.EnsureSuccessStatusCode();

        clock.Advance(100);
        Assert.Equal(new BattleProgress(false, false, null), await Result(first));
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", -1_000_000_000);
        await Eventually(async () => (await Result(first))?.HasStarted == true);
        await Shoot(first);
        await Eventually(async () => await Read(Game(host), () => Items().GetSnapshot().Any(item =>
            IsProjectile(item) && ((Vector)item.GetProperty("Position")).Coordinates[0] > 0)));
        clock.Advance(2);

        var snapshots = new MemorySnapshotStore(new());
        await host.Application.Runtime.SnapshotAndStop(snapshots).WaitAsync(Timeout);
        clock.Advance(100);
        await using var target = new Factory(clock);
        using var restored = Player(target, "p1");
        await target.Application.Runtime.Restore(snapshots).WaitAsync(Timeout);
        Assert.Equal(new BattleProgress(true, false, null), await Result(restored));
        Assert.True(await Read(Game(target), () => Items().GetSnapshot().Any(IsProjectile)));
        clock.Advance(1);
        await Eventually(async () => !await Read(Game(target), () => Items().GetSnapshot().Any(IsProjectile)));
        Assert.Equal(new BattleProgress(true, false, null), await Result(restored));
        clock.Advance(17);
        await Eventually(async () => await Result(restored) == new BattleProgress(true, true, null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_Hit_Stops_Only_The_Destroyed_Ship_And_Wins_At_The_Deadline(bool hitAtDeadline)
    {
        var clock = new ManualClock();
        await using var host = new Factory(clock, new BattleLimits(10, 3));
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 10);
        if (!hitAtDeadline) await Ship(second, "reserve", "p2", -1_000_000_000);
        var game = Game(host);
        await Eventually(async () => (await Result(first))?.HasStarted == true);
        await game.Enqueue(() =>
        {
            StartMoving(Items().Get("s1"));
            StartMoving(Items().Get("s2"));
        }).WaitAsync(Timeout);
        await Eventually(async () => await Read(game, () => Position("s2").Coordinates[0] > 10));
        await game.Enqueue(() =>
        {
            var target = Position("s2");
            var start = target + new Vector(-20, 0);
            var end = target + new Vector(20, 0);
            var factory = Ioc.Resolve<IProjectileFactory>(ShootingDependencies.Factory, Items().Get("s1"));
            var projectile = factory.Create(end, new Angle(0), 3, 1);
            Items().Add((string)projectile.GetProperty("Id"), projectile);
            Ioc.Resolve<WorldMovementSegments>(WorldCollisionDependencies.MovementSegments).Record(projectile, start, end);
            if (hitAtDeadline) clock.Advance(10);
        }).WaitAsync(Timeout);
        await Eventually(async () => await Read(game, () => Equals(true, Items().Get("s2").GetProperty("Destroyed"))));
        var stopped = await Read(game, () => Position("s2"));
        if (hitAtDeadline)
        {
            await Eventually(async () => await Result(first) == new BattleProgress(true, true, "p1"));
        }
        else
        {
            var moving = await Read(game, () => Position("s1"));
            await Eventually(async () => await Read(game, () => !moving.Equals(Position("s1"))));
            Assert.Equal(new BattleProgress(true, false, null), await Result(first));
            clock.Advance(10);
            await Eventually(async () => await Result(first) == new BattleProgress(true, true, null));
        }
        var final = await Read(game, () => Position("s1"));
        await game.Enqueue(() =>
        {
            Assert.Equal(stopped, Position("s2"));
            Assert.Equal(final, Position("s1"));
            Assert.Equal(9, Items().Get("s2").GetProperty("Health"));
        }).WaitAsync(Timeout);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"battleSeconds\":0,\"projectileSeconds\":3}")]
    [InlineData("{\"battleSeconds\":10,\"projectileSeconds\":-1}")]
    [InlineData("{\"battleSeconds\":10,\"projectileSeconds\":3,\"typo\":1}")]
    public async Task Invalid_Limits_Are_Rejected_Before_Confirmation(string value)
    {
        await using var host = new Factory();
        using var first = Player(host, "p1");
        var path = $"/games/{GameId}/rules";
        using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var body = new StringContent("{\"parameters\":{\"Battle.Limits\":" + value + "}}",
            System.Text.Encoding.UTF8, "application/json");
        using var reply = await first.PutAsync(path, body);
        Assert.Equal(HttpStatusCode.BadRequest, reply.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_Host_Uses_The_Injected_Limits_Without_A_Lobby_Override(bool withoutLimits)
    {
        var clock = new ManualClock();
        await using var host = new Factory(clock, withoutLimits: withoutLimits);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        var configured = host.Services.GetRequiredService<Func<BattleLimits?>>()();
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", -1_000_000_000);
        await Eventually(async () => (await Result(first))?.HasStarted == true);
        if (withoutLimits)
        {
            Assert.Null(configured);
            clock.Advance(3600);
            Assert.Equal(new BattleProgress(true, false, null), await Result(first));
            return;
        }
        Assert.NotNull(configured);
        clock.Advance(configured.BattleSeconds - 1);
        Assert.Equal(new BattleProgress(true, false, null), await Result(first));
        clock.Advance(1);
        await Eventually(async () => await Result(first) == new BattleProgress(true, true, null));
    }

    private static void StartMoving(IGameItem ship)
    {
        ship.SetProperty("Fuel", 1);
        ship.SetProperty("FuelConsumption", 0);
        ship.SetProperty("Speed", 1);
        Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, ship).Start.Execute();
    }

    private static Vector Position(string id) => (Vector)Items().Get(id).GetProperty("Position");

    private static async Task<T> Read<T>(IManagedGameHost game, Func<T> read)
    {
        T result = default!;
        await game.Enqueue(() => result = read()).WaitAsync(Timeout);
        return result;
    }

    private sealed class ManualClock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Interlocked.Read(ref _ticks);
        public void Advance(int seconds) => Interlocked.Add(ref _ticks, TimeSpan.FromSeconds(seconds).Ticks);
    }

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
        await Ship(second, "s2", "p2", 1_000_000_000);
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
            Assert.Equal(9, Items().Get("s2").GetProperty("Health"));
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
            Ioc.Resolve<WorldMovementSegments>(WorldCollisionDependencies.MovementSegments)
                .Record(projectile, new Vector(0, 0), new Vector(10, 0));
            game.Game.Paused = true;
        }).WaitAsync(Timeout);

        var store = new MemorySnapshotStore(new());
        await host.Application.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        await using var destination = new Factory();
        using var winner = Player(destination, "p1");
        await destination.Application.Runtime.Restore(store).WaitAsync(Timeout);
        await Eventually(async () => await Result(winner) == new BattleProgress(true, true, "p1"));
        await Game(destination).Enqueue(() =>
        {
            Assert.DoesNotContain(Items().GetSnapshot(), IsProjectile);
            Assert.Equal(9, Items().Get("s2").GetProperty("Health"));
        }).WaitAsync(Timeout);
    }

    private static async Task Start(HttpClient first, HttpClient second)
    {
        var path = $"/games/{GameId}/rules";
        using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(path, new Dictionary<string, string[]>());
        proposal.EnsureSuccessStatusCode();
        using var confirm1 = await first.PostAsync(path + "/1/confirm", null);
        using var confirm2 = await second.PostAsync(path + "/1/confirm", null);
        confirm1.EnsureSuccessStatusCode();
        confirm2.EnsureSuccessStatusCode();
        using var start = await first.PostAsync(path + "/1/start", null);
        start.EnsureSuccessStatusCode();
    }

    private static async Task Ship(HttpClient client, string id, string owner, int x) =>
        await Send(client, "CreateItem", new
        {
            id,
            kind = "Ship",
            properties = new Dictionary<string, object>
            {
                ["Owner"] = new { type = "string", value = owner },
                ["Position"] = new { type = "vector", value = new[] { x, 0 } },
                ["Direction"] = new { type = "angle", value = 0 },
                ["Destroyed"] = new { type = "bool", value = false },
                ["Health"] = new { type = "int", value = 10 },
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

    private static HttpClient Player(Factory host, string player, string game = GameId)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, game));
        return client;
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        private readonly TimeProvider? _clock;
        private readonly BattleLimits? _limits;
        private readonly bool _withoutLimits;

        public Factory() { }

        public Factory(TimeProvider clock, BattleLimits? limits = null, bool withoutLimits = false)
        {
            _clock = clock;
            _limits = limits;
            _withoutLimits = withoutLimits;
        }

        public IServerApplication Application => Services.GetRequiredService<IServerApplication>();

        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureServices(services =>
        {
            if (_clock is not null) services.AddSingleton(_clock);
            if (_limits is not null || _withoutLimits) services.AddSingleton<Func<BattleLimits?>>(() => _limits);
            services.AddSingleton(new ServerOptions
            {
                JwtSecret = AuthenticationTests.Secret,
                AllowedCommands = ["CreateItem", FleetOrderCommand.Name],
                CommandTargets = new() { ["CreateItem"] = "id", [FleetOrderCommand.Name] = "id" },
                Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
                    new PlayerAccessOptions { Commands = ["CreateItem", FleetOrderCommand.Name], Items = ["*"] }),
                ItemKinds = new()
                {
                    ["Ship"] = ["Owner", "Position", "Direction", "Destroyed", "Health", "Ammo", "ProjectileSpeed", "ProjectileDamage"],
                    ["Projectile"] = ["Owner", "Position", "Direction", "Speed", "Velocity", "Damage", "Destroyed"]
                }
            });
        });
    }
}
