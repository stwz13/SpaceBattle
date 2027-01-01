namespace SpaceBattle.Lib;

public interface IGameActivation
{
    void Activate();

    /// <summary>Quiesce game state on the owning thread before returning.
    /// The returned task completes when off-thread cleanup has finished.</summary>
    Task SuspendAsync();
}
