namespace SpaceBattle.Lib;

internal sealed class GameActivationWithCleanup(IGameActivation activation, Func<Task> cleanup)
    : IGameActivation, IGameSuspensionCleanup
{
    private readonly IGameActivation _activation = activation ?? throw new ArgumentNullException(nameof(activation));
    private readonly Func<Task> _cleanup = cleanup ?? throw new ArgumentNullException(nameof(cleanup));

    public void Activate() => _activation.Activate();

    public void Suspend() => _activation.Suspend();

    public Task SuspensionCleanup => _cleanup();
}
