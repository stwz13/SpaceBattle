using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class ShootingPlugin : IGamePlugin
{
    private const string Factory = "Plugins.Shooting.Factory";
    private static readonly GamePluginService<IProjectileLifecycle> Lifecycle = new(BattleMechanicDependencies.ProjectileLifecycle, shared: true);

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterItemProperties("Ship", "Ammo?", "ProjectileSpeed?", "ProjectileDamage?");
        registration.RegisterItemKind(new GamePluginItemKind("Projectile",
            ["Owner", "Position", "Direction", "Speed", "Damage", "Destroyed", "Velocity"], serverManaged: true));
        registration.RegisterDependency<IProjectileFactory>(Factory, (services, args) => new OwnedProjectileFactory(
            new ProjectileFactory(services.Resolve<IGameItemFactory>(GameItemFactoryDependencies.Factory), item =>
                VelocityCalculation.FromSpeedAndDirection((int)item.GetProperty("Speed"), (Angle)item.GetProperty("Direction"))),
            (IGameItem)args[0]));
        registration.RegisterGeneratedCommands(typeof(ShootCommand));
        var settings = new ProjectileSettingsRule();
        registration.RegisterRuleParameter(new GamePluginRule(settings.Name, settings.Validate));
        var adaptation = ShootingDependencies.All.Where(dependency => dependency.Property != nameof(IShooting.ProjectileFactory))
            .Append(new Dependency(typeof(IShooting), nameof(IShooting.ProjectileFactory), Factory));
        var speed = Property(registration, nameof(IShooting.ProjectileSpeed), settings, parameters => parameters.Speed);
        var damage = Property(registration, nameof(IShooting.ProjectileDamage), settings, parameters => parameters.Damage);
        registration.RegisterGeneratedAdapters([], adaptation.Append(speed).Append(damage));
        var key = GeneratedNames.CommandDependency(typeof(ShootCommand));
        registration.RegisterAction(new GamePluginAction("Shooting", [key], [key], fixedSequence: true));

        registration.RequireDependency(MovementDependencies.Move);
        registration.RequireDependency(MovementDependencies.HasPendingPath.Key);
        registration.RegisterService(Lifecycle, services => new ProjectileLifetime(Storage(services), ServerOptions.DefaultProjectileMaxTicks));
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

    private static Dependency Property(IGamePluginRegistration registration, string name, ProjectileSettingsRule rule,
        Func<ProjectileSettingsRule.Settings, int> read)
    {
        var key = "Plugins.Shooting." + name;
        registration.RegisterDependency(key, (services, args) =>
        {
            var configured = services.Resolve<JsonElement>(GamePluginRule.SettingsKey(rule.Name));
            return configured.ValueKind == JsonValueKind.Undefined
                ? (int)((IGameItem)args[0]).GetProperty(name) : read(rule.Decode(configured));
        });
        return new Dependency(typeof(IShooting), name, key);
    }

    private static IGameItemStorage Storage(IGamePluginServices services) =>
        services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
}
