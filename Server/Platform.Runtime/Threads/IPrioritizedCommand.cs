namespace Platform.Runtime;

public interface IPrioritizedCommand : ICommand { int Priority { get; } }
