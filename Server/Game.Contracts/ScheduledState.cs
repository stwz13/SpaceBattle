namespace SpaceBattle.Contracts;

public sealed class ScheduledState<T>(T game, string[] players, GameStep step) where T : class
{
    public T Game { get; } = game;
    public string[] Players { get; } = players;
    public GameStep Step { get; set; } = step;
}
