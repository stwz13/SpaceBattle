namespace SpaceBattle.Lib;

public interface IGameWorldFactory
{
    IGameWorld Create(string id);
}
