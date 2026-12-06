namespace SpaceBattle.Lib;

public interface IProjectileLifecycleFactory
{
    IProjectileLifecycle Create(IGameItemStorage storage);
}
