namespace SpaceBattle.Lib;

/// <summary>Creates rules in the current game scope, including on restore.</summary>
public interface IGameAccessRules
{
    IEnumerable<IAuthorizationRule> Create(string gameId, IReadOnlyList<string> participants);
}
