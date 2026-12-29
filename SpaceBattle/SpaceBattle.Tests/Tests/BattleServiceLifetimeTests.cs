using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class BattleServiceLifetimeTests
{
    [Fact]
    public async Task Typed_Keys_Respect_Game_Lifetime()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter()) new RegisterIoCDependencyMacroCommand().Execute();
        var counts = new int[4];
        var progress = new BattleProgress(false, false, null);
        var package = GamePluginPackage.Prepare("battle", [new GameMechanic(r =>
        {
            r.RegisterService(BattleServices.Projectiles, _ => { counts[0]++; return Mock.Of<IProjectileLifecycle>(); });
            r.RegisterService(BattleServices.Ships, _ => { counts[1]++; return Mock.Of<IBattleShipClassifier>(); });
            r.RegisterService(BattleServices.Detector, _ => { counts[2]++; return Mock.Of<IProjectileCollisionDetector>(); });
            r.RegisterService(BattleServices.CurrentProgress, _ => { counts[3]++; return () => progress; });
        })]);
        var instances = new List<IProjectileLifecycle>();
        foreach (var id in new[] { "one", "two" })
        {
            var game = fixture.Runtime.Start(id);
            await game.Enqueue(() =>
            {
                RegisterIoCDependencyGamePlugins.Activate(package);
                var value = App.Ioc.Resolve<IProjectileLifecycle>(BattleServices.Projectiles.Key);
                Assert.Same(value, App.Ioc.Resolve<IProjectileLifecycle>(BattleServices.Projectiles.Key));
                instances.Add(value);
                Assert.NotSame(App.Ioc.Resolve<IBattleShipClassifier>(BattleServices.Ships.Key),
                    App.Ioc.Resolve<IBattleShipClassifier>(BattleServices.Ships.Key));
                Assert.NotSame(App.Ioc.Resolve<IProjectileCollisionDetector>(BattleServices.Detector.Key),
                    App.Ioc.Resolve<IProjectileCollisionDetector>(BattleServices.Detector.Key));
                var read = App.Ioc.Resolve<Func<BattleProgress?>>(BattleServices.CurrentProgress.Key);
                progress = new BattleProgress(true, true, id);
                Assert.Same(progress, App.Ioc.Resolve<Func<BattleProgress?>>(BattleServices.CurrentProgress.Key)());
                Assert.Same(progress, read());
            }).WaitAsync(TimeSpan.FromSeconds(10));
        }
        Assert.NotSame(instances[0], instances[1]);
        Assert.Equal([2, 4, 4, 4], counts);
    }

    [Fact]
    public void Wrong_Type_Lifetime_And_Duplicate_Exports_Are_Rejected_Before_Activation()
    {
        Assert.Throws<ArgumentException>(() => GamePluginService<string>.DeclareTransient(BattleMechanicDependencies.Ships));
        Assert.Throws<ArgumentException>(() => GamePluginService<IBattleShipClassifier>.Declare(BattleServices.Ships.Key));
        Assert.Throws<ArgumentException>(() => GamePluginService<IProjectileLifecycle>.Declare("IoC.Register"));
        var duplicate = GamePluginService<IBattleShipClassifier>.DeclareTransient(BattleServices.Ships.Key);
        Assert.Throws<InvalidOperationException>(() => GamePluginPackage.Prepare("duplicate", [new GameMechanic(r =>
        {
            r.RegisterService(duplicate, _ => throw new Exception());
            r.RegisterService(BattleServices.Ships, _ => throw new Exception());
        })]));
    }
}
