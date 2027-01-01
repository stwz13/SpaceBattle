using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    private const string ShipCollisionPackage = "ship-collisions-v1";

    [Theory]
    [InlineData("collision-damage-v1", "CollisionDamagePlugin", 9, false, 3)]
    [InlineData("collision-destroy-v1", "CollisionDestroyPlugin", 10, true, 3)]
    [InlineData("collision-knockback-v1", "CollisionKnockbackPlugin", 10, false, 4)]
    [InlineData(null, null, 10, false, 3)]
    public async Task Ship_Contact_Uses_The_Party_Reaction_On_The_Stationary_Ship(
        string? profile, string? assembly, int health, bool destroyed, int position)
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, ShipCollisionPackage, "ShipCollisionsPlugin");
            string[] packages = [ShipCollisionPackage];
            if (profile is not null)
            {
                await PublishCollisionPackage(host, profile, assembly!);
                packages = [.. packages, profile];
            }

            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            await Start(first, second, new { plugins = packages });
            await Ship(first, "s1", "p1", 3);
            await Ship(second, "s2", "p2", 0);
            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var target = Items().Get("s1");
                var source = Items().Get("s2");
                Order("p2", "s2", "Movement");
                CurrentBattleTestConfiguration.AdvanceRounds(1);

                Assert.Equal(health, target.GetProperty("Health"));
                Assert.Equal(destroyed, target.GetProperty(nameof(IDestructible.Destroyed)));
                Assert.Equal(new Vector(position, 0), target.GetProperty(nameof(IMoving.Position)));
                Assert.Equal(10, source.GetProperty("Health"));
                Assert.False(BattleItemProperties.IsDestroyed(source));
                Assert.Contains(target, Items().GetSnapshot());
                Assert.Contains(source, Items().GetSnapshot());
            }).WaitAsync(Timeout);
        });
    }

    [Fact]
    public async Task Two_Moving_Ships_Apply_Damage_Only_Once_In_Stable_Id_Order()
    {
        await WithCollisionCatalog(async host =>
        {
            const string profile = "collision-damage-v1";
            await PublishCollisionPackage(host, ShipCollisionPackage, "ShipCollisionsPlugin");
            await PublishCollisionPackage(host, profile, "CollisionDamagePlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            await Start(first, second, new { plugins = new[] { ShipCollisionPackage, profile } });
            await Ship(second, "s2", "p2", 6);
            await Ship(first, "s1", "p1", 0);
            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                Items().Get("s2").SetProperty(nameof(IRotating.Direction), new Angle(Angle.Denominator / 2));
                Order("p2", "s2", "Movement");
                Order("p1", "s1", "Movement");
                CurrentBattleTestConfiguration.AdvanceRounds(1);

                Assert.Equal(10, Items().Get("s1").GetProperty("Health"));
                AssertCollisionTarget(9, false, 3);

                CurrentBattleTestConfiguration.AdvanceRounds(1);
                AssertCollisionTarget(9, false, 3);
            }).WaitAsync(Timeout);
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task Destroyed_Ships_Do_Not_React_Again_In_The_Same_Frame(int thirdShipPosition)
    {
        await WithCollisionCatalog(async host =>
        {
            const string profile = "collision-destroy-v1";
            await PublishCollisionPackage(host, ShipCollisionPackage, "ShipCollisionsPlugin");
            await PublishCollisionPackage(host, profile, "CollisionDestroyPlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            await Start(first, second, new { plugins = new[] { ShipCollisionPackage, profile } });
            await Ship(first, "s1", "p1", 0);
            await Ship(second, "s2", "p2", 3);
            await Ship(second, "s3", "p2", thirdShipPosition);
            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var items = Items();
                var third = items.Get("s3");
                var tracked = new Mock<IGameItem>();
                tracked.Setup(item => item.GetProperty(It.IsAny<string>())).Returns((string name) => third.GetProperty(name));
                tracked.Setup(item => item.SetProperty(It.IsAny<string>(), It.IsAny<object>()))
                    .Callback((string name, object value) => third.SetProperty(name, value));
                Assert.True(items.Remove("s3"));
                items.Add("s3", tracked.Object);
                Items().Get("s2").SetProperty(nameof(IRotating.Direction), new Angle(Angle.Denominator / 2));
                Order("p1", "s1", "Movement");
                Order("p2", "s2", "Movement");
                CurrentBattleTestConfiguration.AdvanceRounds(1);

                Assert.False(BattleItemProperties.IsDestroyed(Items().Get("s1")));
                Assert.True(BattleItemProperties.IsDestroyed(Items().Get("s2")));
                Assert.True(BattleItemProperties.IsDestroyed(Items().Get("s3")));
                tracked.Verify(item => item.SetProperty(nameof(IDestructible.Destroyed), true), Times.Once);
            }).WaitAsync(Timeout);
        });
    }
}
