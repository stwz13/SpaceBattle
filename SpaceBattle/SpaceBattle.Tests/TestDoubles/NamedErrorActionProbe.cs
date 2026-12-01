using System.Collections.Concurrent;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class NamedErrorActionProbe(string name, Func<NamedErrorContext, bool> handle) : INamedErrorAction
{
    private readonly ConcurrentDictionary<FailureSite, TaskCompletionSource<NamedErrorContext>> _observed = new();
    public string Name => name;

    public Task<NamedErrorContext> Observed(FailureSite site) => Result(site).Task;

    public bool Handle(NamedErrorContext context)
    {
        Result(context.Site).TrySetResult(context);
        return handle(context);
    }

    private TaskCompletionSource<NamedErrorContext> Result(FailureSite site) => _observed.GetOrAdd(site,
        _ => new TaskCompletionSource<NamedErrorContext>(TaskCreationOptions.RunContinuationsAsynchronously));
}
