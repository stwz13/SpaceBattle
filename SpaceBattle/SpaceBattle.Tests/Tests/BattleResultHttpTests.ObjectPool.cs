using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.ObjectPool;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using SpaceBattle.Plugins.ObjectPooling;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Host_Module_Reuses_Expired_Projectiles_Only_When_Enabled(bool enabled)
    {
        var provider = new TrackingPoolProvider();
        await using var configured = new Factory(projectileMaxTicks: 1);
        await using var host = PoolHost(configured, provider, enabled);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 100);
        var runtime = host.Services.GetRequiredService<IServerApplication>().Runtime;
        var game = Assert.IsAssignableFrom<IManagedGameHost>(runtime.Find(GameId));
        await game.Enqueue(() =>
        {
            Order("p1", "s1", "Shooting");
            var old = Assert.Single(Items().GetSnapshot(), IsProjectile);
            var id = old.GetProperty("Id");
            old.SetProperty("Trace", "previous");
            Tick();
            Assert.DoesNotContain(Items().GetSnapshot(), IsProjectile);
            Order("p1", "s1", "Shooting");
            var current = Assert.Single(Items().GetSnapshot(), IsProjectile);
            Assert.NotEqual(id, current.GetProperty("Id"));
            Assert.Equal(true, old.GetProperty("Destroyed"));
            Assert.Equal(false, current.GetProperty("Destroyed"));
            Assert.Throws<KeyNotFoundException>(() => current.GetProperty("Trace"));
            old.SetProperty("Owner", "old");
            Assert.Equal("p1", current.GetProperty("Owner"));
            Assert.Equal(0, Items().Get("s1").GetProperty("Ammo"));
            if (enabled)
                Assert.Same(Assert.Single(provider.Returns), provider.Rentals.Last());
            else
                Assert.Empty(provider.Rentals);
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task PoolHost_Restores_Only_Active_Items_And_Continues_The_Battle()
    {
        var store = new MemorySnapshotStore(new());
        await using var configured = new Factory();
        await using var source = configured.WithWebHostBuilder(builder =>
            builder.UseSetting("Server:HostPlugins:ObjectPool", typeof(ObjectPoolHostModule).Assembly.Location));
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 1_000_000_000);
        var runtime = source.Services.GetRequiredService<IServerApplication>().Runtime;
        var game = Assert.IsAssignableFrom<IManagedGameHost>(runtime.Find(GameId));
        await game.Enqueue(() =>
        {
            Order("p1", "s1", "Shooting");
            Order("p1", "s1", "Shooting");
            var removed = Items().GetSnapshot().First(IsProjectile);
            Assert.True(Items().Remove((string)removed.GetProperty("Id")));
        }).WaitAsync(Timeout);
        await runtime.SnapshotAndStop(store).WaitAsync(Timeout);

        await using var restored = new Factory();
        using var client = restored.CreateClient();
        await restored.Application.Runtime.Restore(store).WaitAsync(Timeout);
        await Game(restored).Enqueue(() =>
        {
            var projectile = Assert.Single(Items().GetSnapshot(), IsProjectile);
            Assert.Equal("p1", projectile.GetProperty("Owner"));
            var position = (Vector)projectile.GetProperty("Position");
            Tick();
            Assert.Equal(position + new Vector(3, 0), projectile.GetProperty("Position"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task PoolHost_Rejects_An_Invalid_Limit_During_Startup()
    {
        await using var configured = new Factory();
        await using var host = configured.WithWebHostBuilder(builder => builder
            .UseSetting("Server:HostPlugins:ObjectPool", typeof(ObjectPoolHostModule).Assembly.Location)
            .UseSetting("Server:ObjectPool:MaximumRetained", "0"));
        Assert.Throws<ArgumentOutOfRangeException>(() => host.CreateClient());
    }

    [Fact]
    public async Task Rollback_Returns_An_Item_Only_To_Its_Game_And_Retry_Starts_Clean()
    {
        var provider = new TrackingPoolProvider();
        await using var configured = new Factory();
        await using var host = PoolHost(configured, provider, true);
        using var client = host.CreateClient();
        var runtime = host.Services.GetRequiredService<IServerApplication>().Runtime;
        var first = runtime.Start("first");
        var second = runtime.Start("second");
        await first.Enqueue(() =>
        {
            new RegisterIoCDependencyActionTransactions([]).Execute();
            var run = Ioc.Resolve<Action<Action>>("Transactions.ExecuteAction");
            Assert.Throws<InvalidOperationException>(() => run(() =>
            {
                var item = Ioc.Resolve<IGameItemFactory>(GameItemFactoryDependencies.Factory).Create();
                item.SetProperty("Old", true);
                Items().Add("temporary", item);
                throw new InvalidOperationException("after insertion");
            }));
            Assert.Empty(Items().GetSnapshot());
            Assert.Single(provider.Returns);
        }).WaitAsync(Timeout);
        await second.Enqueue(() =>
        {
            Ioc.Resolve<IGameItemFactory>(GameItemFactoryDependencies.Factory).Create();
            Assert.NotSame(provider.Returns.Single(), provider.Rentals.Last());
        }).WaitAsync(Timeout);
        await first.Enqueue(() =>
        {
            var item = Ioc.Resolve<IGameItemFactory>(GameItemFactoryDependencies.Factory).Create();
            Assert.Same(provider.Returns.Single(), provider.Rentals.Last());
            Assert.Throws<KeyNotFoundException>(() => item.GetProperty("Old"));
        }).WaitAsync(Timeout);
    }

    private static WebApplicationFactory<HttpFixture> PoolHost(Factory configured, TrackingPoolProvider provider, bool enabled) =>
        configured.WithWebHostBuilder(builder =>
        {
            if (enabled)
                builder.UseSetting("Server:HostPlugins:ObjectPool", typeof(ObjectPoolHostModule).Assembly.Location);
            builder.ConfigureServices(services =>
                services.AddKeyedSingleton<ObjectPoolProvider>(typeof(GameItemPool), provider));
        });
}
