namespace SpaceBattle.Lib;

public sealed record GameRulesInput(IReadOnlyDictionary<string, string[]> Actions,
    IReadOnlyDictionary<string, object?> Parameters)
{
    public IReadOnlyList<string> Plugins { get; init; } = [];
    public IReadOnlyList<string>? AvailableActions { get; init; }
}
