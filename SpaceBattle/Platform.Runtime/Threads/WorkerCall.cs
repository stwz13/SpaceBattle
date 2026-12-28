namespace Platform.Runtime;

internal sealed class WorkerCall<T>(Func<T> operation, CancellationToken cancellation, object owner) : IApplicationWork
{
    public object Owner => owner;
    private readonly TaskCompletionSource<T> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task<T> Result => _result.Task;
    public void Execute()
    {
        if (cancellation.IsCancellationRequested) _result.SetCanceled(cancellation);
        else
        {
            try { _result.SetResult(operation()); }
            catch (Exception error) { _result.SetException(error); }
        }
    }
}
