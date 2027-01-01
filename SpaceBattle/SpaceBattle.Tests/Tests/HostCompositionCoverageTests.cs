using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class HostCompositionCoverageTests
{
    [Fact]
    public void Http_adapter_requires_an_execution_provider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        FixtureComposition.Configure(services, new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var error = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<BattleApplication>());
        Assert.Contains(nameof(IExecutionRegistration), error.Message);
    }

    [Fact]
    public async Task Missing_Server_Section_Uses_Default_Options_And_Requires_Explicit_Secret()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationManager());
        HttpFixture.Configure(services);
        FixtureComposition.Configure(services, new ConfigurationBuilder().Build());
        await using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<BattleOptions>();
        Assert.Equal(2, provider.GetRequiredService<WorkerSettings>().Threads);
        Assert.Empty(JwtOptions.Read(options).Secret);
        Assert.Throws<ArgumentException>(() => provider.GetRequiredService<BattleApplication>());
    }

    [Fact]
    public async Task Host_Uses_Registered_Remote_And_Rejects_Unknown_Destination()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            await using var target = new RuntimeFixture();
            GameTransferTests.Configure(target);
            await using var configured = new ServerHostTests.ConfiguredFactory(path);
            await using var factory = configured.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
                services.AddShared<IReadOnlyDictionary<string, IRemoteServer>>(
                    new Dictionary<string, IRemoteServer> { ["target"] = target.Runtime })));
            using var client = factory.CreateClient();
            var application = factory.Services.GetRequiredService<BattleApplication>();
            var host = Assert.IsType<ManagedGameHost>(application.Runtime.Find("demo"));
            var token = AuthenticationTests.Token("p", "demo", transfer: true);
            using var unknown = await HttpApiTests.Post(client, "{\"destination\":\"unknown\"}", token, "/games/demo/transfer");
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
            Assert.Equal(RunningHostPhase.Instance, host.State);
            using var moved = await HttpApiTests.Post(client, "{\"destination\":\"target\"}", token, "/games/demo/transfer");
            Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
            Assert.Equal(MovedHostPhase.Instance, host.State);
            Assert.Equal(RunningHostPhase.Instance, Assert.IsType<ManagedGameHost>(target.Runtime.Find("demo")).State);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task Fifo_Composition_Stops_Without_Snapshot_And_Stop_Before_Start_Is_Harmless()
    {
        var options = new BattleOptions
        {
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
            World = { Games = ["a"] }
        };
        var store = new MemorySnapshotStore(new System.Collections.Concurrent.ConcurrentDictionary<string, string>());
        var application = TestJwtComposition.Create(options, store);
        await application.Start();
        var host = Assert.Single(application.Runtime.Games);
        Assert.Equal("a", host.Id);
        await application.Stop();
        await application.Stop();
        Assert.False(application.Runtime.Server.IsRunning);
        Assert.Empty(application.Store.GameIds);
        var unstarted = TestJwtComposition.Create(options, store);
        await unstarted.Stop();
        Assert.False(unstarted.Runtime.Server.IsRunning);
        Assert.Equal(0, unstarted.Runtime.Server.ThreadCount);
    }

    [Fact]
    public void Application_Log_Preserves_Exception_Game_Action_And_Attempt()
    {
        var logger = new Mock<ILogger<ApplicationLog>>();
        var error = new IOException("write failed");
        new ApplicationLog(logger.Object).Write("game-7", error, ErrorAction.Skip, 2);
        logger.Verify(value => value.Log(LogLevel.Error, It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains("game-7")
                && state.ToString()!.Contains("Skip") && state.ToString()!.Contains("2")),
            error, It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }
}
