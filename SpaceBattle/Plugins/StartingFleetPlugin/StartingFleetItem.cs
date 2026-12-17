namespace SpaceBattle.Lib;

public sealed record StartingFleetItem(string Kind, string Id, IReadOnlyDictionary<string, object> Properties);
