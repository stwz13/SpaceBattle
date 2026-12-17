namespace SpaceBattle.Lib;

/// <summary>Looks up current, server-owned grants at execution time.</summary>
public sealed class DelegatedAccessRule(string gameId, IReadOnlyList<string> players,
    Func<long> step, Func<IGameItem, IEnumerable<AccessWindow>> grants) : IAuthorizationRule
{
    private readonly HashSet<string> _members = new(players, StringComparer.Ordinal);

    public AuthorizationDecision Evaluate(string subject, string action, IGameItem target)
    {
        if (!_members.Contains(subject)) return AuthorizationDecision.Deny;
        var now = step();
        var result = AuthorizationDecision.Abstain;
        foreach (var grant in grants(target))
        {
            if (grant.GameId != gameId || grant.Action != action || now < grant.From || now >= grant.Until ||
                !grant.Subjects.Contains(subject, StringComparer.Ordinal)) continue;
            if (grant.Decision == AuthorizationDecision.Abstain) continue;
            if (grant.Decision != AuthorizationDecision.Allow) return AuthorizationDecision.Deny;
            result = AuthorizationDecision.Allow;
        }
        return result;
    }
}
