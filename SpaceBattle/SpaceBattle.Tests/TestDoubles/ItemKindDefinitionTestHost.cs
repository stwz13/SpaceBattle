using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class ItemKindDefinitionTestHost(string? definitionsPath, params string[] games) : WebApplicationFactory<HttpFixture>
{
    public static string SampleKinds => Path.Combine(AppContext.BaseDirectory, "TestData", "ItemKinds");

    public IGameRuntime Runtime => Services.GetRequiredService<IBattleApplication>().Runtime;

    public IManagedGameHost Game(string id) => Assert.IsAssignableFrom<IManagedGameHost>(Runtime.Find(id));

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureServices(services =>
        services.AddShared(new ServerOptions
        {
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
            World =
            {
                Games = games,
                ItemKinds = new() { ["Ship"] = ["Owner", "Fuel"], ["Probe"] = ["Owner"] },
                ItemKindDefinitionsPath = definitionsPath ?? SampleKinds
            },
            Authorization =
            {
                AllowedCommands = ["CreateItem", FleetOrderCommand.Name],
                CommandTargets = new() { ["CreateItem"] = "id", [FleetOrderCommand.Name] = "id" },
                Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ => new PlayerAccessOptions
            {
                Commands = ["CreateItem", FleetOrderCommand.Name], Items = ["*"]
            })
            }
        }));
}
