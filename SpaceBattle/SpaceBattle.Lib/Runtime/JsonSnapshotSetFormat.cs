using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class JsonSnapshotSetFormat : ISnapshotSetFormat
{
    public string Encode(IReadOnlyDictionary<string, string> snapshots) => JsonSerializer.Serialize(snapshots);

    public IReadOnlyDictionary<string, string> Decode(string document) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(document)
            ?? throw new FormatException("Invalid snapshot store.");
}
