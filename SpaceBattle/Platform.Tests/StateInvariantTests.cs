using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    private sealed class Counter
    {
        public int Value { get; set; }
    }

    private sealed class CounterApp : IApplication
    {
        public Type StateType => typeof(Counter);
        public int Initial { get; set; }
        public object Create() => new Counter { Value = Initial };
        public void Validate(object state)
        {
            if (((Counter)state).Value < 0) throw new Rejection(Failure.InvalidInput);
        }
        public IReadOnlyDictionary<string, IOperation> Operations { get; } =
            new Dictionary<string, IOperation>
            {
                ["set"] = new Operation<Counter, int>((_, _, _) => true, (state, _, value, _) => state.Value = value)
            };
    }

    private sealed class CounterModule : IApplicationModule
    {
        public string Id => "counter";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) => registration.Provide<IApplication, CounterApp>(Lifetime.Process);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Invalid_state_is_never_committed(bool file)
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new CounterModule()).Build().StartAsync();
        var address = new Address("counter", "tenant", "id");
        IJournalStore store = file ? new FileStore(_directory) : new MemoryStore();
        await using var instance = new Instance(root, address, "pkg", First, store, new LocalAccess(), file);
        var app = Assert.IsType<CounterApp>(root.Get<IApplication>());
        app.Initial = -1;
        Assert.Equal(Failure.InvalidInput, (await instance.Invoke("admin", Cmd("set", 3))).Error);
        Assert.True(store.Transact<bool>(address, current => (current == null, null)));
        app.Initial = 0;
        Assert.Equal(1, (await instance.Invoke("admin", Cmd("set", 7))).Version);
        var invalid = Cmd("set", -1);
        var error = await instance.Invoke("admin", invalid);
        Assert.Equal(Failure.InvalidInput, error.Error);
        Assert.Equal(error, await instance.Invoke("admin", invalid));
        var journal = instance.Export("operator");
        Assert.Equal(1, journal.Version);
        Assert.Equal(7, Wire.Read<Counter>(journal.State).Value);
        instance.ValidateSnapshot("operator", journal);
        var ids = new List<string>();
        instance.Deliver(new CallbackSink(ids.Add));
        Assert.Single(ids);
        Assert.Equal(2, (await instance.Invoke("admin", Cmd("set", 1))).Version);
    }
}
