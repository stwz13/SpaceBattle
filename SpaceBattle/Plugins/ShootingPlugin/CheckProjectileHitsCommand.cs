namespace SpaceBattle.Lib;

internal sealed class CheckProjectileHitsCommand(WorldCollisionFrame frame, IProjectileLifecycle lifecycle,
    IBattleShipClassifier ships, IFrameCollisionDetector detector, Func<IGameItem, IGameItem, ICommand> hit) : ICommand
{
    public void Execute()
    {
        var attempted = new HashSet<IGameItem>(ReferenceEqualityComparer.Instance);
        var contacts = detector.FindContacts(frame, lifecycle.IsFlying, ships.IsShip, IsOpponent);
        foreach (var contact in contacts)
        {
            if (lifecycle.IsFlying(contact.Source) && IsOpponent(contact.Source, contact.Target) &&
                attempted.Add(contact.Source))
                hit(contact.Source, contact.Target).Execute();
        }
    }

    private static bool IsOpponent(IGameItem projectile, IGameItem ship) =>
        !ReferenceEquals(ship, projectile) && !BattleItemProperties.IsDestroyed(ship) &&
        BattleItemProperties.Read<string>(ship, "Owner") is string owner &&
        owner != BattleItemProperties.Read<string>(projectile, "Owner");
}
