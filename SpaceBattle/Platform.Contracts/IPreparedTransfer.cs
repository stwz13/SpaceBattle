namespace Platform.Contracts;

/// <summary>Abort may only discard an inactive preparation. Repeating it after commit is harmless.</summary>
public interface IPreparedTransfer
{
    bool IsCommitted { get; }
    void Abort();
}
