namespace SpaceBattle.Lib;

public sealed record GameRulesInput(IReadOnlyDictionary<string, string[]> Actions,
    IReadOnlyDictionary<string, object?> Parameters);
