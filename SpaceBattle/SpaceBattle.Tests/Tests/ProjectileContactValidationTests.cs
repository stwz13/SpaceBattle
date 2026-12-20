using Moq;
using SpaceBattle.Lib;
using System.Text.Json;

namespace SpaceBattle.Tests;

public sealed class ProjectileContactValidationTests
{
    [Fact]
    public void Contact_Processing_Rechecks_Targets_And_Attempts_Each_Flying_Projectile_Once()
    {
        var source = Item("p1");
        var expired = Item("p1");
        var friendly = Item("p1");
        var destroyed = Item("p2", destroyed: true);
        var unowned = Item("");
        var target = Item("p2");
        var otherTarget = Item("p3");
        var frame = new WorldCollisionFrame([source, expired, friendly, destroyed, unowned, target, otherTarget],
            new Dictionary<IGameItem, MovementSegment>());
        var lifetime = new Mock<IProjectileLifecycle>();
        lifetime.Setup(value => value.IsFlying(source)).Returns(true);
        var ships = new Mock<IBattleShipClassifier>();
        var detector = new Mock<IFrameCollisionDetector>();
        detector.Setup(value => value.FindContacts(frame, It.IsAny<Func<IGameItem, bool>>(),
            It.IsAny<Func<IGameItem, bool>>(), It.IsAny<Func<IGameItem, IGameItem, bool>>()))
            .Returns(new FrameCollisionContact[]
            {
                new(expired, target, 0), new(source, source, 0), new(source, friendly, 0),
                new(source, destroyed, 0), new(source, unowned, 0), new(source, target, 0),
                new(source, otherTarget, 1),
            });
        var hits = new List<IGameItem>();
        Func<IGameItem, IGameItem, ICommand> hit = (_, item) => new CallbackCommand(() => hits.Add(item));
        var command = Assert.IsAssignableFrom<ICommand>(ExtensionDependencyBranchTests.CreateLib(
            typeof(ProjectileLifetimeFactory).Assembly, "CheckProjectileHitsCommand",
            [frame, lifetime.Object, ships.Object, detector.Object, hit]));

        command.Execute();

        Assert.Same(target, Assert.Single(hits));
    }

    [Fact]
    public void Projectile_Lifecycle_Requires_Storage() =>
        Assert.Throws<ArgumentNullException>("storage", () => new ProjectileLifetimeFactory(1).Create(null!));

    [Fact]
    public void Explicit_Null_Shooting_Settings_Are_Rejected()
    {
        using var settings = JsonDocument.Parse("null");
        var registration = new Mock<IGamePluginRegistration>();
        registration.SetupGet(value => value.ServerSettings).Returns(settings.RootElement);

        var error = Assert.Throws<ArgumentException>(() => new SpaceBattle.Plugins.ShootingPlugin().Configure(registration.Object));

        Assert.Equal("Expected shooting settings.", error.Message);
    }

    private static IGameItem Item(string owner, bool destroyed = false)
    {
        var properties = new Dictionary<string, object> { ["Destroyed"] = destroyed };
        if (owner.Length > 0) properties.Add("Owner", owner);
        return new GameItem(properties);
    }
}
