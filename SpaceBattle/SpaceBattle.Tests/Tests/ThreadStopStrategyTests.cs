using App;
using App.Scopes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ThreadStopStrategyTests
{
    private const string Key = "Tests.StopAfterCheckpoint";
    private readonly RecordingExceptionHandler _handler = new();

    public ThreadStopStrategyTests()
    {
        new InitCommand().Execute();
        Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", Ioc.Resolve<object>("IoC.Scope.Create")).Execute();
        new RegisterIoCDependencyExceptionFactory().Execute();
        Ioc.Resolve<App.ICommand>("IoC.Register", ServerThreadDependencies.ExceptionHandler,
            (object[] _) => _handler).Execute();
        new RegisterIoCDependencyServerThread().Execute();
    }

    [Fact]
    public async Task Additional_strategy_runs_only_on_its_owner_and_replaces_the_next_step()
    {
        var thread = Ioc.Resolve<IServerThread>(ServerThreadDependencies.Create);
        var events = new List<int>();
        new RegisterIoCDependencyThreadStop(Key, () => new CheckpointStopStrategy(() => events.Add(Environment.CurrentManagedThreadId))).Execute();
        var stop = Ioc.Resolve<global::Platform.Runtime.ICommand>(Key, thread);
        Assert.Throws<InvalidOperationException>(stop.Execute);
        Assert.Empty(events);
        thread.Add(stop);
        thread.Add(new DelegateStep(() => events.Add(-1)));
        await thread.Start().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal([thread.ThreadId], events);
        Assert.True(thread.IsStopping);
        Assert.Empty(_handler.Handled);
    }

    [Fact]
    public async Task Failed_strategy_reports_the_original_command_and_allows_recovery()
    {
        var thread = Ioc.Resolve<IServerThread>(ServerThreadDependencies.Create);
        var failure = new InvalidOperationException();
        var strategy = new Moq.Mock<IThreadStopStrategy>();
        strategy.Setup(x => x.Apply(Moq.It.IsAny<IThreadStopControl>())).Throws(failure);
        var stop = new StopThreadCommand(thread, new ExceptionFactory(), strategy.Object);
        thread.Add(stop);
        thread.Add(new SoftStopCommand(thread, new ExceptionFactory()));
        await thread.Start().WaitAsync(TimeSpan.FromSeconds(5));
        var handled = Assert.Single(_handler.Handled);
        Assert.Same(stop, handled.Command);
        Assert.Same(failure, handled.Exception);
    }

    [Fact]
    public void Invalid_composition_is_rejected_before_execution()
    {
        var thread = Ioc.Resolve<IServerThread>(ServerThreadDependencies.Create);
        var errors = new ExceptionFactory();
        var strategy = new SoftStopStrategy();
        Assert.Throws<ArgumentNullException>(() => new StopThreadCommand(null!, errors, strategy));
        Assert.Throws<ArgumentNullException>(() => new StopThreadCommand(thread, null!, strategy));
        Assert.Throws<ArgumentNullException>(() => new StopThreadCommand(thread, errors, null!));
        Assert.Throws<ArgumentNullException>(() => new RegisterIoCDependencyThreadStop(Key, (Func<IThreadStopStrategy>)null!));
        Assert.Throws<ArgumentException>(() => new RegisterIoCDependencyThreadStop(" ", () => strategy));
    }
}
