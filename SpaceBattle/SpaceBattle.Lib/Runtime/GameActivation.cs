namespace SpaceBattle.Lib;

internal sealed class GameActivation(Action activate, Func<Task> suspend) : IGameActivation
{
    public static GameActivation None { get; } = new(() => { }, () => Task.CompletedTask);
    public void Activate() => activate();
    public Task SuspendAsync() => suspend();
}
