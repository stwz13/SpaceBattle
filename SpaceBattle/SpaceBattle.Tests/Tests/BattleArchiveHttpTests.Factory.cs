using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleArchiveHttpTests
{
    private sealed class Factory : WebApplicationFactory<Program>
    {
        public string? ArchivePath { get; init; }
        public string[] StartupGames { get; init; } = [];
        public IBattleResultStore? ResultStore { get; init; }
        public IProjectileCollisionDetector? Detector { get; init; }
        public bool UseStockSchema { get; init; }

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
            if (ResultStore is not null) services.AddSingleton(ResultStore);
            if (ArchivePath is not null)
                services.AddSingleton<IBattleResultStore>(new SnapshotBattleResultStore(new FileSnapshotStore(ArchivePath, new object())));
            if (Detector is not null) services.AddSingleton(Detector);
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
            var defaults = (ServerOptions)services.Last(service => service.ServiceType == typeof(ServerOptions)).ImplementationInstance!;

            defaults.Games = StartupGames;
            if (Detector is not null) defaults.ThreadCount = 1;
            if (UseStockSchema)
                services.AddSingleton(provider =>
                {
                    var configuration = provider.GetRequiredService<IConfiguration>();
                    defaults.ItemKinds = configuration.GetSection("Server:ItemKinds").Get<Dictionary<string, string[]>>()!;
                    defaults.OptionalItemProperties = configuration.GetSection("Server:OptionalItemProperties").Get<Dictionary<string, string[]>>()!;
                    return defaults;
                });
        });
    }
}
