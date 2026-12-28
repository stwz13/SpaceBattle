namespace SpaceBattle.Lib;

/// <summary>The same preparation must be retried. Neither rollback nor a new transfer is safe.</summary>
public sealed class TransferOutcomeUnknownException()
    : UncertainCommitException("The commit outcome is unknown. Retry the transfer to the same destination.");
