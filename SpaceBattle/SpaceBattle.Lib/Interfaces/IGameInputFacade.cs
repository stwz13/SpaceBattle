namespace SpaceBattle.Lib;

public interface IGameInputFacade
{
    bool Supports(string format);
    IReadOnlyDictionary<string, object?> ReadDocument(string content, string? format = null);
    GameRulesInput ReadRules(string content, string? format = null);
    GameItemInput ReadItem(string content, string? format = null);
    IReadOnlyDictionary<string, ItemFieldInput> ReadItemKind(string content, string? format = null);
    GameSnapshotInput ReadSnapshot(string content);
}
