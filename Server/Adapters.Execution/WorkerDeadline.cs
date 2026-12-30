namespace Adapters.Execution;

/// <summary>Run on the selected worker. Late candidates cannot be published.</summary>
public sealed class WorkerDeadline : IOperationDeadline
{
    public T Run<T>(TimeSpan limit, TimeProvider clock, Func<CancellationToken, T> prepare)
    {
        if (limit == TimeSpan.Zero) throw new OperationCanceledException();
        var start = clock.GetTimestamp();
        using var source = new CancellationTokenSource(limit, clock);
        source.Token.ThrowIfCancellationRequested();
        var result = prepare(source.Token);
        source.Token.ThrowIfCancellationRequested();
        if (limit != Timeout.InfiniteTimeSpan && clock.GetElapsedTime(start) >= limit)
            throw new OperationCanceledException();
        return result;
    }
}
