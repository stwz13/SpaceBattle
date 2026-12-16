namespace SpaceBattle.Lib;

public sealed record GameRuleLimits(int Plugins = 16, int Actions = 64, int AvailableActions = 64, int Steps = 16)
    : IGameRuleCheck
{
    public void Validate(GameActionRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.Plugins.Count > Plugins || rules.Actions.Count > Actions || rules.AvailableActions?.Count > AvailableActions
            || rules.Actions.Values.Any(steps => steps.Count > Steps))
            throw new ArgumentException("The game rules exceed the supported command or plugin limits.");
    }

    public GameRuleLimits Checked()
    {
        if (Plugins < 1 || Actions < 1 || AvailableActions < 1 || Steps < 1)
            throw new ArgumentOutOfRangeException(nameof(GameRuleLimits), "Rule limits must be positive.");
        return this;
    }
}
