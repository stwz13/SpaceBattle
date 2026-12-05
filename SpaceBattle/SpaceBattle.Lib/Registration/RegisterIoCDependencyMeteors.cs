using App;
using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyMeteors : ICommand
{
    public const string AccessRule = "server-managed-meteors";
    private static readonly GamePluginService<MeteorField> Field = GamePluginService<MeteorField>.Declare("Plugins.Meteors.Field");

    private static readonly string PositionSetter =
        GeneratedNames.PropertyDependency(typeof(IMoving), typeof(IMoving).GetProperty(nameof(IMoving.Position))!) + ".Set";

    private static void WritePosition(IGameItem item, Vector position) =>
        Ioc.Resolve<ICommand>(PositionSetter, item, position).Execute();

    public void Execute() => IoCRegistrar.Register(AuthenticationDependencies.AccessRule(AccessRule),
        _ => new ServerManagedItemAccessRule(Meteor.Kind));

    internal static void Install(MeteorSpawnPolicy policy)
    {
        new RegisterIoCDependencyItemKind(Meteor.Kind, Meteor.Properties).Execute();
        RegisterIoCDependencyGamePlugins.AddBuiltIn(new GameMechanic(registration =>
        {
            registration.RegisterService(Field, services => new MeteorField(policy,
                new MeteorObjects(policy, services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage),
                    (id, properties) => services.Resolve<IGameItem>(ItemDependencies.Create, Meteor.Kind, id, properties)),
                new MeteorMotion(policy.Region, WritePosition),
                services.Resolve<IBattleShipClassifier>(BattleMechanicDependencies.Ships),
                services.Resolve<IProjectileCollisionDetector>(BattleMechanicDependencies.CollisionDetector), null));
            registration.RegisterPhaseCommand(BattleMechanicDependencies.BeforeMovement, "Plugins.Meteors.Move",
                (services, args) => new CallbackCommand(() => services.Resolve<MeteorField>(Field.Key).Prepare(
                    (IReadOnlyCollection<IGameItem>)args[0], services.Resolve<IBattleElapsed>(BattleMechanicDependencies.Clock.Key).Elapsed)));
            registration.RegisterPhaseCommand(BattleMechanicDependencies.CollisionFrame, "Plugins.Meteors.Collide",
                (services, args) => new CallbackCommand(() => services.Resolve<MeteorField>(Field.Key).Collide((WorldCollisionFrame)args[0])));
            registration.RegisterPhaseCommand(BattleMechanicDependencies.AfterCollisions, "Plugins.Meteors.Retire",
                (services, args) => new CallbackCommand(() =>
                    services.Resolve<MeteorField>(Field.Key).Complete((IReadOnlyCollection<IGameItem>)args[0])));
            registration.RegisterSnapshotSection(MeteorRule.Parameter,
                services => JsonSerializer.SerializeToNode(services.Resolve<MeteorField>(Field.Key).Save()),
                (services, data) => services.Resolve<MeteorField>(Field.Key).Restore(data.Deserialize<MeteorFieldSnapshot>()!));
        }));
    }
}
