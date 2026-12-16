using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class ProgramOrderSessionTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly PlayerIdentity Player = new("alice", "game", false);

    [Fact]
    public async Task Close_Cancels_Current_Turn_And_Shares_Cleanup_Until_Reopened()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var runtime = new Mock<IPlayerProgramSession>();
        runtime.Setup(s => s.Run("source", It.IsAny<ProgramTurn>(), It.IsAny<CancellationToken>())).Returns(answer.Task);
        runtime.Setup(s => s.DisposeAsync()).Returns(new ValueTask(release.Task));
        var session = Open(runtime.Object, Timeout);
        var turn = session.ReadOrder(Player, default);
        var close = session.CloseSessions();
        try
        {
            Assert.Same(close, session.CloseSessions());
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => turn.WaitAsync(Timeout));
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.ReadOrder(Player, default));
        }
        finally
        {
            release.TrySetResult();
            answer.TrySetResult("null");
            await close.WaitAsync(Timeout);
        }
        runtime.Verify(s => s.DisposeAsync(), Times.Once);
        Assert.Null(await session.ReadOrder(Player, default).WaitAsync(Timeout));
        await session.CloseSessions().WaitAsync(Timeout);
    }

    [Fact]
    public async Task Ignored_Cancellation_Does_Not_Let_Late_Answer_Through()
    {
        var answer = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var runtime = new Mock<IPlayerProgramSession>();
        runtime.Setup(s => s.Run("source", It.IsAny<ProgramTurn>(), It.IsAny<CancellationToken>())).Returns(answer.Task);
        var session = Open(runtime.Object, TimeSpan.FromMilliseconds(100));
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.ReadOrder(Player, default).WaitAsync(Timeout));
            runtime.Verify(s => s.Run("source", It.IsAny<ProgramTurn>(), It.IsAny<CancellationToken>()), Times.Once);
        }
        finally
        {
            answer.TrySetResult("null");
            await session.CloseSessions().WaitAsync(Timeout);
        }
    }

    [Fact]
    public async Task Oversized_Utf8_Response_Fails_Before_Parsing()
    {
        var runtime = new Mock<IPlayerProgramSession>();
        runtime.Setup(s => s.Run("source", It.IsAny<ProgramTurn>(), It.IsAny<CancellationToken>())).ReturnsAsync("абв");
        var session = Open(runtime.Object, Timeout);
        var error = await Assert.ThrowsAsync<PlayerProgramException>(() => session.ReadOrder(Player, default).WaitAsync(Timeout));
        Assert.Contains("output limit", error.Message);
        await session.CloseSessions().WaitAsync(Timeout);
    }

    private static IProgramOrderSession Open(IPlayerProgramSession runtime, TimeSpan timeout)
    {
        var language = new Mock<IPlayerProgramSessionLanguage>(MockBehavior.Strict);
        language.SetupGet(l => l.Name).Returns("fake");
        language.Setup(l => l.Open("game", "alice")).Returns(runtime);
        var game = new Mock<IPlayerProgramGame>(MockBehavior.Strict);
        game.Setup(g => g.ReadTurn(Player, It.IsAny<CancellationToken>())).ReturnsAsync(new ProgramTurn("game", "alice"));
        var limits = Mock.Of<IProgramSessionLimits>(l => l.ExecutionTimeout == timeout);
        var factory = new ProgramOrderSessionFactory(limits, [language.Object], game.Object,
            new PlayerProgramLimits(100, 4, 8), new JsonProgramOrderReader());
        var store = new MemoryPlayerProgramStore();
        store.Save("alice", new PlayerProgram("fake", "source"));
        return factory.Open(store);
    }
}
