namespace SpaceBattle.Lib;

public class ShootCommand(IShooting shooting) : ICommand
{
    private readonly IShooting _shooting = shooting ?? throw new ArgumentNullException(nameof(shooting));

    public void Execute()
    {
        var ammo = _shooting.Ammo;
        if (ammo <= 0)
        {
            throw new InvalidOperationException("Not enough ammunition to shoot.");
        }

        var insertion = _shooting.Storage;
        var projectile = _shooting.ProjectileFactory.Create(
            _shooting.Position, _shooting.Direction, _shooting.ProjectileSpeed, _shooting.ProjectileDamage);
        insertion.Add((string)projectile.GetProperty("Id"), projectile);
        _shooting.Ammo = ammo - 1;
    }
}
