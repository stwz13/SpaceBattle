namespace SpaceBattle.Lib;

public sealed record BattleObservedItem(string Id, string Kind, string? Owner, IReadOnlyList<int>? Position,
    int? Direction, bool Destroyed);
