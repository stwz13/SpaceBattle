using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Lib;

namespace Platform.Tests;

public sealed class VersionTests
{
    private sealed class One : IHandler<int, int>
    {
        public int Count { get; private set; }
        public ValueTask<Outcome<int>> Execute(CallContext context, int command)
            => new(new Outcome<int>.Success(1, ++Count));
    }

    private sealed class Two : IHandler<int, int>
    {
        public int Count { get; private set; }
        public ValueTask<Outcome<int>> Execute(CallContext context, int command)
            => new(new Outcome<int>.Success(2, ++Count));
    }

    private sealed class Versions : IApplicationModule
    {
        public string Id => "versions";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration)
        {
            registration.Provide<IHandler<int, int>, One>(Lifetime.Process);
            registration.Provide<IHandler<int, int>, Two>(Lifetime.Process, 2);
        }
    }

    private sealed class SecondOnly : IApplicationModule
    {
        public string Id => "second";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) =>
            registration.Provide<IHandler<int, int>, Two>(Lifetime.Instance, 2);
    }

    [Fact]
    public async Task Missing_entry_fails_before_publication_and_version_two_can_stand_alone()
    {
        using var empty = new ProfileBuilder().Build().Start();
        Assert.Throws<InvalidOperationException>(() =>
            new SerialInstance<int, int>(empty, "a", "i", new QueueScheduler(), 1));
        using var root = new ProfileBuilder().Add(new SecondOnly()).Build().Start();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SerialInstance<int, int>.CreateAsync(root, "a", "i", new QueueScheduler(), 1, 1).AsTask());
        await using var target = await SerialInstance<int, int>.CreateAsync(root, "a", "i", new QueueScheduler(), 1, 2);
        Assert.Equal(new Outcome<int>.Success(2, 1),
            await target.Execute(new CallContext("a", "i", Guid.NewGuid(), "s", 2), 1));
    }

    [Fact]
    public async Task Unknown_version_does_not_execute_another_handler()
    {
        using var root = new ProfileBuilder().Add(new Versions()).Build().Start();
        await using var target = new SerialInstance<int, int>(root, "a", "i", new QueueScheduler(), 8);
        async Task<Outcome<int>> Call(int version) =>
            await target.Execute(new CallContext("a", "i", Guid.NewGuid(), "s", version), 1);
        Assert.Equal(new Outcome<int>.Success(2, 1), await Call(2));
        Assert.Equal(new Outcome<int>.Success(1, 1), await Call(1));
        Assert.Equal(new Outcome<int>.Rejected(Failure.UnknownCommand), await Call(3));
        Assert.Equal(new Outcome<int>.Success(2, 2), await Call(2));
    }
}
