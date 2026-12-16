namespace SpaceBattle.Plugins.BattlePlayback;

public interface IBattleObserver
{
    Task Observe(BattleEvent value, CancellationToken cancellation);
}
