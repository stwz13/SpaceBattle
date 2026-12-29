using Platform.Contracts;

namespace Adapters.Execution;

internal sealed class FailurePolicies
{
    private readonly Dictionary<Failure, Func<Request, bool>> _quarantine = new()
    {
        [Failure.InvalidInput] = Continue,
        [Failure.Forbidden] = Continue,
        [Failure.UnknownCommand] = Continue,
        [Failure.Conflict] = Continue,
        [Failure.Overloaded] = Continue,
        [Failure.Canceled] = Quarantine,
        [Failure.Internal] = Quarantine
    };

    public FailurePolicies(IEnumerable<IFailurePolicy> policies)
    {
        foreach (var (failure, policy) in policies.ToDictionary(p => p.Failure))
            _quarantine[failure] = policy.RequiresQuarantine;
    }

    public bool Supports(Failure failure) => _quarantine.ContainsKey(failure);
    public bool RequiresQuarantine(Failure failure, Request request) =>
        _quarantine.TryGetValue(failure, out var decide) && decide(request);

    private static bool Continue(Request _) => false;
    private static bool Quarantine(Request _) => true;
}
