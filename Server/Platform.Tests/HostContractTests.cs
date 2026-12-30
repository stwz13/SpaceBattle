using Platform.Contracts;
using Adapters.Execution;

namespace Platform.Tests;

public sealed class HostContractTests
{
    [Fact]
    public async Task Process_provider_returning_itself_is_released_once()
    {
        var app = new SessionStub();
        await using (var resources = new ResourceGroup())
        {
            var workers = resources.Own(new WorkerHost(1, 8, 8));
            var scope = resources.Own(await new ProfileBuilder().Add(app).Build().StartAsync());
            var session = await ApplicationLauncher.Start(scope.Get<IApplicationInstance>(),
                new WorkerAccess(workers), ["arg"], resources);
            Assert.Same(app, session);
            Assert.Equal("arg", Assert.Single(app.Arguments));
        }
        Assert.Equal(1, app.Releases);
    }

    [Fact]
    public async Task Snapshot_only_session_has_no_transfer_and_obeys_operator_policy()
    {
        var source = new SnapshotOnly();
        await using var session = new RegisteredSession(source, new ResourceGroup());
        var registry = new InstanceRegistry();
        var request = new SharedRequest("one", "save", Path: "copy", Hosted: true);
        var admin = new InstanceAccess(session, registry, "operator", new LocalAccess());
        var viewer = new InstanceAccess(session, registry, "viewer", new LocalAccess());
        Assert.Throws<UnauthorizedAccessException>(() => viewer.Snapshot(request));
        Assert.Throws<KeyNotFoundException>(() => admin.Transfer(request));
        await new SaveInstance().Execute(request, admin);
        Assert.Equal("copy", source.Path);
        IServerSession empty = new EmptySession(default);
        Assert.Throws<KeyNotFoundException>(() => empty.ForInstance("one"));
    }

    [Fact]
    public async Task Aggregate_access_keeps_authorization_and_registry_ownership()
    {
        var registry = new InstanceRegistry();
        var stub = new SessionStub();
        var request = new SharedRequest("one", "save", Hosted: true);
        var admin = new InstanceAccess(stub, registry, "operator", new LocalAccess());
        var viewer = new InstanceAccess(stub, registry, "viewer", new LocalAccess());
        await admin.Maintenance(request).SaveAsync("copy");
        await admin.Maintenance(request).TransferAsync(Guid.NewGuid(), "node");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => viewer.Maintenance(request).SaveAsync("copy"));
        registry.Add("one", new Address("app", "tenant", "one"), stub, _ => throw new InvalidOperationException());
        Assert.Same(stub, admin.Maintenance(request with { Hosted = false }));
        Assert.Throws<KeyNotFoundException>(() => admin.Recovery(request with { Hosted = false }));
    }

    private sealed class SnapshotOnly : IServerSession, IInstanceSnapshot
    {
        public string? Path { get; private set; }
        public CancellationToken Stopping => default;
        public T Capability<T>(string id) where T : class => this as T ?? throw new KeyNotFoundException(id);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public Task SaveAsync(string path)
        {
            Path = path;
            return Task.CompletedTask;
        }
    }
}
