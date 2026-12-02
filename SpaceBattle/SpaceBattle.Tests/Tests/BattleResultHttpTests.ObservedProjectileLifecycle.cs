using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    private sealed class ObservedProjectileLifecycle(IProjectileLifecycle inner, Action<int> restored) : IProjectileLifecycle
    {
        public bool IsFlying(IGameItem item) => inner.IsFlying(item);
        public int GetAge(IGameItem projectile) => inner.GetAge(projectile);
        public bool HasExpired(IGameItem item) => inner.HasExpired(item);
        public void Retire(IGameItem projectile) => inner.Retire(projectile);
        public void CompleteTick(IReadOnlyCollection<IGameItem> items) => inner.CompleteTick(items);

        public void RestoreAge(IGameItem projectile, int age)
        {
            inner.RestoreAge(projectile, age);
            restored(age);
        }
    }
}
