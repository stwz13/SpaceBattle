using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class BattleRounds : IBattleRounds, IBattleRoundControl, ISimulationClock
{
    private bool _ready;

    public BattleRounds(bool turnDriven, int ticksPerRound)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ticksPerRound);
        TicksPerRound = ticksPerRound;
        IsTurnDriven = turnDriven;
    }

    public long Tick { get; private set; }
    public int TicksPerRound { get; }
    public int TickInRound => Tick == 0 ? 0 : (int)((Tick - 1) % TicksPerRound) + 1;
    public long Number => Tick == 0 ? 0 : (Tick - 1) / TicksPerRound + 1;
    public bool IsTurnDriven { get; }
    public bool IsOpen { get; private set; }
    public bool AtBoundary => Tick % TicksPerRound == 0;

    public void Release() => _ready = AtBoundary;

    public void Begin(bool active)
    {
        IsOpen = active && (!AtBoundary || !IsTurnDriven || _ready);
        _ready = false;
        if (IsOpen) Tick = checked(Tick + 1);
    }

    public void Restore(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        Tick = tick;
        IsOpen = false;
        _ready = false;
    }
}
