namespace SpaceBattle.Lib;

/// <summary>Called after a successful tick. Implementations must not block or mutate the world.</summary>
public interface ICommittedTickListener
{
    void OnCommittedTick();
}
