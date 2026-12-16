using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class RoleActionTests
{
    [Fact]
    public void Invalid_Roles_And_Missing_Policy_Reject_Before_Composition()
    {
        var role = new ActionRole<int>("slot", "place", number => number.ToString());
        Assert.Throws<ArgumentException>(() => new RoleAction<int>([]));
        Assert.Throws<ArgumentException>(() => new RoleAction<int>([role, role]));
        var action = new RoleAction<int>([role]);
        Assert.Throws<ArgumentNullException>(() => action.Bind("alice", 3, (_, _) => throw new Exception(),
            null!, _ => throw new Exception()));
    }

    [Fact]
    public void Alternative_Policy_Rechecks_Permission_On_Every_Execution()
    {
        var item = Mock.Of<IGameItem>();
        var policy = new Mock<IAuthorizationPolicy>(MockBehavior.Strict);
        policy.SetupSequence(p => p.IsAllowed("alice", "place", item)).Returns(true).Returns(false);
        var count = 0;
        var action = new RoleAction<int>([new("slot", "place", index => $"cell-{index}")]);
        var command = action.Bind("alice", 3, (_, id) => id == "cell-3" ? item : throw new Exception(), policy.Object,
            context =>
            {
                Assert.Same(item, context.GetItem("slot"));
                count++;
                return new CallbackCommand(() => count++);
            });
        command.Execute();
        Assert.Throws<UnauthorizedAccessException>(command.Execute);
        Assert.Equal(2, count);
    }
}
