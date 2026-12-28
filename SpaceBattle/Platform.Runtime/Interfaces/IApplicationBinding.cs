namespace Platform.Runtime;

public interface IApplicationBinding : IExecutionRuntime, IRouteLookup<ICommandTarget>
{
    void RegisterPlacement(Func<IPlacementLease> acquire);
    int IRouteLookup<ICommandTarget>.Count => ThreadCount;
}
