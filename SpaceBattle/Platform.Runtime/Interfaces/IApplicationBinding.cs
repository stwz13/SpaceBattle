namespace Platform.Runtime;

public interface IApplicationBinding : IExecutionRuntime, IRouteLookup<ICommandTarget>
{
    int IRouteLookup<ICommandTarget>.Count => ThreadCount;
}
