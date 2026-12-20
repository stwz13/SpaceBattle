using ICommand = Platform.Runtime.ICommand;
using System.Runtime.CompilerServices;
using App;

namespace SpaceBattle.Lib;

internal sealed class RegisterIoCDependencyBattleMovementControls(WorldMovement movement) : ICommand
{
    public void Execute()
    {
        var operations = new ConditionalWeakTable<IGameItem, LongOperationCommands>();
        IoCRegistrar.Register(MovementDependencies.CreateOperation, args => args is [IGameItem item]
            ? operations.GetValue(item, actor => ScopedOperationCommands.Create(
                (active, undo) => movement.SetActive(actor, active, undo)))
            : throw new ArgumentException("A movement operation requires a game item."));
        IoCRegistrar.Register(MovementDependencies.StartCommand,
            args => Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, args).Start);
        IoCRegistrar.Register(MovementDependencies.StopCommand,
            args => Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, args).Stop);
        IoCRegistrar.Register(MovementDependencies.Start, args => Ioc.Resolve<ICommand>(MovementDependencies.StartCommand, args));
        IoCRegistrar.Register(MovementDependencies.Stop, args => Ioc.Resolve<ICommand>(MovementDependencies.StopCommand, args));
    }
}
