namespace SpaceBattle.Lib;

/// <summary>Converts a versioned rule document to standard actions, parameters and package selection.</summary>
public interface IGameRulesSchema
{
    int Version { get; }
    IReadOnlyDictionary<string, object?> Normalize(IReadOnlyDictionary<string, object?> document);
}
