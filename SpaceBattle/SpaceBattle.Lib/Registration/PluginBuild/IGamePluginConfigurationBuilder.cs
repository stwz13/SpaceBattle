namespace SpaceBattle.Lib;

internal interface IGamePluginConfigurationBuilder
{
    GamePluginConfiguration Build(GamePluginPackage[] packages, GameRulePlan? plan, IGamePluginServices services,
        GamePluginPackage[] active, GameActionRules? rules, IReadOnlyList<string> participants);
}
