using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class OptionalHostServicesTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("127.0.0.1", true)]
    [InlineData("::ffff:127.0.0.1", true)]
    [InlineData("::ffff:192.0.2.1", false)]
    public void Shutdown_Requires_Loopback_On_Plain_Http(string? address, bool allowed)
    {
        const string token = "server-stop-test-operator-token-012345";
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Server:Shutdown:OperatorToken"] = token;
        var context = new DefaultHttpContext();
        context.Request.Headers.Authorization = $"Bearer {token}";
        context.Connection.RemoteIpAddress = address is null ? null : IPAddress.Parse(address);
        var denial = new ServerStopAccess(config).Denial(context);
        if (allowed) Assert.Null(denial);
        else Assert.Equal(403, Assert.IsAssignableFrom<IStatusCodeHttpResult>(denial).StatusCode);
    }

    [Fact]
    public void Separate_Result_Path_Opens_An_Independent_Archive()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        Assert.Throws<ArgumentException>(() => BattleArchiveConfiguration.Open(path, path + Path.DirectorySeparatorChar));
        Assert.IsType<SnapshotBattleResultStore>(BattleArchiveConfiguration.Open(path, path + ".results"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Presentation_Honors_Optional_Archive_And_Lobby_Services(bool supplied)
    {
        var services = new ServiceCollection();
        var cleanup = new Mock<IGameRoomCleanup>();
        var archive = new Mock<IBattleResultStore>();
        services.AddSingleton(new ServerOptions());
        if (supplied)
        {
            services.AddSingleton(cleanup.Object);
            services.AddSingleton(archive.Object);
        }
        new BattlePresentationHostModule().Configure(services, new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var registration = new ServerExtensionRegistration();
        provider.GetRequiredService<IServerExtension>().Configure(registration);
        registration.NotifyGameReleased("demo");
        cleanup.Verify(lobby => lobby.Forget("demo"), supplied ? Times.Once() : Times.Never());

        var fallback = provider.GetRequiredService<IHttpGameProjectionFallback>();
        var player = new PlayerIdentity("p", "demo", false);
        var custom = GameProjections.ProgramTurn;
        Assert.Null(await fallback.Read(custom, player, default));
        Assert.Null(await fallback.Read(GameProjections.Result, player, default));
        archive.Verify(store => store.Find("demo"), supplied ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task Expiry_Aborts_A_Prepared_Arrival_Only_Once()
    {
        var arrival = new Mock<IGameArrival>();
        var remote = new Mock<IRemoteServer>();
        remote.Setup(server => server.Receive("snapshot")).ReturnsAsync(arrival.Object);
        var input = new Mock<IGameInputFacade>();
        input.Setup(reader => reader.ReadSnapshot("snapshot")).Returns(new GameSnapshotInput("demo", [], [], null));
        var transfers = new IncomingTransfers(() => remote.Object, new PeerTransferOptions { PreparedLifetime = TimeSpan.Zero },
            TimeProvider.System, NullLogger<IncomingTransfers>.Instance, input.Object);
        var id = Guid.NewGuid();
        await transfers.Prepare(id, new PeerPreparation("snapshot"));
        transfers.Expire();
        transfers.Expire();
        arrival.Verify(game => game.Abort(), Times.Once);
        Assert.False(transfers.Commit(id, []));
    }

    [Fact]
    public async Task Proxy_Passes_Empty_Paths_And_Propagates_Errors_After_Response_Start()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        new TransferredGameProxy(new UnavailableLocation(), Mock.Of<IHttpClientFactory>()).Map(app);
        app.Run(context => { context.Response.StatusCode = 204; return Task.CompletedTask; });
        var pipeline = ((IApplicationBuilder)app).Build();
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = default;
        await pipeline(context);
        Assert.Equal(204, context.Response.StatusCode);

        var request = new Mock<HttpRequest>();
        request.SetupGet(r => r.Path).Returns(default(PathString));
        request.SetupGet(r => r.Method).Returns(HttpMethods.Post);
        var absent = new Mock<HttpContext>();
        absent.SetupGet(c => c.Request).Returns(request.Object);
        absent.SetupGet(c => c.Response).Returns(new DefaultHttpContext().Response);
        await pipeline(absent.Object);
        Assert.Equal(204, absent.Object.Response.StatusCode);

        var started = new DefaultHttpContext();
        started.Features.Set<IHttpResponseFeature>(Mock.Of<IHttpResponseFeature>(feature => feature.HasStarted));
        started.Request.Method = "GET";
        started.Request.Path = "/games/demo/state";
        await Assert.ThrowsAsync<HttpRequestException>(() => pipeline(started));
    }

    private sealed class UnavailableLocation : IGameLocation
    {
        public bool HasRecoveredRoutes => true;
        public bool Recovered(string id) => true;
        public Task<Uri?> Locate(string id, CancellationToken cancellation) => throw new HttpRequestException();
    }
}
