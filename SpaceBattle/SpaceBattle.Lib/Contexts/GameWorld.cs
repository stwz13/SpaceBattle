namespace SpaceBattle.Lib;

public sealed class GameWorld(string id, IGameItemStorage storage) : IGameWorld
{
    public string Id { get; } = !string.IsNullOrWhiteSpace(id) ? id : throw new ArgumentException("Expected a game id.", nameof(id));
    public IGameItemStorage Storage { get; } = storage ?? throw new ArgumentNullException(nameof(storage));
}
