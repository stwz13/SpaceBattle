using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class CollisionReactionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task First_Matching_Reaction_Wins_And_Retirement_Requires_Success(bool fail)
    {
        await using var fixture = new RuntimeFixture(1);
        using var scope = fixture.Scope.Enter();
        var source = Mock.Of<IGameItem>();
        var target = Mock.Of<IGameItem>();
        var calls = new List<string>();
        var reaction = new Mock<ICollisionReaction>();
        reaction.Setup(r => r.Select(source, target)).Returns(new CallbackCommand(() =>
        {
            calls.Add("zone");
            if (fail) throw new InvalidOperationException();
        }));
        var last = new Mock<ICollisionReaction>(MockBehavior.Strict);
        RegisterIoCDependencyCollisionReactions.Register(() => [Mock.Of<ICollisionReaction>(), reaction.Object, last.Object]);
        var services = new Mock<IGamePluginServices> { CallBase = true };
        var command = RegisterIoCDependencyCollisionReactions.Contact(services.Object, source, target,
            () => throw new Exception("unexpected fallback"), () => calls.Add("retired"));
        if (fail) Assert.Throws<InvalidOperationException>(command.Execute);
        else command.Execute();
        Assert.Equal(fail ? ["zone"] : new[] { "zone", "retired" }, calls);
        last.VerifyNoOtherCalls();
    }
}
