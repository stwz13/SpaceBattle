using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class DelegatedAccessTests
{
    [Fact]
    public void Queued_command_rechecks_each_role_after_expiry_and_revocation()
    {
        var sender = Mock.Of<IGameItem>();
        var recipient = Mock.Of<IGameItem>();
        long step = 1;
        var grant = new AccessWindow("game", "send", ["alice", "bob"], 2, 4, AuthorizationDecision.Allow);
        var receive = new List<AccessWindow> { grant with { Action = "receive" } };
        var delegated = new DelegatedAccessRule("game", ["alice", "bob"], () => step,
            item => item == sender ? [grant] : receive);
        var policy = new AuthorizationPolicy([delegated]);
        var calls = 0;
        var command = new RoleAction<int>([new("source", "send", _ => "a"), new("target", "receive", _ => "b")])
            .Bind("bob", 1, (_, id) => id == "a" ? sender : recipient, policy, _ => new CallbackCommand(() => calls++));
        Assert.Throws<UnauthorizedAccessException>(command.Execute);
        step = 2;
        command.Execute();
        receive.Clear();
        Assert.Throws<UnauthorizedAccessException>(command.Execute);
        receive.Add(grant with { Action = "receive" });
        step = 4;
        Assert.Throws<UnauthorizedAccessException>(command.Execute);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Visibility_grants_do_not_extend_to_control_or_to_another_party()
    {
        var item = Mock.Of<IGameItem>();
        var read = new AccessWindow("a", "view", ["alice", "eve"], 0, 3, AuthorizationDecision.Allow);
        var grants = new List<AccessWindow> { read, read with { Decision = AuthorizationDecision.Abstain } };
        IAuthorizationPolicy Create(string id) => new AuthorizationPolicy([
            new DelegatedAccessRule(id, ["alice", "bob"], () => 1, _ => grants)]);
        var policy = Create("a");
        Assert.True(policy.IsAllowed("alice", "view", item));
        Assert.False(policy.IsAllowed("bob", "view", item));
        Assert.False(policy.IsAllowed("eve", "view", item));
        Assert.False(policy.IsAllowed("alice", "control", item));
        Assert.False(Create("b").IsAllowed("alice", "view", item));
        grants.Add(read with { Decision = AuthorizationDecision.Deny });
        Assert.False(policy.IsAllowed("alice", "view", item));
    }
}
