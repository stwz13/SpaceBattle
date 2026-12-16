namespace SpaceBattle.Lib;

public interface ISnapshotSetFormat
{
    string Encode(IReadOnlyDictionary<string, string> snapshots);
    IReadOnlyDictionary<string, string> Decode(string document);
}
