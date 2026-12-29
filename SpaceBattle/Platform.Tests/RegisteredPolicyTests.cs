using Adapters.Execution;
using BookingFixture;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed class RegisteredPolicyTests
{
    private static readonly Lifetime Batch = new(80);

    private sealed class Rules : IApplicationModule, IFailurePolicy, IAuthorizationPolicy
    {
        public string Id => "rules";
        public int SdkVersion => 1;
        public Permission Permission => Permission.Export;
        public bool Allows(string subject) => subject == "auditor";
        public Failure Failure => Failure.Conflict;
        public bool RequiresQuarantine(Request request) => request.Schema == 3;

        public void Configure(IModuleRegistration registration)
        {
            registration.ProvideFactory<IAuthorizationPolicy, Rules>(() => this, Lifetime.Process, multiple: true);
            registration.ProvideFactory<IFailurePolicy, Rules>(() => this, Lifetime.Process, multiple: true);
        }
    }

    private sealed class BatchModule : IApplicationModule
    {
        public string Id => "batch";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) =>
            registration.ProvideFactory<object, object>(() => new object(), Batch);
    }

    [Fact]
    public async Task Custom_scope_obeys_ancestry_and_closes_once()
    {
        var hierarchy = new ScopeHierarchy((Lifetime.Process, Batch));
        Assert.True(hierarchy.CanDependOn(Batch, Lifetime.Process));
        Assert.False(hierarchy.CanDependOn(Batch, Lifetime.Call));
        Assert.False(hierarchy.CanOpen(Batch, Lifetime.Process));
        Assert.Throws<ArgumentException>(() => new ScopeHierarchy((Batch, Batch)));
        Assert.Throws<ArgumentException>(() => new ScopeHierarchy((Lifetime.Call, Lifetime.Process)));
        Assert.Throws<ArgumentNullException>(() => new ProfileBuilder(null!));
        using var root = new ProfileBuilder(hierarchy).Add(new BatchModule()).Build().Start();
        using var batch = root.Open(Batch);
        Assert.Same(batch.Get<object>(), batch.Get<object>());
        await using var other = await root.OpenAsync(Batch);
        Assert.NotSame(batch.Get<object>(), other.Get<object>());
        Assert.Throws<InvalidOperationException>(() => batch.OpenCall());
        batch.Dispose();
        Assert.Throws<ObjectDisposedException>(() => batch.Get<object>());
    }

    [Fact]
    public async Task Unknown_failure_is_normalized_on_execution_and_rejected_in_a_quarantined_snapshot()
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new BookingModule())
            .Build().StartAsync();
        var unknown = new Failure(999);
        var operations = Assert.IsType<Dictionary<string, IOperation>>(root.Get<IApplication>().Operations);
        operations.Add("Fault", new Operation<Schedule, string>((_, _, _) => true,
            (_, _, _, _) => throw new Rejection(unknown)));
        await using var api = new Instance(root, new Address("booking", "demo", "one"), "v2",
            new Owner("a", 1), new MemoryStore(), new LocalAccess(), false);
        var request = new Request(Guid.NewGuid(), "Fault", Wire.Write("A"));
        Assert.Equal(Failure.Internal, (await api.Invoke("alice", request)).Error);
        var snapshot = api.Export("operator");
        Assert.True(snapshot.Quarantined);
        var entry = Assert.Single(snapshot.Entries);
        snapshot.Entries[0] = entry with { Result = entry.Result! with { Error = unknown } };
        Assert.Throws<InvalidDataException>(() => api.ValidateSnapshot("operator", snapshot));
        Assert.Equal(Failure.Internal, Assert.Single(api.Export("operator").Entries).Result!.Error);
    }

    [Fact]
    public async Task Profile_policies_guard_export_and_validate_quarantine_after_restart()
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new BookingModule())
            .Add(new BookingVersions()).Add(new Rules()).Build().StartAsync();
        var store = new MemoryStore();
        Instance Open() => new(root, new Address("booking", "demo", "one"), "v2", new Owner("a", 1),
            store, new LocalAccess(), false);
        var request = new Request(Guid.NewGuid(), "Reserve", Wire.Write("A"), 3);
        await using (var first = Open())
        {
            Assert.False(first.Access.Allows(" ", Permission.Export));
            Assert.Throws<Rejection>(() => first.Export("operator"));
            Assert.Equal(Failure.Conflict, (await first.Invoke("alice", request)).Error);
            Assert.True(first.Export("auditor").Quarantined);
        }
        await using var second = Open();
        second.Recover();
        Assert.True(second.Export("auditor").Quarantined);
        second.Resume("operator", request.Id);
        Assert.False(second.Export("auditor").Quarantined);
    }
}
