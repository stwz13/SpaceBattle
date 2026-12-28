namespace Adapters.Execution;

internal sealed class ExecutionDeadline : IOperationDeadline
{
    public T Run<T>(TimeSpan limit, TimeProvider clock, Func<CancellationToken, T> prepare)
    {
        if (limit == TimeSpan.Zero) throw new OperationCanceledException();
        var started = clock.GetTimestamp();
        var source = new CancellationTokenSource(limit, clock);
        var token = source.Token;
        var worker = Task.Run(() => prepare(token), token);
        try
        {
            var result = worker.WaitAsync(token).GetAwaiter().GetResult();
            token.ThrowIfCancellationRequested();
            if (limit != Timeout.InfiniteTimeSpan && clock.GetElapsedTime(started) >= limit)
                throw new OperationCanceledException();
            return result;
        }
        finally
        {
            // A late worker still owns its token, but never receives the live journal.
            _ = worker.ContinueWith(completed =>
            {
                _ = completed.Exception;
                source.Dispose();
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }
}
