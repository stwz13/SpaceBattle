namespace SpaceBattle.Lib;

/// <summary>Grant or denial for a subject set. The end step is exclusive.</summary>
public sealed record AccessWindow(string GameId, string Action, IReadOnlyCollection<string> Subjects,
    long From, long Until, AuthorizationDecision Decision);
