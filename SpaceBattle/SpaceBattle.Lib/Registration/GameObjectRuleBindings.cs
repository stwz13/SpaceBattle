using App;

namespace SpaceBattle.Lib;

internal sealed class GameObjectRuleBindings
{
    public const string Dependency = "GameRules.ObjectBindings";
    private readonly Dictionary<string, PropertyRules> _properties = new(StringComparer.Ordinal);

    public void Add(string key, string kind, Func<IGameItem, object> value, bool isDefault)
    {
        if (!_properties.TryGetValue(key, out var rules))
        {
            rules = new PropertyRules();
            _properties.Add(key, rules);
            var parent = new GameScope(Ioc.Resolve<object>("IoC.Scope.Parent"));
            IoCRegistrar.Register(key, args =>
            {
                if (args is not [IGameItem item]) throw new ArgumentException("The adapter expects one game item.");
                return rules.Read(item, () => ScopeExecution.InScope(parent, () => Ioc.Resolve<object>(key, args)));
            });
        }

        rules.Add(kind, value, isDefault);
    }

    private sealed class PropertyRules
    {
        private readonly GamePropertyBindingBuilder _builder = new();

        private Func<string, Func<IGameItem, object>?> _select = _ => null;

        public void Add(string kind, Func<IGameItem, object> value, bool isDefault)
        {
            _builder.Add(kind, value, isDefault);
            _select = _builder.Build();
        }

        public object Read(IGameItem item, Func<object> fallback) =>
            _select(ReadKind(item)) is { } read ? read(item) : fallback();

        private static string ReadKind(IGameItem item)
        {
            try { return item.GetProperty(SerializationDependencies.KindProperty) as string ?? string.Empty; }
            catch (KeyNotFoundException) { return string.Empty; }
        }
    }
}
