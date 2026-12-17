using SpaceBattle.Lib;

namespace Platform.Runtime;

internal sealed class DispatchCommand(Func<Task> start) : ICommand
{
    public void Execute() => _ = start();
}
