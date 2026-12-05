namespace SpaceBattle.Lib;

internal sealed class GamePluginMacroComposition
{
    private readonly Dictionary<string, GamePluginMacro> _macros = new(StringComparer.Ordinal);
    private readonly IReadOnlyDictionary<string, string[]> _steps;

    public GamePluginMacroComposition(IEnumerable<GamePluginPackage> composition)
    {
        var packages = composition.ToArray();
        foreach (var package in packages)
        {
            foreach (var (key, macro) in package.Macros)
            {
                if (!_macros.TryAdd(key, macro))
                    throw new InvalidOperationException($"More than one plugin owns open macro '{key}'.");
            }
        }

        foreach (var package in packages)
        {
            foreach (var required in package.RequiredCommands)
                Validate(package.Name, new GamePluginPackage.MacroStep(required, required.Key));
        }

        _steps = packages.SelectMany(package => package.MacroSteps.Select(step => Validate(package.Name, step)))
            .GroupBy(step => step.Macro.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => Order(group.ToArray()), StringComparer.Ordinal);
    }

    public void Register(Func<string, object[], ICommand> resolve)
    {
        foreach (var (key, macro) in _macros)
        {
            IoCRegistrar.Register(key, args => macro.Accepts(args)
                ? new MacroCommand((_steps.GetValueOrDefault(key) ?? []).Select(step => (ICommand)new CallbackCommand(
                    () => resolve(step, args).Execute())).ToArray())
                : throw new ArgumentException($"Arguments do not match open macro '{key}'."));
        }
    }

    private static string[] Order(GamePluginPackage.MacroStep[] steps)
    {
        var order = steps.Select(step => step.Command).Distinct(StringComparer.Ordinal).ToArray();
        var dependencies = order.ToDictionary(key => key, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var step in steps)
        {
            if (step.After is { } after) AddEdge(after, step.Command);
            if (step.Before is { } before) AddEdge(step.Command, before);
        }
        var result = new List<string>();
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var step in order) Visit(step);
        return result.ToArray();

        void AddEdge(string first, string second)
        {
            if (!dependencies.ContainsKey(first) || !dependencies.TryGetValue(second, out var prerequisites))
                throw new InvalidOperationException($"Unknown macro ordering constraint '{first}' before '{second}'.");
            prerequisites.Add(first);
        }

        void Visit(string step)
        {
            if (visited.Contains(step)) return;
            if (!visiting.Add(step))
                throw new InvalidOperationException($"Cyclic macro ordering dependencies involving '{step}'.");
            foreach (var required in dependencies[step]) Visit(required);
            visiting.Remove(step);
            visited.Add(step);
            result.Add(step);
        }
    }

    private GamePluginPackage.MacroStep Validate(string package, GamePluginPackage.MacroStep step)
    {
        if (!_macros.TryGetValue(step.Macro.Key, out var macro))
            throw new InvalidOperationException($"Game plugin '{package}' targets unknown open macro '{step.Macro.Key}'.");
        if (!macro.ArgumentTypes.SequenceEqual(step.Macro.ArgumentTypes))
            throw new InvalidOperationException($"Game plugin '{package}' requires a different argument contract for open macro '{step.Macro.Key}'.");
        return step;
    }
}
