namespace SpaceBattle.Lib;

public interface IPluginLifecycleRegistration
{
    void RegisterLifecycle(Func<IGamePluginServices, IGameMechanicLifecycle> create);
    void ActivateAfterTick();
    void RequireGameStart();
    void RunTick(GamePluginMacro tick, Func<IGamePluginServices, object[]> arguments,
        Func<IGamePluginServices, bool>? shouldRun = null);
}
