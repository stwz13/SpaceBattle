using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class LiveRuleProposal(Guid revision, GameRulePlan plan)
{
    public Guid Revision { get; } = revision;
    public GameRulePlan Plan { get; } = plan;
    public HashSet<string> Confirmed { get; } = new(StringComparer.Ordinal);
}
