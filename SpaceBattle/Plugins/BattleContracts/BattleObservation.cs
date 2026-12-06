namespace SpaceBattle.Lib;

public sealed record BattleObservation(BattleOutcome? Progress, IReadOnlyList<BattleObservedItem> Items, bool Archived = false);
