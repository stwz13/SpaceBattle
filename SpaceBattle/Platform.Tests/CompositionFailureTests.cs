using System.Reflection;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed class CompositionFailureTests
{
    private sealed record Module(Action<IModuleRegistration> Register) : IApplicationModule
    {
        public string Id => "profile";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) => Register(registration);
    }

    private static ApplicationProfile Build(Action<IModuleRegistration> register) =>
        new ProfileBuilder().Add(new Module(register)).Build();

    private sealed class First;
    private sealed class Second;
    private sealed class Consumer(object service) { public object Service => service; }
    private abstract class AbstractService { public AbstractService() { } }
    private sealed class AmbiguousService
    {
        public AmbiguousService() { }
        public AmbiguousService(object dependency) { }
    }

    [Fact]
    public void Conflicting_provider_registrations_fail_before_profile_activation()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Build(r => r.Provide<First, First>((Lifetime)int.MaxValue)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Build(r => r.Provide<First, First>(Lifetime.Process, 0)));
        Assert.Throws<InvalidOperationException>(() => Build(r => r.Provide<AbstractService, AbstractService>(Lifetime.Process)));
        Assert.Throws<InvalidOperationException>(() => Build(r => r.Provide<AmbiguousService, AmbiguousService>(Lifetime.Process)));
        Assert.Contains("Duplicate provider", Assert.Throws<InvalidOperationException>(() => Build(r =>
        {
            r.Provide<object, First>(Lifetime.Process, multiple: true);
            r.Provide<object, First>(Lifetime.Process, multiple: true);
        })).Message);
        Assert.Contains("found 2", Assert.Throws<InvalidOperationException>(() => Build(r =>
        {
            r.Provide<object, First>(Lifetime.Process, multiple: true);
            r.Provide<object, Second>(Lifetime.Process, multiple: true);
            r.Provide<Consumer, Consumer>(Lifetime.Process);
        })).Message);
    }

    private sealed class UnexpectedService : IServiceActivator
    {
        public object Create(ConstructorInfo constructor, object?[] arguments) => new object();
    }

    [Fact]
    public void Profile_rejects_an_activator_returning_an_incompatible_service()
    {
        var profile = new ProfileBuilder().Add(new Module(r => r.Provide<First, First>(Lifetime.Process)))
            .Build(new UnexpectedService());
        Assert.Contains("Unexpected service", Assert.Throws<InvalidOperationException>(() => profile.Start()).Message);
    }

    private sealed class Broken { public Broken() => throw new ArgumentException(); }
    private sealed class SyncCleanupFailure : IDisposable
    {
        public void Dispose() => throw new IOException();
    }
    private sealed class AsyncCleanup
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Finish { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    private sealed class AsyncResource(AsyncCleanup cleanup) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            cleanup.Started.SetResult();
            await cleanup.Finish.Task;
        }
    }

    [Fact]
    public void Failed_synchronous_activation_reports_constructor_and_cleanup_failures()
    {
        var profile = Build(r =>
        {
            r.Provide<SyncCleanupFailure, SyncCleanupFailure>(Lifetime.Process);
            r.Provide<Broken, Broken>(Lifetime.Process);
        });
        var failure = Assert.Throws<AggregateException>(() => profile.Start());
        Assert.IsType<ArgumentException>(Assert.IsType<TargetInvocationException>(failure.InnerExceptions[0]).InnerException);
        Assert.IsType<IOException>(Assert.Single(Assert.IsType<AggregateException>(failure.InnerExceptions[1]).InnerExceptions));
    }

    [Fact]
    public async Task Child_scope_rejects_access_while_parent_cleanup_is_in_progress()
    {
        var profile = Build(r =>
        {
            r.Provide<AsyncCleanup, AsyncCleanup>(Lifetime.Process);
            r.Provide<AsyncResource, AsyncResource>(Lifetime.Process);
        });
        var root = await profile.StartAsync();
        await using var child = await root.OpenInstanceAsync();
        var cleanup = root.Get<AsyncCleanup>();
        var closing = root.DisposeAsync().AsTask();
        try
        {
            await cleanup.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Throws<InvalidOperationException>(() => root.Dispose());
            Assert.Throws<ObjectDisposedException>(() => child.Get<AsyncCleanup>());
            Assert.Same(closing, root.DisposeAsync().AsTask());
        }
        finally
        {
            cleanup.Finish.SetResult();
            await closing.WaitAsync(TimeSpan.FromSeconds(10));
        }
        root.Dispose();
    }
}
