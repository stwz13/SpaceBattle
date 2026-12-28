using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class BattleLimitsTestHost(TimeProvider clock) : WebApplicationFactory<HttpFixture>
{
    public IGameRuntime Runtime => Services.GetRequiredService<IBattleApplication>().Runtime;
    public IManagedGameHost Game(string id) => Assert.IsAssignableFrom<IManagedGameHost>(Runtime.Find(id));

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.WithBattlePackages().WithControlledRounds(clock).ConfigureServices((context, services) =>
    {
        var options = ServerConfigurationOptions.Read(context.Configuration.GetSection("Server"), []);
        options.World.Games = [];
        options.ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(options.ModuleSettings);
        options.Authorization.Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
            new PlayerAccessOptions { Commands = ["CreateItem", FleetOrderCommand.Name], Items = ["*"] });
        options.Snapshots.SnapshotOnStop = false;
        options.Snapshots.RestoreOnStart = false;
        services.AddShared(options);
    });
}
