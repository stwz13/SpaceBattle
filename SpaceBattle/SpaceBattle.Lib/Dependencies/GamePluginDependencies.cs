namespace SpaceBattle.Lib;

public static class GamePluginDependencies
{
    public const string KindsByRole = "GamePlugins.KindsByRole";
    public const string GameId = "GamePlugins.GameId";
    public const string Participants = "GamePlugins.Participants";
    public const string Host = "GamePlugins.Host";
    public static GamePluginService<Func<string, bool>> ItemCreation { get; } =
        new("GamePlugins.ItemCreation");

    public static GamePluginService<Func<bool>> OrdersEnabled { get; } = new("GamePlugins.OrdersEnabled");

    public static GamePluginService<Action<IGameItem>> ActorAdmission { get; } = new("GamePlugins.ActorAdmission");
}
