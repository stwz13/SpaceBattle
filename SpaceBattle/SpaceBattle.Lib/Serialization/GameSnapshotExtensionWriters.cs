using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class GameSnapshotExtensionWriters
{
    private readonly Dictionary<string, Func<JsonNode?>> _writers = new(StringComparer.Ordinal);

    public void Add(string name, Func<JsonNode?> capture) => _writers.Add(name, capture);

    public JsonObject Capture()
    {
        var extensions = new JsonObject();
        foreach (var (name, capture) in _writers)
        {
            if (capture() is { } section)
                extensions.Add(name, section.DeepClone());
        }
        return extensions;
    }
}
