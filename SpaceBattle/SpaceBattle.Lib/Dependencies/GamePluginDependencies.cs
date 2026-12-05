namespace SpaceBattle.Lib;

public static class GamePluginDependencies
{
    public const string GameId = "GamePlugins.GameId";
    public const string Participants = "GamePlugins.Participants";
    public const string Host = "GamePlugins.Host";
    public static GamePluginService<Action<IGameItem>> ActorAdmission { get; } = new("GamePlugins.ActorAdmission");
}
