namespace SpaceBattle.Lib;

/// <summary>Expands one named section into parameters before validation and agreement.</summary>
public interface IGameRuleSection
{
    string Name { get; }
    IReadOnlyDictionary<string, object?> Expand(object? value);
}
