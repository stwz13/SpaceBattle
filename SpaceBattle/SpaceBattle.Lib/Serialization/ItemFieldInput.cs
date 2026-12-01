namespace SpaceBattle.Lib;

public sealed record ItemFieldInput(object? Default, bool Required, bool Snapshot, int? Minimum);
