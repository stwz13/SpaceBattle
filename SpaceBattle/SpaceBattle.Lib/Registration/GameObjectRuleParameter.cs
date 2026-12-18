using App;
using System.Text.Json;

namespace SpaceBattle.Lib;

public class GameObjectRuleParameter<TSettings> : GameClassParameter<TSettings>
{
    public GameObjectRuleParameter(string kind, Func<JsonElement, TSettings> read,
        params GameObjectRuleProperty<TSettings>[] properties)
        : this(GameRuleParameterNames.ForObject(kind), kind, read, properties, isDefault: false) { }

    /// <summary>A default supplied by the module. Explicit per-kind settings take precedence.</summary>
    protected GameObjectRuleParameter(string name, string kind, Func<JsonElement, TSettings> read,
        GameObjectRuleProperty<TSettings>[] properties)
        : this(name, kind, read, properties, isDefault: true) { }

    private GameObjectRuleParameter(string name, string kind, Func<JsonElement, TSettings> read,
        GameObjectRuleProperty<TSettings>[] properties, bool isDefault)
        : base(name, read, Bind(kind, properties, isDefault)) { }

    private static Action<TSettings> Bind(string kind, GameObjectRuleProperty<TSettings>[] properties, bool isDefault)
    {
        ArgumentNullException.ThrowIfNull(properties);
        var bindings = properties.ToArray();
        return settings =>
        {
            var scope = Ioc.Resolve<GameObjectRuleBindings>(GameObjectRuleBindings.Dependency);
            foreach (var binding in bindings)
                binding.Bind(scope, kind, settings, isDefault);
        };
    }
}
