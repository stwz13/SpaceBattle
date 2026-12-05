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
        var packages = rules.Plugins.Select(plugins.Load).ToArray();
        ValidatePackages(packages, rules);
        if (rules.AvailableActions is null && rules.Plugins.Count == 0
            && (rules.Actions.Count == 0 || allowLegacyActions))
            return new GameRulePlan(rules, packages, rules.Actions, null);

        var actions = packages.SelectMany(package => package.Actions).ToDictionary(action => action.Name, StringComparer.Ordinal);
        var stepsInLibrary = _stock.Values.SelectMany(action => action.AllowedSteps)
            .Select(RegisterIoCDependencyRuleCommand.Key).Concat(packages.SelectMany(package => package.Commands.Keys))
            .ToHashSet(StringComparer.Ordinal);
        var configured = actions.ToDictionary(pair => pair.Key, pair => pair.Value.DefaultSteps, StringComparer.Ordinal);
        foreach (var (name, steps) in configured) ValidateSteps(name, steps, stepsInLibrary);
        foreach (var (name, steps) in rules.Actions)
        {
            ValidateAction(name, steps, actions);
            ValidateSteps(name, steps, stepsInLibrary);
            configured[name] = steps;
        }
        var available = (rules.AvailableActions ?? _stock.Keys.ToArray()).ToHashSet(StringComparer.Ordinal);
        if (available.Any(action => !_stock.ContainsKey(action) && !actions.ContainsKey(action)))
            throw new ArgumentException("The game makes an unpublished action available.");
        return new GameRulePlan(rules, packages, configured, available);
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
        Unique(packages.SelectMany(package => package.ItemKinds.Select(kind => kind.Name)), "item kind");
        Unique(packages.SelectMany(package => package.Commands.Keys), "command");
        Unique(packages.SelectMany(package => package.Services.Keys), "service");
        Unique(_stock.Keys.Concat(packages.SelectMany(package => package.Actions.Select(action => action.Name))), "action");
        var battleRules = packages.SelectMany(package => package.Rules).ToArray();
        Unique(battleRules.Select(rule => rule.Name), "battle rule");
        if (packages.Count(package => package.TickPhases is not null) > 1)
            throw new ArgumentException("Only one selected plugin can replace the tick phase order.");
        foreach (var rule in battleRules)
            rule.Validate(rules.Parameters.TryGetValue(rule.Name, out var settings) ? settings : rule.Defaults);
    }

    private static void Unique(IEnumerable<string> names, string category)
    {
        var conflict = names.GroupBy(name => name, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1);
        if (conflict is not null) throw new ArgumentException($"More than one declaration for {category} '{conflict.Key}'.");
    }
}
