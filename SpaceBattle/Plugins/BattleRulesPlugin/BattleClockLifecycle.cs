using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class BattleClockLifecycle(IBattleClock clock, Func<bool> canResume) : IGameMechanicLifecycle
{
    public void Activate()
    {
        if (canResume()) clock.Start();
    }

    public void Suspend() => clock.Pause();
}
