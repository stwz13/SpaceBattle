namespace SpaceBattle.Lib;

internal sealed class GamePluginMacroComposition
{
    private readonly Dictionary<string, GamePluginMacro> _macros = new(StringComparer.Ordinal);
    private readonly ILookup<string, string> _steps;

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

        _steps = packages.SelectMany(package => package.MacroSteps.Select(step => Validate(package.Name, step)))
            .Select(step => (Macro: step.Macro.Key, step.Command)).Distinct()
            .ToLookup(step => step.Macro, step => step.Command, StringComparer.Ordinal);
    }

    public void Register(Func<string, object[], ICommand> resolve)
    {
        foreach (var (key, macro) in _macros)
        {
            IoCRegistrar.Register(key, args => macro.Accepts(args)
                ? new MacroCommand(_steps[key].Select(step => (ICommand)new CallbackCommand(
                    () => resolve(step, args).Execute())).ToArray())
                : throw new ArgumentException($"Arguments do not match open macro '{key}'."));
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
