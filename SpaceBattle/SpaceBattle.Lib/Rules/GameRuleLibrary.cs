namespace SpaceBattle.Lib;

public sealed class GameRuleLibrary(IGamePluginCatalog plugins)
{
    private readonly IGamePluginCatalog _plugins = plugins ?? throw new ArgumentNullException(nameof(plugins));

    public GameRulePlan Prepare(GameActionRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.Actions.Count > 64 || rules.AvailableActions?.Count > 64
            || rules.Actions.Values.Any(steps => steps.Count > 16))
            throw new ArgumentException("The game rules exceed the supported command or plugin limits.");

        var (packages, context) = Compose(rules.Plugins);
        foreach (var rule in packages.SelectMany(package => package.Rules))
            rule.ValidateProposal(rules.Parameters.GetValueOrDefault(rule.Name), context);

        var actions = packages.SelectMany(package => package.Actions).ToDictionary(action => action.Name, StringComparer.Ordinal);
        var configured = actions.ToDictionary(pair => pair.Key, pair => pair.Value.DefaultSteps, StringComparer.Ordinal);
        var stepsInLibrary = packages.SelectMany(package => package.CommandKeys)
            .SelectMany(key => new[] { key, RegisterIoCDependencyRuleCommand.Key(key) }).ToHashSet(StringComparer.Ordinal);
        foreach (var (name, steps) in rules.Actions)
        {
            if (!actions.TryGetValue(name, out var action) || !action.Accepts(steps))
                throw new ArgumentException($"The composition of action '{name}' is not published by the server.");
            configured[name] = steps;
        }
        var publishedSteps = actions.Values.SelectMany(action => action.DefaultSteps).Concat(configured.Values.SelectMany(steps => steps));
        if (publishedSteps.Any(step => !stepsInLibrary.Contains(RegisterIoCDependencyRuleCommand.Key(step))))
            throw new ArgumentException("The game action refers to an unpublished step.");

        var available = (rules.AvailableActions ?? actions.Keys.ToArray()).ToHashSet(StringComparer.Ordinal);
        if (available.Any(action => !actions.ContainsKey(action)))
            throw new ArgumentException("The game makes an unpublished action available.");
        return new GameRulePlan(rules, packages, configured, available) { Context = context };
    }

    public IReadOnlyList<GamePluginRuleDescription> Describe(GameActionRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var (packages, context) = Compose(rules.Plugins);
        return packages.SelectMany(package => package.Rules)
            .Select(rule => rule.Description(context, rules.Parameters.GetValueOrDefault(rule.Name, rule.Defaults))).ToArray();
    }

    private (GamePluginPackage[] Packages, GamePluginRuleContext Context) Compose(IReadOnlyList<string> names)
    {
        if (names.Count > 16) throw new ArgumentException("A game may select at most 16 plugins.");
        var packages = GamePluginCompatibility.Order(names.Select(_plugins.Load));
        var context = new GamePluginRuleContext(packages);
        GamePluginCompatibility.ValidateKeys(packages, []);
        if (packages.Count(package => package.Tick is not null) > 1)
            throw new ArgumentException("Only one selected plugin can define the repeated tick.");
        _ = new GamePluginMacroComposition(packages);
        return (packages, context);
    }
}
