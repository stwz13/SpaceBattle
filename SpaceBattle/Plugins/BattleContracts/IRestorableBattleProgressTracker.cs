namespace SpaceBattle.Lib;

/// <summary>Tracks a single game. Restore replaces the current result without replaying observations.</summary>
public interface IRestorableBattleProgressTracker : IBattleProgressTracker
{
    void Restore(BattleProgress progress);
}
