namespace SpaceBattle.Lib;

public sealed class GameWorldFactory : IGameWorldFactory
{
    public IGameWorld Create(string id) => new GameWorld(id, new GameItemStorage());
}
