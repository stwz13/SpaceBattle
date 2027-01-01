using App;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    private const string MutualDestructionPackage = "collision-mutual-destroy-v1";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ship_Contact_Destroys_Both_Ships_With_The_Mutual_Destruction_Package(bool bothMoving)
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, ShipCollisionPackage, "ShipCollisionsPlugin");
            await PublishCollisionPackage(host, MutualDestructionPackage, "CollisionMutualDestroyPlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            await Start(first, second, new { plugins = new[] { ShipCollisionPackage, MutualDestructionPackage } });
            await Ship(first, "s1", "p1", 0);
            await Ship(second, "s2", "p2", bothMoving ? 6 : 3);

            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var source = Items().Get("s1");
                var target = Items().Get("s2");
                Assert.False(BattleItemProperties.IsDestroyed(source));
                Assert.False(BattleItemProperties.IsDestroyed(target));
                if (bothMoving)
                {
                    target.SetProperty(nameof(IRotating.Direction), new Angle(Angle.Denominator / 2));
                    Order("p2", "s2", "Movement");
                }
                Order("p1", "s1", "Movement");
                CurrentBattleTestConfiguration.AdvanceRounds(1);

                Assert.True(BattleItemProperties.IsDestroyed(source));
                Assert.True(BattleItemProperties.IsDestroyed(target));
                Assert.Equal(10, source.GetProperty("Health"));
                Assert.Equal(10, target.GetProperty("Health"));
                Assert.Same(source, Items().Get("s1"));
                Assert.Same(target, Items().Get("s2"));
            }).WaitAsync(Timeout);
        });
    }

    [Fact]
    public async Task Mutual_Ship_Destruction_Rolls_Back_Both_Writes_When_The_Second_Write_Fails()
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, ShipCollisionPackage, "ShipCollisionsPlugin");
            await PublishCollisionPackage(host, MutualDestructionPackage, "CollisionMutualDestroyPlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            await Start(first, second, new
            {
                plugins = new[] { ShipCollisionPackage, MutualDestructionPackage },
                parameters = new Dictionary<string, bool> { ["Transactions.Enabled"] = true }
            });
            await Ship(first, "s1", "p1", 0);
            await Ship(second, "s2", "p2", 3);

            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var items = Items();
                var source = items.Get("s1");
                var target = items.Get("s2");
                var failure = new InvalidOperationException("second destruction write failed");
                var proxy = new Mock<IGameItem>();
                proxy.Setup(ship => ship.GetProperty(It.IsAny<string>())).Returns((string name) => target.GetProperty(name));
                proxy.Setup(ship => ship.SetProperty(It.IsAny<string>(), It.IsAny<object>()))
                    .Callback((string name, object value) =>
                    {
                        target.SetProperty(name, value);
                        if (name == nameof(IDestructible.Destroyed) && value is true)
                        {
                            Assert.True(BattleItemProperties.IsDestroyed(source));
                            throw failure;
                        }
                    });
                Assert.True(items.Remove("s2"));
                items.Add("s2", proxy.Object);
                Order("p1", "s1", "Movement");

                var error = Assert.Throws<InvalidOperationException>(() => CurrentBattleTestConfiguration.AdvanceRounds(1));
                Assert.Same(failure, error);
                Assert.False(BattleItemProperties.IsDestroyed(source));
                Assert.False(BattleItemProperties.IsDestroyed(target));
            }).WaitAsync(Timeout);
        });
    }

    [Fact]
    public async Task Mutual_Destruction_Defers_Projectile_Contacts_To_Stock_Hit()
    {
        await WithCollisionCatalog(async host =>
        {
            await PublishCollisionPackage(host, MutualDestructionPackage, "CollisionMutualDestroyPlugin");
            using var first = Player(host, "p1");
            using var second = Player(host, "p2");
            await Start(first, second, new { plugins = new[] { MutualDestructionPackage } });
            await Ship(first, "s1", "p1", 0);
            await Ship(second, "s2", "p2", 3);

            await CollisionTestGame(host).Enqueue(() =>
            {
                CurrentBattleTestConfiguration.AdvanceRounds(1);
                var shooter = Items().Get("s1");
                var projectile = AddProjectile(shooter, new Vector(0, 0));
                var reaction = Ioc.Resolve<ICollisionReaction>("Plugins.Collisions.MutualDestroy");
                Assert.Null(reaction.Select(shooter, projectile));

                CurrentBattleTestConfiguration.AdvanceRounds(1);

                AssertCollisionTarget(9, false, 3);
                Assert.False(BattleItemProperties.IsDestroyed(shooter));
                Assert.DoesNotContain(projectile, Items().GetSnapshot());
            }).WaitAsync(Timeout);
        });
    }
}
