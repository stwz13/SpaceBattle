using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class StoppedServerOperationTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Removing_A_Worker_After_Shutdown_Rejects_The_Request_Before_Evacuation()
    {
        await using var target = new RuntimeFixture(threads: 1);
        var server = Assert.IsAssignableFrom<IServer>(target.Runtime.Server);
        var worker = Assert.Single(server.Threads).Id;
        await server.SoftStop().WaitAsync(Timeout);
        var evacuations = 0;

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => server.RemoveThread(worker, _ =>
        {
            evacuations++;
            return Task.CompletedTask;
        }));

        Assert.Equal("The server is not running.", failure.Message);
        Assert.Equal(0, evacuations);
    }

    [Fact]
    public async Task Pending_Arrival_Cannot_Commit_After_The_Target_Stops()
    {
        await using var target = new RuntimeFixture();
        GameTransferTests.Configure(target);
        var arrival = await target.Runtime.Receive("""{"gameId":"incoming","items":[],"commands":[]}""");
        await target.Runtime.Server.SoftStop().WaitAsync(Timeout);

        var failure = Assert.Throws<InvalidOperationException>(() => arrival.Commit([]));

        Assert.Equal("Application is not running.", failure.Message);
        Assert.False(arrival.IsCommitted);
        Assert.Empty(target.Runtime.Games);
        arrival.Abort();
    }
}
