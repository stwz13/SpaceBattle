namespace SpaceBattle.Lib;

public sealed record GameSnapshotInput(string GameId, IReadOnlyList<GameItemInput> Items,
    IReadOnlyList<object?> Commands, IReadOnlyDictionary<string, object?>? Extensions);
