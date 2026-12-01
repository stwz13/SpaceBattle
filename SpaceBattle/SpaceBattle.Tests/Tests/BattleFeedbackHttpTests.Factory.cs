using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    private sealed class Factory : WebApplicationFactory<Program>
    {
        public Action<IServiceCollection>? RegisterErrorActions { get; init; }
        public IBattleResultStore? Archive { get; init; }
        public Action<IServiceCollection>? RegisterProjections { get; init; }

        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureServices(services =>
        {
            services.AddSingleton(new OrderReceiptOptions { Capacity = 32, Retention = TimeSpan.FromMinutes(1) });
            if (Archive is not null) services.AddSingleton(Archive);
            services.AddSingleton<IPlayerProgramLanguage, TestLanguage>();
            RegisterProjections?.Invoke(services);
            services.AddSingleton(new ServerOptions
            {
                JwtSecret = AuthenticationTests.Secret,
                AllowedCommands = ["CreateItem", FleetOrderCommand.Name],
                CommandTargets = new() { ["CreateItem"] = "id", [FleetOrderCommand.Name] = "id" },
                Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
                    new PlayerAccessOptions { Commands = ["CreateItem", FleetOrderCommand.Name], Items = ["*"] }),
                ItemKinds = new() { ["Ship"] = ["Owner", "Fuel", "Ammo", "Position", "Direction", "AngularVelocity"] },
            });
            RegisterErrorActions?.Invoke(services);
        });
    }
}
