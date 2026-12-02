namespace SpaceBattle.Lib;

public interface IGameSnapshotFormatWriter
{
    string Format { get; }
    string Write(IReadOnlyDictionary<string, object?> document);
}
