namespace SpaceBattle.Lib;

public sealed record GameRuleRuntimeState(GameActionRules? Rules, IReadOnlyList<string> Participants,
    IReadOnlyList<string> Packages);
