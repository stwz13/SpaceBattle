using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using SpaceBattle.Meteors;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class PluginBindingBoundaryTests
{
    [Fact]
    public void Manual_sandbox_supports_languages_without_session_support()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "bootstrap");
            var config = new ConfigurationManager
            {
                ["PlayerPrograms:Languages:0"] = "Example",
                ["PlayerPrograms:Example:Name"] = "sample",
                ["PlayerPrograms:Example:Image"] = "test",
                ["PlayerPrograms:Example:EntryPoint"] = "run",
                ["PlayerPrograms:Example:Bootstrap"] = path,
                ["PlayerPrograms:Example:Arguments:0"] = "-c"
            };
            var services = new ServiceCollection();
            services.AddShared(Mock.Of<IPlayerProgramSandbox>());
            new DockerProgramHostModule().Configure(services, config);
            using var provider = services.BuildServiceProvider();
            var language = Assert.Single(provider.GetServices<IPlayerProgramLanguage>());
            Assert.Equal("sample", language.Name);
            Assert.False(language is IPlayerProgramSessionLanguage);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Session_sandbox_requires_its_owner_and_logger()
    {
        using var owner = new DockerProgramSessionHost();
        Assert.Throws<ArgumentNullException>("sessions", () =>
            new DockerSessionProgramSandbox(null!, null!, null!, null!, null!));
        Assert.Throws<ArgumentNullException>("logger", () =>
            new DockerSessionProgramSandbox(null!, null!, null!, owner, null!));
    }

    [Fact]
    public void Damage_plugin_blocks_a_destroyed_actor()
    {
        var registration = new Mock<IGamePluginRegistration>();
        new DamagePlugin().Configure(registration.Object);
        var call = Assert.Single(registration.Invocations, i => i.Method.Name == "RegisterService");
        var factory = Assert.IsType<Func<IGamePluginServices, Action<IGameItem>>>(call.Arguments[1]);
        var admit = factory(Mock.Of<IGamePluginServices>());
        var ship = new GameItem(new Dictionary<string, object> { ["Destroyed"] = false });
        admit(ship);
        ship.SetProperty("Destroyed", true);
        Assert.Throws<InvalidOperationException>(() => admit(ship));
    }

    [Fact]
    public void Null_meteor_configuration_is_distinct_from_omitted_settings()
    {
        var settings = JsonSerializer.SerializeToElement<object?>(null);
        Assert.Throws<ArgumentException>(() => GamePluginPackage.Prepare("meteors", [new MeteorsPlugin()], settings));
    }

    [Fact]
    public async Task Fleet_orders_allow_actions_before_a_game_specific_policy_is_bound()
    {
        await using var fixture = new RuntimeFixture();
        using var scope = fixture.Scope.Enter();
        new RegisterIoCDependencyFleetOrders([]).Execute();
        var allowed = App.Ioc.Resolve<Func<string, bool>>(RegisterIoCDependencyGamePlugins.ActionPolicy);
        Assert.True(allowed("Movement"));
    }
}
