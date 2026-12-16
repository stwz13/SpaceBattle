using System.Text.Json;

namespace SpaceBattle.Lib;

public static class GamePluginParameters
{
    public static T? ReadParameter<T>(this IGamePluginServices services, IGameParameterReader<T> parameter,
        Func<T?> fallback)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(parameter);
        ArgumentNullException.ThrowIfNull(fallback);
        var values = services.Resolve<IReadOnlyDictionary<string, JsonElement>>(RegisterIoCDependencyRuleCommand.RuleValuesDependency);
        return values.TryGetValue(parameter.Name, out var value) ? parameter.ReadValue(value) : fallback();
    }
}
