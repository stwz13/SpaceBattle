namespace SpaceBattle.Lib;

public interface IProjectileLifecycle : IProjectileFlightState
{
    bool HasExpired(IGameItem item);
    void Retire(IGameItem projectile);
    void CompleteTick(IReadOnlyCollection<IGameItem> items);
}
