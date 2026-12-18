using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Lib;

namespace Platform.Tests;

public sealed class SubstitutionTests
{
    private sealed class Inline : IHandler<int, int>
    {
        public ValueTask<Outcome<int>> Execute(CallContext context, int value) =>
            new(new Outcome<int>.Success(value, context.CommandVersion));
    }

    private sealed class Deferred : IHandler<int, int>
    {
        public async ValueTask<Outcome<int>> Execute(CallContext context, int value)
        {
            await Task.Yield();
            return new Outcome<int>.Success(value, context.CommandVersion);
        }
    }

    private sealed class Wrong : IHandler<int, int>
    {
        public ValueTask<Outcome<int>> Execute(CallContext context, int value) =>
            new(new Outcome<int>.Success(value, 1));
    }

    private sealed class Module<T> : IApplicationModule where T : class, IHandler<int, int>
    {
        public string Id => "spec";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) =>
            registration.Provide<IHandler<int, int>, T>(Lifetime.Call, 2);
    }

    private sealed record Group(string Id, IReadOnlyList<IApplicationModule> Members) : IModuleGroup
    {
        public int SdkVersion => 1;
    }

    private sealed class Alternate : IServiceActivator
    {
        public object Create(System.Reflection.ConstructorInfo constructor, object?[] arguments)
            => Activator.CreateInstance(constructor.DeclaringType!, arguments)!;
    }

    private static async Task Contract(IApplicationModule module, bool alternate)
    {
        var builder = new ProfileBuilder().Add(alternate
            ? new Group("external", [module]) : new ModuleGroup("built-in", module));
        var profile = alternate ? builder.Build(new Alternate()) : builder.Build();
        await using var root = await profile.StartAsync();
        await using var instance = await SerialInstance<int, int>.CreateAsync(root, "spec", "one", new QueueScheduler(), 8, 2);
        static CallContext Call(int version, bool cancel = false) =>
            new("spec", "one", Guid.NewGuid(), "subject", version, cancellation: new CancellationToken(cancel));
        Assert.Equal(new Outcome<int>.Rejected(Failure.UnknownCommand), await instance.Execute(Call(1), 0));
        Assert.Equal(new Outcome<int>.Rejected(Failure.Canceled), await instance.Execute(Call(2, true), 1));
        Assert.Equal(new Outcome<int>.Success(3, 2), await instance.Execute(Call(2), 3));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Both_handlers_preserve_results_and_refusals(bool alternate)
    {
        await Contract(new Module<Inline>(), alternate);
        await Contract(new Module<Deferred>(), alternate);
    }

    [Fact]
    public async Task Specification_detects_a_provider_returning_the_wrong_version()
    {
        await Assert.ThrowsAsync<Xunit.Sdk.EqualException>(() => Contract(new Module<Wrong>(), true));
    }
}
