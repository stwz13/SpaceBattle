using App;

namespace SpaceBattle.Lib;

public class IoCItemSchema : IItemSchema
{
    public IEnumerable<string> PropertiesOf(string kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        if (RegisterIoCDependencyItemKindDefinitions.FindInScope(kind) is { } definition)
            return Ioc.Resolve<IEnumerable<string>>(SerializationDependencies.Schema(kind))
                .Concat(definition.SnapshotProperties).Distinct(StringComparer.Ordinal);
        return Ioc.Resolve<IEnumerable<string>>(SerializationDependencies.Schema(kind));
    }
}
