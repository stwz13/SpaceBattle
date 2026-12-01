namespace SpaceBattle.Lib;

internal sealed class ItemKindDefinitions(IReadOnlyDictionary<string, ItemKindDefinition> kinds) : IItemKindDefinitions
{
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "Config", "ItemKinds");

    public ItemKindDefinition? Find(string kind) => kinds.GetValueOrDefault(kind);

    public static IReadOnlyDictionary<string, ItemKindDefinition> LoadCatalog(string? path, IValueCodec codec, IGameInputFacade input)
    {
        var definitions = Load(DefaultPath, codec, GameInputFacade.Default);
        if (path is not null)
        {
            foreach (var (kind, definition) in Load(path, codec, input))
                definitions[kind] = definition;
        }
        return definitions;
    }

    private static Dictionary<string, ItemKindDefinition> Load(string path, IValueCodec codec, IGameInputFacade input) =>
        Directory.EnumerateFiles(path).Where(file => input.Supports(GameInputFile.Format(file))).Order(StringComparer.Ordinal).Select(file =>
        {
            var kind = Path.GetFileNameWithoutExtension(file);
            IReadOnlyDictionary<string, ItemFieldInput> fields;
            try { fields = input.ReadItemKind(File.ReadAllText(file), GameInputFile.Format(file)); }
            catch (FormatException error) { throw new FormatException($"Expected a definition for item kind '{kind}'.", error); }
            return new ItemKindDefinition(kind, fields, codec);
        }).ToDictionary(definition => definition.Kind, StringComparer.Ordinal);
}
