namespace SpaceBattle.Lib;

public sealed class GameRuleLibrary(IGamePluginCatalog plugins,
    IEnumerable<GamePluginAction> stockActions, bool allowLegacyActions = false)
{
    private readonly Dictionary<string, GamePluginAction> _stock = stockActions
        .ToDictionary(action => action.Name, StringComparer.Ordinal);

    public IReadOnlyCollection<GamePluginAction> StockActions => _stock.Values;

    public GameRulePlan Prepare(GameActionRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.Plugins.Count > 16 || rules.Actions.Count > 64 || rules.AvailableActions?.Count > 64
            || rules.Actions.Values.Any(steps => steps.Count > 16))
            throw new ArgumentException("The game rules exceed the supported command or plugin limits.");
        var packages = GamePluginCompatibility.Order(rules.Plugins.Select(plugins.Load));
        ValidatePackages(packages, rules);
        if (rules.AvailableActions is null && rules.Plugins.Count == 0
            && (rules.Actions.Count == 0 || allowLegacyActions))
            return new GameRulePlan(rules, packages, rules.Actions, null);

        var actions = packages.SelectMany(package => package.Actions).ToDictionary(action => action.Name, StringComparer.Ordinal);
        var commands = packages.SelectMany(package => package.CommandKeys).ToArray();
        var usePluginActions = _stock.Count == 0 || packages.Any(package => package.Tick is not null);
        var legacySteps = usePluginActions ? Enumerable.Empty<string>() : _stock.Values.SelectMany(action => action.AllowedSteps);
        var stepsInLibrary = legacySteps.Concat(commands).Select(RegisterIoCDependencyRuleCommand.Key)
            .Concat(commands).ToHashSet(StringComparer.Ordinal);
        var configured = actions.ToDictionary(pair => pair.Key, pair => pair.Value.DefaultSteps, StringComparer.Ordinal);
        foreach (var (name, steps) in configured) ValidateSteps(name, steps, stepsInLibrary);
        foreach (var (name, steps) in rules.Actions)
        {
            ValidateAction(name, steps, actions);
            ValidateSteps(name, steps, stepsInLibrary);
            configured[name] = steps;
        }
        var defaults = usePluginActions ? actions.Keys : (IEnumerable<string>)_stock.Keys;
        var available = (rules.AvailableActions ?? defaults.ToArray()).ToHashSet(StringComparer.Ordinal);
        if (available.Any(action => !_stock.ContainsKey(action) && !actions.ContainsKey(action)))
            throw new ArgumentException("The game makes an unpublished action available.");
        return new GameRulePlan(rules, packages, configured, available, usePluginActions);
    }

    private static void ValidateSteps(string action, IReadOnlyList<string> steps, IReadOnlySet<string> registered)
    {
        if (steps.Any(step => !registered.Contains(RegisterIoCDependencyRuleCommand.Key(step))))
            throw new ArgumentException($"Action '{action}' refers to an unpublished step.");
    }

    private void ValidateAction(string name, IReadOnlyList<string> steps, IReadOnlyDictionary<string, GamePluginAction> actions)
    {
        var action = actions.GetValueOrDefault(name) ?? _stock.GetValueOrDefault(name);
        if (action?.Accepts(steps) == true) return;
        throw new ArgumentException($"The composition of action '{name}' is not published by the server.");
    }

    private void ValidatePackages(GamePluginPackage[] packages, GameActionRules rules)
    {
        GamePluginCompatibility.ValidateKeys(packages, [], [], packages.Any(package => package.Tick is not null) ? [] : _stock.Keys);
        var ownsTick = packages.Any(package => package.Tick is not null);
        if (ownsTick) _ = new GamePluginMacroComposition(packages);
        var battleRules = packages.SelectMany(package => package.Rules).ToArray();
        if (packages.Count(package => package.TickPhases is not null) > 1)
            throw new ArgumentException("Only one selected plugin can replace the tick phase order.");
        if (packages.Count(package => package.Tick is not null) > 1
            || (packages.Any(package => package.Tick is not null) && packages.Any(package => package.TickPhases is not null)))
            throw new ArgumentException("Only one selected plugin can define the repeated tick.");
        foreach (var rule in battleRules)
            if (rules.Parameters.TryGetValue(rule.Name, out var settings)) rule.Validate(settings);
    }
}
