using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class GameRuleParameterCatalog(IEnumerable<IGameRuleParameter> handlers, IGameObjectRuleSchema? objects)
    : IGameRuleValidation, IGameRuleInstallation
{
    public GameRuleParameterCatalog(IEnumerable<IGameRuleParameter> handlers, GameObjectRuleSchema? objects = null)
        : this(handlers, (IGameObjectRuleSchema?)objects) { }

    private readonly IReadOnlyDictionary<string, IGameRuleParameter> _handlers =
        handlers.ToDictionary(handler => handler.Name, StringComparer.Ordinal);

    public static GameRuleParameterCatalog Empty { get; } = new([], (IGameObjectRuleSchema?)null);

    public void Validate(IReadOnlyDictionary<string, JsonElement> parameters)
    {
        foreach (var (name, value) in parameters)
        {
            if (_handlers.TryGetValue(name, out var handler)) handler.Validate(value);
            else if (objects?.Supports(name) == true) objects.Validate(name, value);
        }
    }

    void IGameRuleValidation.ValidateRoster(IReadOnlyDictionary<string, JsonElement> parameters, IReadOnlyList<string> participants)
    {
        foreach (var (name, value) in parameters)
            if (_handlers.TryGetValue(name, out var handler) && handler is IRosterGameRuleParameter rosterRule)
                rosterRule.ValidateRoster(value, participants);
    }

    void IGameRuleInstallation.Initialize(IReadOnlyDictionary<string, JsonElement> parameters, IReadOnlyList<string> participants)
    {
        foreach (var (name, value) in parameters)
            if (_handlers.TryGetValue(name, out var handler) && handler is IStartingGameRuleParameter startingRule)
                startingRule.Initialize(value, participants);
    }

    public void Install(IReadOnlyDictionary<string, JsonElement> parameters)
    {
        Validate(parameters);
        foreach (var (name, value) in parameters)
        {
            if (_handlers.TryGetValue(name, out var handler)) handler.Install(value);
            else if (objects?.Supports(name) == true) objects.Install(name, value);
        }
    }
}
