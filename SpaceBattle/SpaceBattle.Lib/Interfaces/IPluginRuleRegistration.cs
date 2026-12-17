namespace SpaceBattle.Lib;

public interface IPluginRuleRegistration
{
    void RegisterRuleParameter(GamePluginRule rule);
    void RegisterAction(GamePluginAction action);
}
