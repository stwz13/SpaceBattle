namespace SpaceBattle.Lib;

public sealed class UnanimousRuleConfirmation : IRuleConfirmationPolicy
{
    public bool IsApproved(IReadOnlyList<string> participants, IReadOnlySet<string> confirmed) =>
        participants.All(confirmed.Contains);
}
