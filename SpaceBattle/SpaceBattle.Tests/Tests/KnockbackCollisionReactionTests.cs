using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class KnockbackCollisionReactionTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    public void Unsupported_Positions_Are_Left_Intact(int? dimensions)
    {
        var item = new TestGameItem();
        if (dimensions is int dim) item.SetProperty("Position", new Vector(new int[dim]));
        var before = BattleItemProperties.Read(item, "Position");
        var command = new KnockbackEffect().Create(default)(Moq.Mock.Of<IGamePluginServices>(),
            new CollisionContext(item, new TestGameItem(), default, default, 0));
        command.Execute();
        Assert.Same(before, BattleItemProperties.Read(item, "Position"));
    }
}
