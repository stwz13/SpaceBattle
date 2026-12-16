namespace SpaceBattle.Lib;

/// <summary>Checks an immutable roster and confirmations for the current revision only.</summary>
public interface IRuleConfirmationPolicy
{
    bool IsApproved(IReadOnlyList<string> participants, IReadOnlySet<string> confirmed);
}
