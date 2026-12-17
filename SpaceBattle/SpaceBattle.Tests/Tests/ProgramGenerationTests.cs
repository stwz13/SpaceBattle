using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ProgramGenerationTests
{
    [Fact]
    public async Task Unavailable_Session_Is_Released_Once_And_Next_Generation_Uses_Fresh_Sessions()
    {
        var timeout = TimeSpan.FromSeconds(10);
        var player = new PlayerIdentity("a", "arena", false);
        var other = new PlayerIdentity("b", "arena", false);
        var store = new MemoryPlayerProgramStore();
        store.Save("a", new PlayerProgram("sandbox", "one"));
        store.Save("b", new PlayerProgram("sandbox", "two"));
        var game = new Mock<IPlayerProgramGame>(MockBehavior.Strict);
        game.Setup(g => g.ReadTurn(It.IsAny<PlayerIdentity>(), It.IsAny<CancellationToken>()))
            .Returns((PlayerIdentity p, CancellationToken _) => Task.FromResult(new ProgramTurn(p.GameId, p.PlayerId)));
        var language = new Mock<IPlayerProgramSessionLanguage>(MockBehavior.Strict);
        language.SetupGet(l => l.Name).Returns("sandbox");

        Mock<IPlayerProgramSession> Session(string source, bool unavailable = false)
        {
            var session = new Mock<IPlayerProgramSession>(MockBehavior.Strict);
            var run = session.Setup(s => s.Run(source, It.IsAny<ProgramTurn>(), It.IsAny<CancellationToken>()));
            if (unavailable) run.ThrowsAsync(new ProgramSandboxUnavailableException("offline"));
            else run.ReturnsAsync("""{"id":"ship","action":"Move"}""");
            session.Setup(s => s.DisposeAsync()).Returns(ValueTask.CompletedTask);
            return session;
        }

        var offline = Session("one", unavailable: true);
        var online = Session("two");
        var restarted = Session("one");
        language.SetupSequence(l => l.Open("arena", "a")).Returns(offline.Object).Returns(restarted.Object);
        language.Setup(l => l.Open("arena", "b")).Returns(online.Object);
        var flow = new SessionProgramOrderFlow(store, new PlayerProgramSessions(timeout), [language.Object], game.Object,
            new PlayerProgramLimits(100, 100, 4), new JsonProgramOrderReader());

        await Assert.ThrowsAsync<ProgramSandboxUnavailableException>(() => flow.ReadOrder(player, default).WaitAsync(timeout));
        Assert.Equal("ship", (await flow.ReadOrder(other, default).WaitAsync(timeout))!.Id);
        await flow.CloseSessions().WaitAsync(timeout);
        Assert.Equal("Move", (await flow.ReadOrder(player, default).WaitAsync(timeout))!.Action);
        await flow.CloseSessions().WaitAsync(timeout);
        await flow.CloseSessions().WaitAsync(timeout);
        foreach (var session in new[] { offline, online, restarted })
            session.Verify(s => s.DisposeAsync(), Times.Once);
        game.Verify(g => g.SendOrder(It.IsAny<PlayerIdentity>(), It.IsAny<ProgramOrder>()), Times.Never);
    }
}
