using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class DamageCollisionReactionTests
{
    [Fact]
    public void Non_Damageable_Target_Skips_Damage()
    {
        var item = new GameItem(new Dictionary<string, object>());
        var command = new DamageEffect().Create(default);
        command(Moq.Mock.Of<IGamePluginServices>(), new CollisionContext(item, item, default, default, 0)).Execute();
        Assert.False(BattleItemProperties.IsDestroyed(item));
    }
}
