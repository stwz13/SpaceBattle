namespace Adapters.Execution;

public interface IOperationDeadline
{
    T Run<T>(TimeSpan limit, TimeProvider clock, Func<CancellationToken, T> prepare);
}
