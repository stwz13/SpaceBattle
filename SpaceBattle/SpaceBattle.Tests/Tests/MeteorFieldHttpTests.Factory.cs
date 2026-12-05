using System.Net;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class MeteorFieldHttpTests
{
    private sealed class Factory(TimeProvider clock, string? storage = null, string? fieldSettings = null) : WebApplicationFactory<Program>
    {
        public string PluginStorage { get; } = storage ?? System.IO.Path.Combine(System.IO.Path.GetTempPath(),
            "spacebattle-test-rule-library", Guid.NewGuid().ToString("N"));
        public Action<string>? ObservePhase { get; init; }
        public IGameRuntime Runtime => Services.GetRequiredService<IServerApplication>().Runtime;

        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Server:GamePlugins:Storage"] = PluginStorage,
                ["Server:GamePlugins:AdminToken"] = OperatorToken,
                [$"Server:GamePlugins:Settings:{Package}"] = fieldSettings
                    ?? """{"LeftX":-4,"RightX":4,"MinY":0,"MaxY":1,"MaxActive":2}""",
            })).ConfigureServices(services =>
        {
            services.AddShared(clock);
            if (ObservePhase is { } observe)
                services.AddShared<IGameRuleParameter>(new GameClassParameter<int>("Tests.TickRule", value => value.GetInt32(), marker =>
                    RegisterIoCDependencyGamePlugins.AddBuiltIn(new PhaseProbeMechanic("Tests.TickRule", marker, observe, () => marker))));
            services.AddShared(new ServerOptions
            {
                JwtSecret = AuthenticationTests.Secret,
                AllowedCommands = ["CreateItem", FleetOrderCommand.Name],
                CommandTargets = new() { ["CreateItem"] = "id", [FleetOrderCommand.Name] = "id" },
                Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
                    new PlayerAccessOptions { Commands = ["CreateItem", FleetOrderCommand.Name], Items = ["*"] }),
                ItemKinds = new() { ["Ship"] = ["Owner", "Position", "Direction?", "AngularVelocity?"] },
            });
        });
    }
}
