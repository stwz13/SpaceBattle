using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed class ProfileTests
{
    private sealed record Module(string Id, Action<IModuleRegistration> Register, int SdkVersion = 1) : IApplicationModule
    {
        public void Configure(IModuleRegistration registration) => Register(registration);
    }

    private sealed record External(string Id, IReadOnlyList<IApplicationModule> Members) : IModuleGroup
    {
        public int SdkVersion => 1;
    }

    [Fact]
    public void Direct_group_configuration_visits_each_member_in_order()
    {
        var trace = new List<string>();
        IApplicationModule[] members = [new Module("a", _ => trace.Add("a")), new Module("b", _ => trace.Add("b"))];
        IApplicationModule external = new External("external", members);
        external.Configure(null!);
        new ModuleGroup("local", members).Configure(null!);
        Assert.Equal(["a", "b", "a", "b"], trace);
    }

    [Fact]
    public void External_groups_cannot_bypass_validation()
    {
        var members = new List<IApplicationModule>();
        var group = new External("external", members);
        var builder = new ProfileBuilder().Add(new ModuleGroup("root", group));
        members.Add(group);
        Assert.Contains("cycle root -> external -> external", Assert.Throws<InvalidOperationException>(() => builder.Build()).Message);
        members[0] = new Module("bad", _ => { }, 2);
        Assert.Contains("root -> external -> bad", Assert.Throws<InvalidOperationException>(() => builder.Build()).Message);
        members[0] = new Module("ok", r => r.Provide<Root, Root>(Lifetime.Process));
        var profile = builder.Build();
        members.Add(members[0]);
        Assert.Contains("Duplicate", Assert.Throws<InvalidOperationException>(() => builder.Build()).Message);
        using var root = profile.Start();
        Assert.NotNull(root.Get<Root>());
    }

    private sealed class Factory : IServiceActivator
    {
        public int Count { get; private set; }
        public object Create(System.Reflection.ConstructorInfo constructor, object?[] arguments)
        {
            Count++;
            return constructor.Invoke(arguments);
        }
    }

    [Fact]
    public void Alternate_factory_uses_the_same_plan_and_cache()
    {
        var factory = new Factory();
        using var root = new ProfileBuilder().Add(new Module("custom", r =>
        {
            r.Provide<Root, Root>(Lifetime.Process);
            r.Provide<State, State>(Lifetime.Instance);
        })).Build(factory).Start();
        using var child = root.OpenInstance();
        Assert.Same(root.Get<Root>(), child.Get<State>().Owner);
        Assert.Same(child.Get<State>(), child.Get<State>());
        Assert.Equal(2, factory.Count);
    }

    private sealed class Root;
    private sealed class State(Root root) { public Root Owner => root; }
    private sealed class Request([Requires(2)] State state, object[] all, string? optional = null)
    {
        public State State => state;
        public object[] All => all;
        public string? Optional => optional;
    }
    private sealed class Loop(Loop self) { public Loop Self => self; }
    private sealed class Log { public List<string> Events { get; } = []; }
    private sealed class First(Log log) : IDisposable
    {
        public Log Log => log;
        public void Dispose() => log.Events.Add("first");
    }
    private sealed class Second(First first) : IDisposable
    {
        public void Dispose() => first.Log.Events.Add("second");
    }
    private sealed class Broken { public Broken() => throw new InvalidOperationException(); }

    [Fact]
    public void Scopes_isolate_state_and_resolve_declared_versions_in_order()
    {
        var builder = new ProfileBuilder().Add(new ModuleGroup("pack", new Module("base", r =>
        {
            r.Provide<Root, Root>(Lifetime.Process);
            r.Provide<object, Root>(Lifetime.Process, multiple: true);
            r.Provide<object, Log>(Lifetime.Process, multiple: true);
        }), new Module("consumer", r =>
        {
            r.Provide<Request, Request>(Lifetime.Call);
            r.Provide<State, State>(Lifetime.Instance, 2);
        })));
        var profile = builder.Build();
        builder.Add(new Module("base", _ => { }));
        Assert.Throws<InvalidOperationException>(() => builder.Build());
        using var root = profile.Start();
        using var another = profile.Start();
        Assert.NotSame(root.Get<Root>(), another.Get<Root>());
        Assert.Throws<InvalidOperationException>(() => root.OpenCall());
        Assert.Throws<InvalidOperationException>(() => root.Get<Request>());
        using var a = root.OpenInstance();
        using var b = root.OpenInstance();
        using var call = a.OpenCall();
        var request = call.Get<Request>();
        Assert.Same(a.Get<State>(2), request.State);
        Assert.NotSame(request.State, b.Get<State>(2));
        Assert.Same(root.Get<Root>(), request.State.Owner);
        Assert.Null(request.Optional);
        Assert.Collection(request.All, x => Assert.IsType<Root>(x), x => Assert.IsType<Log>(x));
    }

    [Fact]
    public void Composition_rejects_bad_graphs_before_activation()
    {
        static void Reject(Action<IModuleRegistration> configure) =>
            Assert.Throws<InvalidOperationException>(() => new ProfileBuilder().Add(new Module("bad", configure)).Build());
        Reject(r => r.Provide<State, State>(Lifetime.Process));
        Reject(r => r.Provide<Loop, Loop>(Lifetime.Instance));
        Reject(r => { r.Provide<Root, Root>(Lifetime.Process); r.Provide<Root, Root>(Lifetime.Process); });
        Reject(r => { r.Provide<Root, Root>(Lifetime.Call); r.Provide<State, State>(Lifetime.Instance); });
        Reject(r => { r.Provide<Root, Root>(Lifetime.Process, 2); r.Provide<State, State>(Lifetime.Instance); });
        Assert.Throws<InvalidOperationException>(() => new ProfileBuilder().Add(new Module("old", _ => { }, 0)).Build());
    }

    [Fact]
    public void Partial_start_disposes_dependencies_in_reverse_order()
    {
        using var scope = new ProfileBuilder().Add(new Module("fail", r =>
        {
            r.Provide<Log, Log>(Lifetime.Process);
            r.Provide<Second, Second>(Lifetime.Instance);
            r.Provide<First, First>(Lifetime.Instance);
            r.Provide<Broken, Broken>(Lifetime.Instance);
        })).Build().Start();
        Assert.Throws<System.Reflection.TargetInvocationException>(() => scope.OpenInstance());
        Assert.Equal(["second", "first"], scope.Get<Log>().Events);
    }
}
