using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class ShootingPlugin : IGamePlugin
{
    private static readonly GamePluginService<IProjectileLifecycle> Lifecycle =
        GamePluginService<IProjectileLifecycle>.Declare(BattleMechanicDependencies.ProjectileLifecycle);

    private static readonly GamePluginService<IGameObjectIds> Ids =
        GamePluginService<IGameObjectIds>.Declare("Plugins.Projectile.Ids");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterIds(Ids, 1);
        registration.RegisterItemProperties("Ship", "Ammo?", "ProjectileSpeed?", "ProjectileDamage?");
        registration.RegisterItemKind(new GamePluginItemKind("Projectile",
            ["Owner", "Position", "Direction", "Speed", "Damage", "Destroyed", "Velocity"], serverManaged: true));
        registration.RegisterDependency<IProjectileFactory>(ShootingDependencies.Factory, (services, args) => new OwnedProjectileFactory(
            new ProjectileFactory(services.Resolve<IGameItemFactory>(GameItemFactoryDependencies.Factory), item =>
                VelocityCalculation.FromSpeedAndDirection((int)item.GetProperty("Speed"), (Angle)item.GetProperty("Direction")))
            { NextId = services.Resolve<IGameObjectIds>(Ids.Key).Next },
            (IGameItem)args[0]));
        registration.RegisterGeneratedCommands(typeof(ShootCommand));
        var settings = new ProjectileSettingsRule();
        registration.RegisterRuleParameter(new GamePluginRule(settings.Name, settings.Validate));
        var adaptation = ShootingDependencies.All;
        var speed = Property(registration, nameof(IShooting.ProjectileSpeed), settings, parameters => parameters.Speed);
        var damage = Property(registration, nameof(IShooting.ProjectileDamage), settings, parameters => parameters.Damage);
        registration.RegisterGeneratedAdapters([], adaptation.Append(speed).Append(damage));
        var key = GeneratedNames.CommandDependency(typeof(ShootCommand));
        registration.RegisterAction(new GamePluginAction("Shooting", [key], [key], fixedSequence: true));

        registration.RequireDependency<ICommand>(MovementDependencies.Move);
        registration.RequireDependency(MovementDependencies.HasPendingPath);
        var settingsValue = registration.ServerSettings;
        var options = settingsValue.ValueKind == JsonValueKind.Undefined ? new ShootingOptions() :
            settingsValue.Deserialize<ShootingOptions>() ?? throw new ArgumentException("Expected shooting settings.");
        var factory = new ProjectileLifetimeFactory(options.MaxTicks);
        registration.RegisterService(Lifecycle, services => factory.Create(Storage(services)));
        RegisterProjectileHits(registration);
        registration.RegisterMacroStep(BattleMechanicDependencies.MovementMacro, "Plugins.Shooting.Flight", (services, args) =>
            new CallbackCommand(() =>
            {
                var lifecycle = services.Resolve<IProjectileLifecycle>(Lifecycle.Key);
                var hasPath = services.Resolve<Func<IGameItem, bool>>(MovementDependencies.HasPendingPath.Key);
                foreach (var item in ((IReadOnlyCollection<IGameItem>)args[0]).Where(lifecycle.IsFlying))
                    if (!hasPath(item) && !lifecycle.HasExpired(item))
                        services.Resolve<ICommand>(MovementDependencies.Move, item).Execute();
            }));
        registration.RegisterMacroStep(BattleMechanicDependencies.AfterCollisionsMacro, "Plugins.Shooting.Age", (services, args) =>
            new CallbackCommand(() => services.Resolve<IProjectileLifecycle>(Lifecycle.Key)
                .CompleteTick((IReadOnlyCollection<IGameItem>)args[0])));
        registration.RegisterSnapshotSection("projectileAges",
            services =>
            {
                var lifecycle = services.Resolve<IProjectileLifecycle>(Lifecycle.Key);
                return JsonSerializer.SerializeToNode(Storage(services).GetSnapshot().Where(lifecycle.IsFlying)
                    .ToDictionary(item => (string)item.GetProperty(SerializationDependencies.IdProperty), lifecycle.GetAge, StringComparer.Ordinal));
            },
            (services, data) =>
            {
                var lifecycle = services.Resolve<IProjectileLifecycle>(Lifecycle.Key);
                var ages = data.Deserialize<Dictionary<string, int>>()!;
                foreach (var item in Storage(services).GetSnapshot().Where(lifecycle.IsFlying))
                    if (ages.TryGetValue((string)item.GetProperty(SerializationDependencies.IdProperty), out var age))
                        lifecycle.RestoreAge(item, age);
            });
    }

    private static void RegisterProjectileHits(IGamePluginRegistration registration)
    {
        registration.RequireDependency(CollisionDependencies.FrameDetector);
        registration.RequireDependency<IBattleShipClassifier>(BattleMechanicDependencies.Ships);
        registration.RequireDependency<ICommand>("Context.Hit");
        registration.RegisterMacroStep(BattleMechanicDependencies.CollisionFrameMacro, "Plugins.Collisions.ProjectileHits",
            (services, args) =>
            {
                var lifecycle = services.Resolve<IProjectileLifecycle>(Lifecycle.Key);
                return new CheckProjectileHitsCommand((WorldCollisionFrame)args[0], lifecycle,
                    services.Resolve<IBattleShipClassifier>(BattleMechanicDependencies.Ships),
                    services.Resolve<IFrameCollisionDetector>(CollisionDependencies.FrameDetector.Key),
                    (source, target) => RegisterIoCDependencyCollisionReactions.Contact(services, source, target,
                        () => services.Resolve<ICommand>("Context.Hit", new CommandContext(new Dictionary<string, IGameItem>
                        {
                            ["Source"] = source,
                            ["Target"] = target
                        })), () => lifecycle.Retire(source)));
            });
    }

    private sealed record ShootingOptions
    {
        [JsonPropertyName("maxTicks")]
        public int MaxTicks { get; init; } = ProjectileLifetimeFactory.DefaultMaxTicks;
    }

    private static Dependency Property(IGamePluginRegistration registration, string name, IGameParameterReader<ProjectileSettingsRule.Settings> rule,
        Func<ProjectileSettingsRule.Settings, int> read)
    {
        var key = "Plugins.Shooting." + name;
        registration.RegisterDependency(key, (services, args) =>
        {
            var configured = services.Resolve<JsonElement>(GamePluginRule.SettingsKey(rule.Name));
            return configured.ValueKind == JsonValueKind.Undefined
                ? (int)((IGameItem)args[0]).GetProperty(name) : read(rule.ReadValue(configured));
        });
        return new Dependency(typeof(IShooting), name, key);
    }

    private static IGameItemStorage Storage(IGamePluginServices services) =>
        services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
}
