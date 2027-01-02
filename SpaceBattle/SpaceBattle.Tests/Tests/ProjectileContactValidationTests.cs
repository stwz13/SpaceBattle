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
        var detector = new Mock<IFrameCollisionDetector>();
        detector.Setup(value => value.FindContacts(frame, It.IsAny<Func<IGameItem, bool>>(),
            It.IsAny<Func<IGameItem, bool>>(), It.IsAny<Func<IGameItem, IGameItem, bool>>()))
            .Returns(new FrameCollisionContact[]
            {
                new(expired, target, 0), new(source, friendly, 0),
                new(source, unowned, 0), new(source, target, 0),
                new(source, otherTarget, 1),
            });
        var hits = new List<IGameItem>();
        Func<IGameItem, IGameItem, ICommand> hit = (_, item) => new CallbackCommand(() => hits.Add(item));
        var services = new Mock<IGamePluginServices> { CallBase = true };
        services.Setup(value => value.Resolve<IProjectileLifecycle>(BattleServices.Projectiles.Key)).Returns(lifetime.Object);
        services.Setup(value => value.Resolve<IBattleShipClassifier>(BattleServices.Ships.Key))
            .Returns(Mock.Of<IBattleShipClassifier>(classifier => classifier.IsShip(It.IsAny<IGameItem>()) == true));
        var participant = new SpaceBattle.Plugins.ShootingPlugin.ProjectileParticipant();
        var policy = participant.Create(services.Object) with
        {
            Owns = item => item == source || item == expired,
            Standard = hit,
            Retire = item => item.SetProperty("Destroyed", true)
        };
        var command = new ProcessContacts(frame, detector.Object, services.Object, [policy], null);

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
        var properties = new Dictionary<string, object> { ["Destroyed"] = destroyed, ["Position"] = new Vector(0, 0) };
        if (owner.Length > 0) properties.Add("Owner", owner);
        return new GameItem(properties);
    }
}
