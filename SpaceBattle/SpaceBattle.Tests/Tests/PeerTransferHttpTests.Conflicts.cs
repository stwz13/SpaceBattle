using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class PeerTransferHttpTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_Duplicate_Game_Reports_The_Same_Conflict_For_Both_Transports(bool useHttp)
    {
        await using var target = new Host("demo");
        using var targetClient = target.CreateClient();
        await using var source = new Host("demo", () => target.Server.CreateHandler());
        var snapshot = await Snapshot(source);
        IRemoteServer remote = useHttp
            ? source.Services.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>()["target"]
            : target.Runtime;

        await Assert.ThrowsAsync<TransferConflictException>(() => remote.Receive(snapshot).WaitAsync(Timeout));
        using var player = source.CreateClient();
        using var rejected = await StartTransfer(player).WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Equal(RunningHostPhase.Instance, Assert.IsAssignableFrom<IManagedGameHost>(source.Runtime.Find("demo")).State);
        Assert.Equal(RunningHostPhase.Instance, Assert.IsAssignableFrom<IManagedGameHost>(target.Runtime.Find("demo")).State);
    }
}
