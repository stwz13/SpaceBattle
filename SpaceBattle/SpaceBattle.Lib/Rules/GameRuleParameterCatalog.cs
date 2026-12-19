using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class GameRuleParameterCatalog : IGameRuleValidation, IGameRuleInstallation
{
    private readonly IReadOnlyDictionary<string, IGameRuleParameter> _handlers;
    private readonly IReadOnlyDictionary<string, IRosterGameRuleParameter> _roster;
    private readonly IReadOnlyDictionary<string, IStartingGameRuleParameter> _starting;
    private readonly IGameObjectRuleSchema? _objects;

    public GameRuleParameterCatalog(IEnumerable<IGameRuleParameter> handlers, IGameObjectRuleSchema? objects)
    {
        _handlers = handlers.ToDictionary(handler => handler.Name, StringComparer.Ordinal);
        _roster = _handlers.Values.OfType<IRosterGameRuleParameter>().ToDictionary(rule => rule.Name, StringComparer.Ordinal);
        _starting = _handlers.Values.OfType<IStartingGameRuleParameter>().ToDictionary(rule => rule.Name, StringComparer.Ordinal);
        _objects = objects;
    }

    public GameRuleParameterCatalog(IEnumerable<IGameRuleParameter> handlers, GameObjectRuleSchema? objects = null)
        : this(handlers, (IGameObjectRuleSchema?)objects) { }

    public static GameRuleParameterCatalog Empty { get; } = new([], (IGameObjectRuleSchema?)null);

    public void Validate(IReadOnlyDictionary<string, JsonElement> parameters) =>
        Apply(parameters, static (rule, value) => rule.Validate(value),
            static (schema, name, value) => schema.Validate(name, value));

    private void Apply(IReadOnlyDictionary<string, JsonElement> parameters,
        Action<IGameRuleParameter, JsonElement> applyRule,
        Action<IGameObjectRuleSchema, string, JsonElement> applyField)
    {
        foreach (var (name, value) in parameters)
        {
            if (_handlers.TryGetValue(name, out var handler)) applyRule(handler, value);
            else if (_objects?.Supports(name) == true) applyField(_objects, name, value);
        }
    }

    void IGameRuleValidation.ValidateRoster(IReadOnlyDictionary<string, JsonElement> parameters, IReadOnlyList<string> participants)
    {
        foreach (var (name, value) in parameters)
            if (_roster.TryGetValue(name, out var rosterRule))
                rosterRule.ValidateRoster(value, participants);
    }

    void IGameRuleInstallation.Initialize(IReadOnlyDictionary<string, JsonElement> parameters, IReadOnlyList<string> participants)
    {
        foreach (var (name, value) in parameters)
            if (_starting.TryGetValue(name, out var startingRule))
                startingRule.Initialize(value, participants);
    }

    public void Install(IReadOnlyDictionary<string, JsonElement> parameters)
    {
        Validate(parameters);
        Apply(parameters, static (rule, value) => rule.Install(value),
            static (schema, name, value) => schema.Install(name, value));
    }
}
