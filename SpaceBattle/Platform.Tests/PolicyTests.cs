using Adapters.Execution;
using Adapters.Extensions;
using Applications.Ledger;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Fact]
    public async Task Profile_can_replace_duties_and_add_a_receipt_view_without_changing_execution()
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new LedgerModule())
            .Add(new ReceiptExtension()).Build().StartAsync();
        await using var api = new Instance(root, Key, "v1", First, new MemoryStore(), new LocalAccess(), false);
        var open = Cmd("OpenAccount", new Open("A", "GBP", "alice"));
        Assert.Equal(Failure.Forbidden, (await api.Invoke("admin", open)).Error);
        var reply = await api.Invoke("manager", open);
        Assert.Null(reply.Error);
        Assert.NotNull(reply.Value);
        var lookup = new Request(open.Id, "Redacted", "{}");
        Assert.Equal(Failure.Forbidden, (await api.Invoke("alice", lookup)).Error);
        Assert.Equal(reply with { Value = null }, await api.Invoke("manager", lookup));
        Assert.Equal(reply, await api.Invoke("manager", lookup with { Name = "GetOperation" }));
        Assert.Equal(Failure.UnknownCommand, (await api.Invoke("manager", lookup with { Name = "redacted" })).Error);
        var snapshot = api.Export("operator");
        api.ValidateSnapshot("operator", snapshot);
        var entry = Assert.Single(snapshot.Entries);
        snapshot.Entries[0] = entry with { Request = lookup, Fingerprint = Wire.Hash(lookup) };
        Assert.Throws<InvalidDataException>(() => api.ValidateSnapshot("operator", snapshot));
    }

    [Fact]
    public async Task Reserved_receipt_name_cannot_shadow_an_application_command()
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new LedgerModule()).Build().StartAsync();
        var operations = Assert.IsType<Dictionary<string, IOperation>>(root.Get<IApplication>().Operations);
        operations.Add("GetOperation", operations["OpenAccount"]);
        Assert.Throws<InvalidOperationException>(() =>
            new Instance(root, Key, "v1", First, new MemoryStore(), new LocalAccess(), false));
    }

    [Fact]
    public void Access_strategies_share_permission_boundaries()
    {
        IAccess[] strategies = [new LocalAccess(), new StaffAccess(), new PermissionProfile(
            [Permission.Execute], ("operator", [Permission.Manage]))];
        foreach (var access in strategies)
        {
            Assert.True(access.Allows("operator", Permission.Manage));
            Assert.False(access.Allows("Operator", Permission.Manage));
            Assert.True(access.Allows("user", Permission.Execute));
            Assert.False(access.Allows("operator", (Permission)999));
            Assert.False(access.Allows(" ", Permission.Execute));
        }
        Assert.False(strategies[1].Allows("guest", Permission.View));
        Assert.True(strategies[0].Allows("guest", Permission.View));
    }
}
