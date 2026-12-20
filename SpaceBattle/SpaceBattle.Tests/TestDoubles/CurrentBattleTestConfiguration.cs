using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

internal static class CurrentBattleTestConfiguration
{
    private static readonly IReadOnlyDictionary<string, string> Packages = new Dictionary<string, string>
    {
        ["battle-v1"] = "BattleRulesPlugin",
        ["battle-presentation-v1"] = "BattlePresentationPlugin",
        ["movement-v1"] = "MovementPlugin",
        ["single-step-v1"] = "SingleStepPathsPlugin",
        ["multi-step-v1"] = "MultiStepMovementPlugin",
        ["rotation-v1"] = "RotationPlugin",
        ["shooting-v1"] = "ShootingPlugin",
        ["refuel-v1"] = "RefuelPlugin",
        ["damage-v1"] = "DamagePlugin",
        ["collisions-v1"] = "CollisionPlugin",
        ["battle-limits-v1"] = "BattleLimitsPlugin",
        ["starting-fleet-v1"] = "StartingFleetPlugin"
    };

    public static IWebHostBuilder WithBattlePackages(this IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(Packages.ToDictionary(
            package => $"Server:GamePlugins:Packages:{package.Key}",
            package => (string?)((package.Key == "multi-step-v1" ? "TestPlugins/" : "") + package.Value + ".dll"))));

    // These hosts run unpaced ticks while HTTP clients and a second host are starting.
    public static IWebHostBuilder WithLongRunningBattle(this IWebHostBuilder builder) =>
        builder.WithBattlePackages().ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Server:GamePlugins:Settings:battle-limits-v1"] =
                    JsonSerializer.Serialize(new { battleRounds = 10_000_000, projectileRounds = 1_000_000 })
            }));

    public static IWebHostBuilder WithControlledRounds(this IWebHostBuilder builder, TimeProvider clock) =>
        builder.WithTestPackage(GamePluginPackage.Prepare("battle-v1", [new BattleRulesPlugin(clock),
            new GameMechanic(registration => registration.RegisterService(BattleRoundDependencies.TurnDriven, _ => () => true))]));

    public static void AdvanceRounds(int count)
    {
        foreach (var _ in Enumerable.Range(0, count))
        {
            App.Ioc.Resolve<IBattleRoundControl>(BattleRoundDependencies.Control.Key).Release();
            App.Ioc.Resolve<Platform.Runtime.ICommand>(GameTickDependencies.Step).Execute();
        }
    }

    public static IWebHostBuilder WithTestPackage(this IWebHostBuilder builder, string name, Action<IGamePluginRegistration> configure) =>
        builder.WithTestPackage(GamePluginPackage.Prepare(name, [new GameMechanic(configure)]));

    public static IWebHostBuilder WithTestPackage(this IWebHostBuilder builder, GamePluginPackage package) =>
        builder.ConfigureServices(services =>
        {
            var provider = services.Last(service => service.ServiceType == typeof(IGamePluginCatalog)).ImplementationFactory!;
            services.AddShared<IGamePluginCatalog>(services => new TestCatalog((IGamePluginCatalog)provider(services), package));
        });

    private sealed class TestCatalog(IGamePluginCatalog packages, GamePluginPackage package) : IGamePluginCatalog
    {
        public IReadOnlyList<string> Names => packages.Names.Append(package.Name).Distinct(StringComparer.Ordinal).ToArray();
        public GamePluginPackage Load(string name) => name == package.Name ? package : packages.Load(name);
    }

    public static JsonObject Rules(object? settings = null, bool multiStep = false, IEnumerable<string>? additionalPackages = null,
        bool withoutLimits = false)
    {
        var rules = settings is null ? new JsonObject() : JsonSerializer.SerializeToNode(settings)!.AsObject();
        var selected = Packages.Keys.Where(name => name != (multiStep ? "single-step-v1" : "multi-step-v1")
            && (!withoutLimits || name != "battle-limits-v1"));
        var extra = rules["plugins"]?.Deserialize<string[]>() ?? [];
        rules["plugins"] = JsonSerializer.SerializeToNode(selected.Concat(extra).Concat(additionalPackages ?? []).Distinct(StringComparer.Ordinal));
        return rules;
    }
}
