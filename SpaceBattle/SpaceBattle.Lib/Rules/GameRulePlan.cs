namespace SpaceBattle.Lib;

public sealed class GameRulePlan
{
    internal GameRulePlan(GameActionRules rules, GamePluginPackage[] packages,
        IReadOnlyDictionary<string, IReadOnlyList<string>> actions, IReadOnlySet<string> availableActions)
    {
        Rules = rules;
        Packages = packages;
        Actions = actions;
        AvailableActions = availableActions;
    }

    public GameActionRules Rules { get; }
    internal GamePluginRuleContext Context { get; init; } = GamePluginRuleContext.Empty;
    internal GamePluginPackage[] Packages { get; }
    internal IReadOnlyDictionary<string, IReadOnlyList<string>> Actions { get; }
    internal IReadOnlySet<string> AvailableActions { get; }
}
