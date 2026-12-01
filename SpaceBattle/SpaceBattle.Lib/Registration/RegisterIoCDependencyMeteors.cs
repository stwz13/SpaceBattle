using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyMeteors : ICommand
{
    public const string AccessRule = "server-managed-meteors";

    public void Execute() => IoCRegistrar.Register(AuthenticationDependencies.AccessRule(AccessRule),
        _ => new ServerManagedItemAccessRule(Meteor.Kind));

    internal static void Install(MeteorSpawnPolicy policy)
    {
        new RegisterIoCDependencyItemKind(Meteor.Kind, Meteor.Properties).Execute();
        RegisterIoCDependencyBattleTickRules.Add<MeteorField, MeteorFieldSnapshot>(MeteorRule.Parameter,
            (context, restored) => new MeteorField(policy, new MeteorObjects(policy, context.Storage,
                (id, properties) => Ioc.Resolve<IGameItem>(ItemDependencies.Create, Meteor.Kind, id, properties)),
                new MeteorMotion(policy.Region, context.Segments.Record), context.Ships, context.CollisionDetector, restored),
            field => field.Save());
    }
}
