using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class BattleLimitsTestHost(TimeProvider clock) : WebApplicationFactory<Program>
{
    public IGameRuntime Runtime => Services.GetRequiredService<IServerApplication>().Runtime;
    public IManagedGameHost Game(string id) => Assert.IsAssignableFrom<IManagedGameHost>(Runtime.Find(id));

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.WithBattlePackages().WithBattleClock(clock).ConfigureServices((context, services) =>
    {
        var options = context.Configuration.GetSection("Server").Get<ServerOptions>()!;
        options.Games = [];
        options.JwtSecret = AuthenticationTests.Secret;
        options.Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
            new PlayerAccessOptions { Commands = ["CreateItem", FleetOrderCommand.Name], Items = ["*"] });
        options.SnapshotOnStop = false;
        options.RestoreOnStart = false;
        services.AddShared(options);
    });
}
