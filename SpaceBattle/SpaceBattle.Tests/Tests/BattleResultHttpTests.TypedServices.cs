using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Fact]
    public async Task Plugin_Dll_Can_Declare_Its_Export_Before_Configure()
    {
        await using var host = new Factory();
        host.Services.GetRequiredService<IConfiguration>()["Server:GamePlugins:Packages:probe"] =
            "TestPlugins/BattleServiceProbe.dll";
        var provider = host.Services.GetRequiredService<IGamePluginCatalog>().Load("probe");
        var expected = Mock.Of<IProjectileLifecycle>();
        var instance = GamePluginPackage.Prepare("instance", [new GameMechanic(r =>
            r.RegisterService(GamePluginService<IProjectileLifecycle>.Declare("Plugins.Probe.Instance"), _ => expected))]);
        var game = host.Application.Runtime.Start("typed");
        await game.Enqueue(() =>
        {
            RegisterIoCDependencyGamePlugins.Activate(instance);
            RegisterIoCDependencyGamePlugins.Activate(provider);
            Assert.Same(expected, App.Ioc.Resolve<IProjectileLifecycle>(BattleServices.Projectiles.Key));
        }).WaitAsync(Timeout);
    }
}
