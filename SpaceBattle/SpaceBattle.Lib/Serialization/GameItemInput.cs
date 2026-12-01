namespace SpaceBattle.Lib;

public sealed record GameItemInput(string Id, string Kind, IReadOnlyDictionary<string, object?> Properties);
