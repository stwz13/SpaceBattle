namespace SpaceBattle.Lib;

public interface IGameWorld
{
    string Id { get; }
    IGameItemStorage Storage { get; }
}
