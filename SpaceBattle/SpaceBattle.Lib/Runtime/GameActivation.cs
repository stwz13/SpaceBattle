namespace SpaceBattle.Lib;

internal sealed class GameActivation(Action activate, Action suspend) : IGameActivation, IGameMechanicLifecycle
{
    public static GameActivation None { get; } = new(() => { }, () => { });
    public void Activate() => activate();
    public void Suspend() => suspend();
}
