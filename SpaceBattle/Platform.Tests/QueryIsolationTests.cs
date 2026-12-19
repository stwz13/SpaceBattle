using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    private sealed class ViewModule : IApplicationModule, IApplication
    {
        public string Id => "view";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) =>
            registration.Provide<IApplication, ViewModule>(Lifetime.Process);
        public Type StateType => typeof(List<int>);
        public object Create() => new List<int>();
        public void Validate(object state) { }
        public Func<long> ReadVersion { get; set; } = () => -1;
        public IReadOnlyDictionary<string, IOperation> Operations => new Dictionary<string, IOperation>
        {
            ["add"] = new Operation<List<int>, int>((_, _, _) => true, (list, _, n, _) => { list.Add(n); return n; }),
            ["view"] = new Operation<List<int>, int>((_, user, _) => user == "reader",
                (_, _, _, _) => ReadVersion(), query: true)
        };
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Read_can_access_storage_and_handler_failure_does_not_retry(bool disk)
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new ViewModule()).Build().StartAsync();
        var app = Assert.IsType<ViewModule>(root.Get<IApplication>());
        IJournalStore store = disk ? new FileStore(_directory) : new MemoryStore();
        await using var api = new Instance(root, Key with { Application = "view" }, "v1", First, store, new LocalAccess(), disk);
        Assert.Null((await api.Invoke("user", Cmd("add", 1))).Error);
        app.ReadVersion = () => api.Export("operator").Version;
        var result = await api.Invoke("reader", Cmd("view", 1)).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("1", result.Value);
        Assert.Equal(1, result.Version);
        var calls = 0;
        app.ReadVersion = () => { calls++; throw new IOException(); };
        Assert.Equal(Failure.Forbidden, (await api.Invoke("user", Cmd("view", 1))).Error);
        Assert.Equal(Failure.Internal, (await api.Invoke("reader", Cmd("view", 1))).Error);
        Assert.Equal(1, calls);
        Assert.Single(api.Export("operator").Entries);
    }
}
