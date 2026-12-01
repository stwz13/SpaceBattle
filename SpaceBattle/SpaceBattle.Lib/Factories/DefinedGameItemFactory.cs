namespace SpaceBattle.Lib;

internal sealed class DefinedGameItemFactory(IGameItemFactory inner, IItemKindDefinitions definitions) : IGameItemFactory
{
    public IGameItem Create() => inner.Create();

    public IGameItem Create(IEnumerable<KeyValuePair<string, object>> properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        var values = properties.ToArray();
        var kind = values.FirstOrDefault(property => property.Key == SerializationDependencies.KindProperty).Value as string;
        var definition = kind is null ? null : definitions.Find(kind);
        return inner.Create(definition is null ? values : definition.Apply(values));
    }
}
