using App;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

internal static class BattleTestPlugins
{
    internal const string MovementVelocity = "Plugins.Movement.Velocity";

    private static readonly GamePluginPackage BattleCommands = GamePluginPackage.Prepare("battle-commands-test",
        [new MovementPlugin(), new SingleStepPathsPlugin(), new CollisionPlugin(), new DamagePlugin(),
            new ShootingPlugin(), new RefuelPlugin(), new GameMechanic(registration =>
            {
                registration.RegisterMacro(BattleMechanicDependencies.MovementMacro);
                registration.RegisterMacro(BattleMechanicDependencies.CollisionsMacro);
                registration.RegisterMacro(BattleMechanicDependencies.AfterCollisionsMacro);
                registration.RegisterService(BattleServices.Ships, _ => new BattleShipKindClassifier(["Ship"]));
            })]);

    public static void InstallMovement() => Install(new MovementPlugin(), new SingleStepPathsPlugin(),
        new GameMechanic(registration => registration.RegisterMacro(BattleMechanicDependencies.MovementMacro)));

    public static void Install(params IGamePlugin[] plugins)
    {
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Current"));
        RuntimeFixture.Register("Transactions.Undo", _ => (Func<ITransactionUndo?>)(() => null));
        Restore(scope, plugins.Length == 0 ? BattleCommands : GamePluginPackage.Prepare("battle-test", plugins));
    }

    public static void InstallInManagedGame() =>
        Restore(Ioc.Resolve<object>("GamePlugins.Scope"), BattleCommands);

    public static void Restore(GameScope scope, GamePluginPackage package) =>
        Restore(ExtensionDependencyBranchTests.CreateLib("GamePluginScope", [scope]), package);

    private static void Restore(object plugins, GamePluginPackage package) =>
        plugins.GetType().GetMethod("Restore")!
            .CreateDelegate<Action<GamePluginPackage[], GameRulePlan?, bool>>(plugins)([package], null, false);
}
