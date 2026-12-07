namespace SpaceBattle.Lib;

public interface IBattleRounds
{
    long Number { get; }
    bool IsTurnDriven { get; }
}

public interface IBattleRoundControl
{
    void Release();
}

public static class BattleRoundDependencies
{
    public static GamePluginService<IBattleRounds> Rounds { get; } = GamePluginService<IBattleRounds>.Declare("Plugins.Battle.Rounds");
    public static GamePluginService<IBattleRoundControl> Control { get; } =
        GamePluginService<IBattleRoundControl>.Declare("Plugins.Battle.RoundControl");
    public static GamePluginService<Func<bool>> TurnDriven { get; } =
        GamePluginService<Func<bool>>.Declare("Plugins.Battle.TurnDriven");
    public static GamePluginMacro Maintenance { get; } = new("Battle.Maintenance", typeof(IReadOnlyCollection<IGameItem>));
    public static GamePluginMacro Orders { get; } = new("Battle.RoundOrders", typeof(IReadOnlyCollection<IGameItem>));
}
