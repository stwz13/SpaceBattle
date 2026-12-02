namespace SpaceBattle.Lib;

public interface IProjectileFlightState
{
    bool IsFlying(IGameItem item);
    int GetAge(IGameItem projectile);
    void RestoreAge(IGameItem projectile, int age);
}
