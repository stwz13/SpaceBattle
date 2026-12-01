namespace SpaceBattle.Lib;

internal sealed class ItemKindDefinitions(IReadOnlyDictionary<string, ItemKindDefinition> kinds) : IItemKindDefinitions
{
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "Config", "ItemKinds");

    public ItemKindDefinition? Find(string kind) => kinds.GetValueOrDefault(kind);

    public static IReadOnlyList<ItemKindDefinition> Load(string path, IValueCodec codec, IGameInputFacade input) =>
        Directory.EnumerateFiles(path).Where(file => input.Supports(GameInputFile.Format(file))).Order(StringComparer.Ordinal).Select(file =>
        {
            var kind = Path.GetFileNameWithoutExtension(file);
            IReadOnlyDictionary<string, ItemFieldInput> fields;
            try { fields = input.ReadItemKind(File.ReadAllText(file), GameInputFile.Format(file)); }
            catch (FormatException error) { throw new FormatException($"Expected a definition for item kind '{kind}'.", error); }
            return new ItemKindDefinition(kind, fields, codec);
        }).ToArray();
}
