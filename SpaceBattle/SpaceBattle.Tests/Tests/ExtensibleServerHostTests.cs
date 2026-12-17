using System.Net;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ExtensibleServerHostTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Registered_Factories_And_Store_Are_Used_For_New_And_Restored_Games()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        ISnapshotStore snapshots = new MemorySnapshotStore(new());
        var contexts = new Mock<IBattleContextFactory>(MockBehavior.Strict);
        contexts.Setup(factory => factory.Create("demo")).Returns(() => new BattleContext("demo", new GameItemStorage()));
        var runners = new Mock<IGameRunnerFactory>(MockBehavior.Strict);
        runners.Setup(factory => factory.Create(It.IsAny<IGame>(), It.IsAny<IServerThread>(), It.IsAny<Func<bool>>()))
            .Returns((IGame game, IServerThread thread, Func<bool> canRun) => new GameRunner(game, thread, canRun));
        var items = new Mock<IGameItemFactory>(MockBehavior.Strict);
        items.Setup(factory => factory.Create(It.IsAny<IEnumerable<KeyValuePair<string, object>>>()))
            .Returns((IEnumerable<KeyValuePair<string, object>> properties) => new GameItemFactory().Create(
                properties.Append(KeyValuePair.Create("FactoryMarker", (object)true))));
        var queues = new List<IGameQueue>();
        IGameQueue NewQueue()
        {
            var queue = new GameQueue();
            queues.Add(queue);
            return queue;
        }

        await using var settings = new ServerHostTests.ConfiguredFactory(path);
        void Compose(IServiceCollection services)
        {
            services.AddShared(snapshots);
            services.AddShared<IServerExtension>(new ConfigureServerExtension(registration =>
            {
                registration.AddOptions(options => options.World.ItemKindDefinitionsPath = ItemKindDefinitionTestHost.SampleKinds);
                registration.UseBattleContextFactory(contexts.Object);
                registration.UseGameItemFactory(items.Object);
                registration.UseGameQueueFactory(NewQueue);
                registration.UseGameRunnerFactory(runners.Object);
            }));
        }

        await using (var source = settings.WithWebHostBuilder(builder => builder.ConfigureServices(Compose)))
        {
            using var client = source.CreateClient();
            var server = source.Services.GetRequiredService<IServerApplication>();
            Assert.Same(snapshots, server.Store);
            using var accepted = await HttpApiTests.Post(client,
                """{"gameId":"demo","command":"CreateItem","args":{"kind":"Ship","id":"s","properties":{"Fuel":{"type":"int","value":12},"Owner":{"type":"string","value":"p"}}}}""",
                AuthenticationTests.Token("p", "demo"));
            Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
            var sourceHost = Assert.IsAssignableFrom<IManagedGameHost>(server.Runtime.Find("demo"));
            await sourceHost.Enqueue(VerifyShip).WaitAsync(Timeout);
        }
        Assert.False(File.Exists(path));
        Assert.Equal("demo", Assert.Single(snapshots.GameIds));

        await using (var destination = settings.WithWebHostBuilder(builder => builder.ConfigureServices(Compose)))
        {
            using var client = destination.CreateClient();
            var host = Assert.IsAssignableFrom<IManagedGameHost>(
                destination.Services.GetRequiredService<IServerApplication>().Runtime.Find("demo"));
            await host.Enqueue(VerifyShip).WaitAsync(Timeout);
        }

        contexts.Verify(factory => factory.Create("demo"), Times.Exactly(2));
        runners.Verify(factory => factory.Create(It.Is<IGame>(game => game.Id == "demo"),
            It.IsAny<IServerThread>(), It.IsAny<Func<bool>>()), Times.Exactly(2));
        Assert.Equal(2, queues.Count);
        Assert.NotSame(queues[0], queues[1]);
    }

    private static void VerifyShip()
    {
        var item = Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Storage.Get("s");
        Assert.Equal(12, item.GetProperty("Fuel"));
        Assert.Equal(false, item.GetProperty("Destroyed"));
        Assert.Equal(true, item.GetProperty("FactoryMarker"));
    }
}
