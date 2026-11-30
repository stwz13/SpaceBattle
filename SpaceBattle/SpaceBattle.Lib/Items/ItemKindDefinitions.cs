using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class ItemKindDefinitions(IReadOnlyDictionary<string, ItemKindDefinition> kinds) : IItemKindDefinitions
{
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "Config", "ItemKinds");

    public ItemKindDefinition? Find(string kind) => kinds.GetValueOrDefault(kind);

    public static IReadOnlyList<ItemKindDefinition> Load(string path, IValueCodec codec) =>
        Directory.EnumerateFiles(path, "*.json").Order(StringComparer.Ordinal).Select(file =>
        {
            var kind = Path.GetFileNameWithoutExtension(file);
            using var source = File.OpenRead(file);
            var fields = JsonSerializer.Deserialize<Dictionary<string, ItemKindPropertyDefinition>>(source, JsonSerializerOptions.Web)
                ?? throw new FormatException($"Expected a definition for item kind '{kind}'.");
            return new ItemKindDefinition(kind, fields, codec);
        }).ToArray();
}
