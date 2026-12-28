namespace Platform.Runtime;

public sealed class PrioritizedCommand(ICommand command, int priority) : IPrioritizedCommand
{
    public int Priority { get; } = priority;
    public void Execute() => command.Execute();
}
