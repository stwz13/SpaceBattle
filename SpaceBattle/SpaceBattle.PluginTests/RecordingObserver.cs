using SpaceBattle.Plugins.BattlePlayback;

namespace SpaceBattle.PluginTests;

internal sealed class RecordingObserver(Func<BattleEvent, CancellationToken, Task> observe) : IBattleObserver
{
    public Task Observe(BattleEvent value, CancellationToken cancellation) => observe(value, cancellation);
}
