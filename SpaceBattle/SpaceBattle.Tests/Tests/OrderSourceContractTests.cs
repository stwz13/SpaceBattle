using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class OrderSourceContractTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Program_And_Recorded_Sources_Keep_Identity_And_Respect_Cancellation(bool recorded)
    {
        var player = new PlayerIdentity("one", "game", false);
        var order = new ProgramOrder("item", "move", null);
        Task<ProgramOrder?> Read(PlayerIdentity identity, CancellationToken token) =>
            token.IsCancellationRequested ? Task.FromCanceled<ProgramOrder?>(token)
                : Task.FromResult(identity == player ? order : null);
        var programs = new Mock<IProgramOrderFlow>(MockBehavior.Strict);
        programs.Setup(p => p.ReadOrder(It.IsAny<PlayerIdentity>(), It.IsAny<CancellationToken>()))
            .Returns((PlayerIdentity identity, CancellationToken token) => Read(identity, token));
        IOrderSource source = recorded ? new ProgramOrderSource(Read)
            : new ProgramOrderSourceFactory().Create(player.GameId, programs.Object);
        Assert.Same(order, await source.Read(player, default));
        Assert.Null(await source.Read(player with { PlayerId = "other" }, default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.Read(player, new CancellationToken(true)));
    }
}
