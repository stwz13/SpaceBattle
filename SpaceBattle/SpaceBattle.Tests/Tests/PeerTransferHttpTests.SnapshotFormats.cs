using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class PeerTransferHttpTests
{
    [Fact]
    public async Task A_Registered_Snapshot_Format_Survives_Transfer_Between_Http_Hosts()
    {
        var format = new AlternateSnapshotFormat();
        await using var target = new Host("other", configure: services => services.AddShared<IGameInputFormatReader>(format));
        await using var source = new Host("demo", () => target.Server.CreateHandler(), configure: services =>
        {
            services.AddShared<IGameInputFormatReader>(format);
            services.AddShared<IGameSnapshotFormatWriter>(format);
        });
        using var client = source.CreateClient();
        await CreateShip(client, "before", 19);
        var sourceHost = Assert.IsAssignableFrom<IManagedGameHost>(source.Runtime.Find("demo"));
        await sourceHost.Enqueue(() => Assert.Equal(19, Fuel("before"))).WaitAsync(Timeout);
        Assert.StartsWith("#!spacebattle-format encoded-test\n", await Snapshot(source));
        using var transfer = await StartTransfer(client).WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.NoContent, transfer.StatusCode);
        var restored = Assert.IsAssignableFrom<IManagedGameHost>(target.Runtime.Find("demo"));
        await CreateShip(client, "after", 31);
        await restored.Enqueue(() =>
        {
            Assert.Equal(19, Fuel("before"));
            Assert.Equal(31, Fuel("after"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public void A_Snapshot_Writer_Requires_A_Matching_Reader()
    {
        var options = new ServerOptions { ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings() };
        Assert.Throws<ArgumentException>("writer", () => TestServerComposition.Create(options,
            snapshots: null, configureCommands: null, log: null, modules: [], input: GameInputFacade.Default,
            snapshotWriter: new AlternateSnapshotFormat()));
    }
}
