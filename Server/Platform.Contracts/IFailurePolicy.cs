namespace Platform.Contracts;

public interface IFailurePolicy
{
    Failure Failure { get; }
    /// <summary>Must be deterministic for a recorded request, including during recovery.</summary>
    bool RequiresQuarantine(Request request);
}
