using Adapters.Execution;
using Platform.Contracts;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Fact]
    public async Task Only_matching_successor_can_recover_a_prepared_move_by_id()
    {
        var store = new FileStore(_directory);
        var id = Guid.NewGuid();
        await using var target = Start(store, Second);
        Assert.Throws<Rejection>(() => target.RecoverTransfer("operator", id));
        await using (var source = Start(store))
        {
            await Seed(source);
            source.Prepare("operator", id, Second.Node);
            Assert.Throws<Rejection>(() => source.RecoverTransfer("operator", id));
        }
        await using var wrong = new Instance(_root, Key, "other", Second, store, new LocalAccess());
        Assert.Throws<Rejection>(() => wrong.RecoverTransfer("operator", id));
        Assert.Throws<Rejection>(() => target.RecoverTransfer("alice", id));
        Assert.Throws<Rejection>(() => target.RecoverTransfer("operator", Guid.NewGuid()));
        target.RecoverTransfer("operator", id);
        target.RecoverTransfer("operator", id);
        await Balances(target, 10000, 0);
        await using var stale = Start(store);
        Assert.Equal(Failure.Conflict, (await stale.Invoke("alice", Pay(1))).Error);
    }
}
