using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class HostDependencyTests
{
    [Fact]
    public async Task Token_services_reject_missing_bearer_and_short_signing_key()
    {
        Assert.Equal(("SpaceBattle", "Players", ""), JwtOptions.Read(new ServerOptions()));
        Assert.Throws<ArgumentException>(() => new JwtPlayerTokenIssuer("issuer", "players", "short", TimeProvider.System));
        var options = new ServerOptions { ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings() };
        var validator = JwtServerComposition.CreateValidator(new JwtValidatorFactory(), options);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => validator.Validate(" "));
    }

    [Fact]
    public void Schema_receives_only_parameters_it_supports()
    {
        const string key = "objects.Test";
        var schema = new Mock<IGameObjectRuleSchema>();
        schema.Setup(s => s.Supports(key)).Returns(true);
        var catalog = new GameRuleParameterCatalog([], schema.Object);
        var value = System.Text.Json.JsonSerializer.SerializeToElement(1);
        var parameters = new Dictionary<string, System.Text.Json.JsonElement> { [key] = value, ["other"] = value };
        catalog.Install(parameters);
        schema.Verify(s => s.Validate(key, value), Times.Once);
        schema.Verify(s => s.Install(key, value), Times.Once);
        schema.Verify(s => s.Validate("other", value), Times.Never);
        schema.Verify(s => s.Install("other", value), Times.Never);
        GameRuleParameterCatalog.Empty.Install(parameters);
    }

    [Fact]
    public void Explicit_schema_is_shared_through_the_validation_interface()
    {
        var configuration = new ConfigurationManager { ["GameRules:ObjectSchema"] = GameObjectRuleSchema.DefaultPath };
        var services = new ServiceCollection();
        GameRuleComposition.RegisterServices(services, configuration);
        using var provider = services.BuildServiceProvider();
        Assert.Same(provider.GetRequiredService<GameObjectRuleSchema>(), provider.GetRequiredService<IGameObjectRuleSchema>());
    }

    [Fact]
    public async Task Configured_steps_use_the_explicit_factory_or_the_existing_command()
    {
        await using var fixture = new RuntimeFixture();
        using var scope = fixture.Scope.Enter();
        var existing = new CallbackCommand(() => { });
        var custom = new CallbackCommand(() => { });
        App.Ioc.Resolve<App.ICommand>("IoC.Register", "Existing", (Func<object[], object>)(_ => existing)).Execute();
        var extension = new RegisterIoCDependencyRuleCommand("Custom", _ => custom);
        GameRuleComposition.Configure([extension], Mock.Of<IGameRuleInstallation>(), [],
            [new ActionConfiguration("Test", () => ["Existing", "Custom"])], _ => throw new InvalidOperationException());
        var first = App.Ioc.Resolve<Func<object[], ICommand>>("GameRules.Steps.Existing.Factory");
        var second = App.Ioc.Resolve<Func<object[], ICommand>>("GameRules.Steps.Custom.Factory");
        Assert.Same(existing, first([]));
        Assert.Same(custom, second([]));
    }

    [Fact]
    public void Snapshot_stores_require_backing_storage_synchronization_and_format()
    {
        Assert.Throws<ArgumentNullException>("snapshots", () => new MemorySnapshotStore(null!));
        Assert.Throws<ArgumentNullException>("gate", () => new FileSnapshotStore("state.json", null!));
        Assert.Throws<ArgumentNullException>("format", () => new FileSnapshotStore("state.json", new object(), null!));
    }

    [Fact]
    public void Null_logger_or_validator_factory_result_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ApplicationLog(null!));
        var services = new ServiceCollection();
        services.AddShared<Func<ServerOptions, IPlayerTokenValidator>>(new Func<ServerOptions, IPlayerTokenValidator>(_ => null!));
        using var provider = services.BuildServiceProvider();
        Assert.Throws<InvalidOperationException>(() => HostAuthentication.Create(provider, new ServerOptions()));
    }

    [Fact]
    public async Task Transfer_delegate_resolves_only_configured_destinations()
    {
        var runtime = new Mock<IGameRuntime>();
        var remote = Mock.Of<IRemoteServer>();
        var services = new ServiceCollection();
        services.AddShared(Mock.Of<IServerApplication>(s => s.Runtime == runtime.Object));
        services.AddShared<IReadOnlyDictionary<string, IRemoteServer>>(
            new Dictionary<string, IRemoteServer> { ["peer"] = remote });
        ServerHostComposition.Configure(services);
        using var provider = services.BuildServiceProvider();
        var api = provider.GetRequiredService<HttpGameServices>();
        await Assert.ThrowsAsync<KeyNotFoundException>(() => api.Transfer("game", "absent"));
        await api.Transfer("game", "peer");
        runtime.Verify(r => r.Transfer("game", remote), Times.Once);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Adapter_schema_can_use_default_or_explicit_input(bool configured)
    {
        var configuration = new ConfigurationManager();
        var services = new ServiceCollection();
        services.AddShared<IConfiguration>(configuration);
        if (configured)
        {
            configuration["GameRules:ObjectSchema"] = GameObjectRuleSchema.DefaultPath;
            services.AddShared<IGameInputFacade>(GameInputFacade.Default);
        }
        services.AddGameRuleAdapter(RegisterIoCDependencyGameRuleAdapter.Explicit<IGameItem>(item => item));
        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<GameObjectRuleSchema>());
    }

    [Fact]
    public void Rule_composition_uses_custom_limits_without_requiring_a_schema()
    {
        var configuration = new ConfigurationManager { ["GameRules:Limits:Plugins"] = "2" };
        var services = new ServiceCollection();
        GameRuleComposition.RegisterServices(services, configuration);
        using var provider = services.BuildServiceProvider();
        Assert.Null(provider.GetService<IGameObjectRuleSchema>());
        Assert.NotNull(provider.GetRequiredService<GameRuleLibrary>());
    }

    [Fact]
    public void Named_error_actions_use_empty_rules_when_module_settings_are_absent()
    {
        var builder = new Mock<IWebHostBuilder>();
        var services = new ServiceCollection();
        services.AddShared(new ServerOptions());
        builder.Setup(b => b.ConfigureServices(It.IsAny<Action<IServiceCollection>>()))
            .Callback<Action<IServiceCollection>>(configure => configure(services)).Returns(builder.Object);
        new NamedErrorActionsHostingStartup().Configure(builder.Object);
        using var provider = services.BuildServiceProvider();
        Assert.Empty(provider.GetRequiredService<NamedErrorOptions>().Rules);
    }

    [Fact]
    public void Concurrent_removal_is_rejected_before_another_worker_is_unrouted()
    {
        var ring = new Mock<IConsistentHashRing<IServerThread>>();
        var running = new TaskCompletionSource();
        var topology = new ServerThreadTopology(ring.Object, () =>
            Mock.Of<IServerThread>(thread => thread.Start() == running.Task));
        topology.SpawnAndRun();
        topology.SpawnAndRun();
        topology.BeginRemoval("Thread-0");
        Assert.Throws<InvalidOperationException>(() => topology.BeginRemoval("Thread-1"));
        ring.Verify(value => value.Remove("Thread-1"), Times.Never);
        running.SetResult();
    }
}
