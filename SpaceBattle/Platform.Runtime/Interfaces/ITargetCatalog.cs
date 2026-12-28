namespace Platform.Runtime;

public interface ITargetCatalog
{
    int ThreadCount { get; }
    IReadOnlyList<(string Id, ICommandTarget Thread, Task? Completion)> Targets { get; }
}
