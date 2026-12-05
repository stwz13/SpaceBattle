namespace SpaceBattle.Lib;

public sealed class GameRulePlan
{
    internal GameRulePlan(GameActionRules rules, GamePluginPackage[] packages,
        IReadOnlyDictionary<string, IReadOnlyList<string>> actions, IReadOnlySet<string>? availableActions,
        bool usePluginActions = false)
    {
        Rules = rules;
        Packages = packages;
        Actions = actions;
        AvailableActions = availableActions;
        UsePluginActions = usePluginActions;
    }

    public GameActionRules Rules { get; }
    internal bool UsePluginActions { get; }
    internal bool ControlsTick => Packages.Any(package => package.Tick is not null);
    internal GamePluginPackage[] Packages { get; }
    internal IReadOnlyDictionary<string, IReadOnlyList<string>> Actions { get; }
    internal IReadOnlySet<string>? AvailableActions { get; }
}
