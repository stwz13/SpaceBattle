using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class BattleModuleTestHost(params IBattleModule[] modules) : WebApplicationFactory<Program>
{
    public IManagedGameHost Game(string id) => Assert.IsAssignableFrom<IManagedGameHost>(
        Services.GetRequiredService<IServerApplication>().Runtime.Find(id));

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        foreach (var module in modules)
            services.AddSingleton(module);

        services.AddSingleton(new ServerOptions
        {
            JwtSecret = AuthenticationTests.Secret,
            AllowedCommands = ["CreateItem"],
            CommandTargets = new() { ["CreateItem"] = "id" },
            Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
                new PlayerAccessOptions { Commands = ["CreateItem"], Items = ["*"] }),
            ItemKinds = new() { ["Ship"] = ["Owner", "Destroyed"] }
        });
    });
}
