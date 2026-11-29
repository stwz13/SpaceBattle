using System.Runtime.CompilerServices;

namespace SpaceBattle.Lib;

internal sealed class MovementOperationControl(ConditionalWeakTable<IGameItem, LongOperationCommands> operations)
    : IMovementOperationControl
{
    private readonly ConditionalWeakTable<IGameItem, LongOperationCommands> _operations =
        operations ?? throw new ArgumentNullException(nameof(operations));

    public void Stop(IGameItem item)
    {
        if (_operations.TryGetValue(item, out var operation)) operation.Stop.Execute();
    }

    public void StopAll()
    {
        foreach (var operation in _operations) operation.Value.Stop.Execute();
    }
}
