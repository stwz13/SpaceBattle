namespace SpaceBattle.Lib;

internal interface IBattleTimePolicy
{
    bool IsBattleExpired(TimeSpan elapsed);
    bool IsProjectileExpired(TimeSpan elapsed);
}

internal interface IBattleTiming
{
    void Start();
    void Pause();
    bool IsBattleExpired { get; }
    IEnumerable<IGameItem> ExpiredProjectiles(IEnumerable<IGameItem> flying);
    BattleTimingSnapshot Save();
}
