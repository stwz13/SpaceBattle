using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleArchiveHttpTests
{
    private sealed class Factory(TimeProvider? clock = null, BattleLimits? limits = null) : WebApplicationFactory<HttpFixture>
    {
        public string? ArchivePath { get; init; }
        public string[] StartupGames { get; init; } = [];
        public IBattleResultStore? ResultStore { get; init; }
        public IBattleApplication Application => Services.GetRequiredService<IBattleApplication>();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.WithBattlePackages();
            if (clock is not null) builder.WithControlledRounds(clock);
            if (limits is not null) builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Server:GamePlugins:Settings:battle-limits-v1"] =
                    JsonSerializer.Serialize(limits, new JsonSerializerOptions(JsonSerializerDefaults.Web)) }));
            builder.ConfigureServices((context, services) =>
            {
                if (ResultStore is not null) services.AddShared(ResultStore);
                if (ArchivePath is not null)
                    services.AddShared<IBattleResultStore>(new SnapshotBattleResultStore(new FileSnapshotStore(ArchivePath, new object())));
                new BattlePresentationHostModule().Configure(services, context.Configuration);
                services.AddShared(new BattleOptions
                {
                    ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
                    World = { Games = StartupGames },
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
}
