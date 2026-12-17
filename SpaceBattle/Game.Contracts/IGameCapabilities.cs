namespace SpaceBattle.Contracts;

public interface IGameCapabilities
{
    T? Find<T>() where T : class, IGameCapability;
}
