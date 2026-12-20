using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using SpaceBattle.Modules;
using SpaceBattle.Plugins.ObjectPooling;

namespace SpaceBattle.Tests;

public sealed class HostSubstitutionTests
{
    [Fact]
    public async Task Activation_requires_a_managed_queue_before_loading_the_plugin()
    {
        var registry = Mock.Of<IGameRegistry>(games => games.Find("game") == Mock.Of<IGameHost>());
        var activation = new GamePluginActivation(registry, _ => throw new NotSupportedException());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => activation.Activate("game", "test"));
        Assert.Contains("managed command queue", error.Message);
    }

    [Fact]
    public void Shared_assembly_must_match_the_requested_dependency()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Server:GamePlugins:Packages:demo"] = "demo.dll",
            ["Server:GamePlugins:SharedAssemblies:Missing"] = typeof(IGame).Assembly.Location
        }).Build();
        var reader = new Mock<IGamePackageReader>();
        reader.Setup(r => r.Read("demo", It.IsAny<string>(), null, It.IsAny<Func<AssemblyName, Assembly?>>(), false))
            .Returns((string name, string path, string? settings, Func<AssemblyName, Assembly?> shared, bool validate) =>
            {
                shared(new AssemblyName("Missing"));
                throw new NotSupportedException();
            });
        var loader = new GamePluginLoader(configuration, new PublishedPluginFiles(configuration), [], reader.Object);
        var failure = Assert.Throws<FormatException>(() => loader.Load("demo"));
        Assert.Contains("Missing", failure.Message);
    }

    [Fact]
    public void Receipt_extension_can_be_composed_without_module_settings()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new ServerOptions());
        new OrderFeedbackHostingStartup().Configure(services, new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var extension = Assert.Single(provider.GetServices<IServerExtension>());
        extension.Configure(new ServerExtensionRegistration());
    }

    [Fact]
    public async Task Pool_extension_creates_independent_items_outside_a_game_scope()
    {
        // A reused test worker can still have a thread-local game scope.
        await Task.Factory.StartNew(CheckUnscopedFactory, CancellationToken.None,
            TaskCreationOptions.LongRunning, TaskScheduler.Default).WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static void CheckUnscopedFactory()
    {
        new App.Scopes.InitCommand().Execute();
        using var scope = new GameScope(App.Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        Assert.False(ScopeExecution.TryResolve<IGameItemStorage>(GameItemStorageDependencies.Storage, out _));
        var provider = new TrackingPoolProvider();
        var registration = new ServerExtensionRegistration();
        new ObjectPoolExtension(provider).Configure(registration);
        var factory = Assert.IsAssignableFrom<IGameItemFactory>(typeof(ServerExtensionRegistration)
            .GetProperty("GameItems", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(registration));
        Assert.NotSame(factory.Create(), factory.Create());
        Assert.Empty(provider.Rentals);
    }
}
