using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class BattleRounds(bool turnDriven) : IBattleRounds, IBattleRoundControl
{
    private bool _ready;

    public long Number { get; private set; }
    public bool IsTurnDriven { get; } = turnDriven;
    public bool IsOpen { get; private set; }

    public void Release() => _ready = true;

    public void Begin(bool active)
    {
        IsOpen = active && (!IsTurnDriven || _ready);
        _ready = false;
        if (IsOpen) Number++;
    }

    public void Restore(long number)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        Number = number;
    }
}
