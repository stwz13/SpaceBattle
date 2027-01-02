using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameIdlePolicyTests
{
    private readonly Mock<TimeProvider> _clock = new();
    private readonly Mock<ITimer> _timer = new();
    private TimerCallback _fire = null!;
    private long _time;

    public GameIdlePolicyTests()
    {
        _clock.SetupGet(c => c.TimestampFrequency).Returns(1000);
        _clock.Setup(c => c.GetTimestamp()).Returns(() => Interlocked.Read(ref _time));
        _clock.Setup(c => c.CreateTimer(It.IsAny<TimerCallback>(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan))
            .Callback<TimerCallback, object?, TimeSpan, TimeSpan>((callback, _, _, _) => _fire = callback)
            .Returns(_timer.Object);
    }

    private string? ReadTimeout(string key)
    {
        Assert.Equal("SPACEBATTLE_GAME_IDLE_TIMEOUT", key);
        return "00:00:01";
    }

    private RuntimeFixture Start(Func<IManagedGameHost, IGameActivation>? activation = null) =>
        new(threads: 1, games: () => new RegisterIoCDependencyManagedGames
        {
            IdleClock = _clock.Object,
            ReadIdleEnvironment = ReadTimeout,
            ActivationFactory = activation ?? (_ => Mock.Of<IGameActivation>()),
        });

    private void FireAt(long milliseconds)
    {
        Interlocked.Exchange(ref _time, milliseconds);
        _fire(null);
    }

    [Theory]
    [InlineData("bad")]
    [InlineData("00:00:00")]
    [InlineData("99.00:00:00")]
    public void Invalid_interval_fails_during_configuration(string value) =>
        Assert.Throws<ArgumentException>(() => GameIdlePolicy.Configure(_ => value, _clock.Object,
            new ManagedGameRegistry(new()), Mock.Of<IServerAvailability>(), new SemaphoreSlim(1, 1)));

    [Fact]
    public void Missing_setting_or_an_external_host_creates_no_timer()
    {
        var registry = new ManagedGameRegistry(new());
        var server = Mock.Of<IServerAvailability>();
        using var lifecycle = new SemaphoreSlim(1, 1);
        Assert.Null(GameIdlePolicy.Configure(_ => null, _clock.Object, registry, server, lifecycle));
        GameIdlePolicy.Configure(ReadTimeout, _clock.Object, registry, server, lifecycle)!.Watch(Mock.Of<IManagedGameHost>());
        Assert.Null(_fire);
    }

    [Fact]
    public async Task Watch_does_not_expire_a_game_created_without_queue_observation()
    {
        await using var fixture = new RuntimeFixture();
        var host = fixture.Runtime.Start("unmonitored");
        var server = Mock.Of<IServerAvailability>(s => s.IsRunning);
        GameIdlePolicy.Configure(ReadTimeout, _clock.Object, Registry(fixture), server, Lifecycle(fixture))!.Watch(host);
        FireAt(1000);
        Assert.Same(RunningHostPhase.Instance, host.State);
        _timer.Verify(t => t.Change(TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan), Times.Exactly(2));
    }

    [Fact]
    public async Task Game_with_empty_queue_expires_even_after_read_only_queries()
    {
        var activation = new Mock<IGameActivation>();
        var suspended = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        activation.Setup(a => a.SuspendAsync()).Returns(() =>
        {
            suspended.SetResult(Environment.CurrentManagedThreadId);
            return Task.CompletedTask;
        });
        await using var fixture = Start(_ => activation.Object);
        var host = fixture.Runtime.Start("empty");
        Interlocked.Exchange(ref _time, 500);
        await host.Execute(host.Runner.Execute);
        FireAt(1000);
        Assert.Equal(host.Thread.ThreadId, await suspended.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        await AssertExpired(fixture, host);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Long_command_receives_a_full_idle_interval_after_draining(bool followUp)
    {
        await using var fixture = Start();
        using (fixture.Scope.Enter())
        {
            RuntimeFixture.Register(GameDependencies.Runner, args =>
            {
                var game = (IGame)args[0];
                Assert.Equal("long", game.Id);
                Assert.Empty(game.Pending);
                return new GameRunner(game, (ICommandTarget)args[1], (Func<bool>)args[2]);
            });
        }
        var host = fixture.Runtime.Start("long");
        using var release = new ManualResetEventSlim();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var remaining = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var commandsFinished = 0;
        var running = host.Enqueue(() =>
        {
            if (followUp) host.Runner.Post(new CallbackCommand(() =>
            {
                Interlocked.Increment(ref commandsFinished);
                remaining.SetResult();
            }));
            started.SetResult();
            Assert.True(release.Wait(TimeSpan.FromSeconds(10)));
            Interlocked.Increment(ref commandsFinished);
        });
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            FireAt(3000);
            Assert.Same(RunningHostPhase.Instance, host.State);
            Assert.Equal(1, Lifecycle(fixture).CurrentCount);
            FireAt(5000);
            Assert.Same(RunningHostPhase.Instance, host.State);
        }
        finally { release.Set(); }
        await running.WaitAsync(TimeSpan.FromSeconds(10));
        if (followUp) await remaining.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await host.Execute(() => { });
        Assert.Equal(followUp ? 2 : 1, commandsFinished);
        FireAt(5999);
        _timer.Verify(t => t.Change(TimeSpan.FromMilliseconds(1), Timeout.InfiniteTimeSpan), Times.Once);
        Assert.Same(RunningHostPhase.Instance, host.State);
        FireAt(6000);
        await AssertExpired(fixture, host);
    }

    [Fact]
    public async Task A_probe_rechecks_the_queue_phase_and_registration_on_the_worker()
    {
        await using var fixture = Start();
        var registry = Registry(fixture);
        Action before = () => { };
        var thread = SynchronousWorker(() => before());
        var game = fixture.Resolve<IManagedGame>(GameDependencies.Create, "probe");
        var createHost = fixture.Resolve<Func<IManagedGame, ICommandTarget?, IManagedGameHost>>(RuntimeServiceDependencies.HostFactory);
        var host = createHost(game, thread);
        await registry.RegisterAfterActivation(host.Id, host, host.Wake);

        var lifecycle = Lifecycle(fixture);
        await lifecycle.WaitAsync();
        FireAt(1000);
        lifecycle.Release();
        before = () => host.Send(RuntimeFixture.Message(host.Id, 1));
        FireAt(1100);
        before = () => throw new InvalidOperationException("worker stopped");
        FireAt(2100);
        var buffer = new List<IMessage>();
        before = () =>
        {
            before = () => { };
            _ = host.BeginTransfer(buffer, 1);
        };
        FireAt(2200);
        FireAt(2300);
        await host.CancelTransfer();
        before = () => game.Post(new CallbackCommand(() => { }));
        FireAt(3300);
        game.Execute();
        before = () =>
        {
            registry.Remove(host.Id);
            registry.Add(host.Id, Mock.Of<IManagedGameHost>());
        };
        FireAt(3400);
        Assert.Same(RunningHostPhase.Instance, host.State);
        Assert.Equal(1, lifecycle.CurrentCount);
        FireAt(4400);
        _timer.Verify(t => t.Dispose(), Times.Once);
        await fixture.Runtime.Server.SoftStop().WaitAsync(TimeSpan.FromSeconds(10));
        FireAt(5400);
        _timer.Verify(t => t.Dispose(), Times.Exactly(2));
    }

    [Fact]
    public async Task Probe_queued_on_previous_worker_cannot_stop_a_relocated_game()
    {
        await using var fixture = Start();
        var registry = Registry(fixture);
        var game = fixture.Resolve<IManagedGame>(GameDependencies.Create, "moving");
        var createHost = fixture.Resolve<Func<IManagedGame, ICommandTarget?, IManagedGameHost>>(RuntimeServiceDependencies.HostFactory);
        Action before = () => { };
        var original = SynchronousWorker(() => before());
        var destination = SynchronousWorker(() => { });
        var host = createHost(game, original);
        await registry.RegisterAfterActivation(host.Id, host, host.Wake);
        before = () =>
        {
            before = () => { };
            _ = host.BeginTransfer([], 1);
            host.Relocate(createHost(game, destination));
        };
        FireAt(1000);
        Assert.Same(destination, host.Thread);
        Assert.Same(RunningHostPhase.Instance, host.State);
        FireAt(2000);
        Assert.False(registry.Contains(host.Id));
    }

    private static ICommandTarget SynchronousWorker(Action before)
    {
        var thread = new Mock<ICommandTarget>();
        thread.Setup(t => t.Add(It.IsAny<Platform.Runtime.ICommand>())).Callback<Platform.Runtime.ICommand>(command =>
        {
            before();
            command.Execute();
        });
        thread.Setup(t => t.TryAdd(It.IsAny<Platform.Runtime.ICommand>())).Returns(true);
        return thread.Object;
    }

    private static ManagedGameRegistry Registry(RuntimeFixture fixture) =>
        (ManagedGameRegistry)fixture.Resolve<IManagedGameRegistry>(RuntimeServiceDependencies.Registry);

    private static SemaphoreSlim Lifecycle(RuntimeFixture fixture) =>
        fixture.Resolve<SemaphoreSlim>(RuntimeServiceDependencies.Lifecycle);

    private static async Task AssertExpired(RuntimeFixture fixture, IManagedGameHost host)
    {
        await host.Execute(() => { });
        Assert.True(SpinWait.SpinUntil(() => !Registry(fixture).Contains(host.Id), TimeSpan.FromSeconds(10)));
        Assert.Same(StoppedHostPhase.Instance, host.State);
        Assert.Throws<ServerOverloadedException>(() => host.Send(RuntimeFixture.Message(host.Id, 2)));
    }
}
