namespace SpaceBattle.Lib;

internal interface IBattleClock : IBattleElapsed
{
    void Start();
    void Pause();
    void Restore(TimeSpan elapsed);
}
