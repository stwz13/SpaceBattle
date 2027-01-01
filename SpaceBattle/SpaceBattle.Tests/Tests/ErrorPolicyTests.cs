using System.Collections.Concurrent;
using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class ErrorPolicyTests
{
    [Fact]
    public void A_Base_Exception_Policy_Covers_Subtypes_And_Unlisted_Errors_Are_Skipped()
    {
        IErrorPolicy policy = new ExceptionErrorPolicy(new Dictionary<Type, (ErrorAction, int)>
        {
            [typeof(IOException)] = (ErrorAction.Retry, 1)
        });

        Assert.Equal(ErrorAction.Retry, policy.Decide(new FileNotFoundException(), 0));
        Assert.Equal(ErrorAction.Skip, policy.Decide(new FileNotFoundException(), 1));
        Assert.Equal(ErrorAction.Skip, policy.Decide(new InvalidOperationException(), 0));
    }

    [Fact]
    public void Deferred_Handler_Delegates_The_Original_Command_And_Exception_After_Binding()
    {
        var handler = new DeferredExceptionHandler();
        var target = new RecordingExceptionHandler();
        var command = new CallbackCommand(() => { });
        var error = new IOException("failed");

        handler.Bind(target);
        handler.Handle(command, error);

        var observed = Assert.Single(target.Handled);
        Assert.Same(error, observed.Exception);
        Assert.Same(command, observed.Command);
    }

    [Theory]
    [InlineData(typeof(string), 0)]
    [InlineData(typeof(IOException), -1)]
    public void Invalid_Rules_Are_Rejected_Before_Registration(Type exception, int retries)
    {
        var registration = new RegisterIoCDependencyErrorPolicy(new Dictionary<Type, (ErrorAction, int)>
        {
            [exception] = (ErrorAction.Retry, retries)
        });

        Assert.Throws<ArgumentException>(registration.Execute);
    }

    [Fact]
    public async Task Ioc_Recovery_Requires_Exactly_One_String_Game_Id()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter())
            new RegisterIoCDependencyErrorPolicy(new Dictionary<Type, (ErrorAction, int)>()).Execute();

        Assert.NotNull(fixture.Resolve<IErrorRecovery>(ErrorDependencies.Recovery, "demo"));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<IErrorRecovery>(ErrorDependencies.Recovery));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<IErrorRecovery>(ErrorDependencies.Recovery, "demo", "extra"));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<IErrorRecovery>(ErrorDependencies.Recovery, 1));
    }
    [Theory]
    [InlineData(ErrorAction.Retry, 2, 3)]
    [InlineData(ErrorAction.Skip, 0, 1)]
    public async Task Retry_Is_Bounded_And_Skip_Continues_With_The_Next_Message(ErrorAction action, int retries, int expected)
    {
        await using var fixture = new RuntimeFixture(1);
        var calls = 0;
        using (fixture.Scope.Enter())
        {
            RuntimeFixture.Register("Messages.Command.Fail", _ => new CallbackCommand(() => { calls++; throw new IOException("failed"); }));
            new RegisterIoCDependencyErrorPolicy(new Dictionary<Type, (ErrorAction, int)> { [typeof(IOException)] = (action, retries) }).Execute();
        }
        var host = fixture.Runtime.Start("a");
        host.Send(new Message("a", "Fail", default));
        host.Send(RuntimeFixture.Message("a", 7));
        await host.Enqueue(() => { });
        Assert.Equal(expected, calls);
        Assert.Equal(7, Assert.Single(fixture.Seen).Value);
        Assert.Equal(expected, fixture.Resolve<MemoryLog>("Errors.Log").Entries.Count);
        Assert.Empty(fixture.Errors.Handled);
    }

    [Fact]
    public async Task Stopping_One_Game_Does_Not_Stop_Another_Game_On_The_Same_Thread()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter())
        {
            RuntimeFixture.Register("Messages.Command.Fail", _ => new CallbackCommand(() => throw new IOException("failed")));
            new RegisterIoCDependencyErrorPolicy(new Dictionary<Type, (ErrorAction, int)> { [typeof(IOException)] = (ErrorAction.StopGame, 0) }).Execute();
        }
        var first = fixture.Runtime.Start("a");
        var second = fixture.Runtime.Start("b");
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocked = first.Execute(() => { entered.SetResult(); release.Wait(TimeSpan.FromSeconds(10)); });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            first.Send(new Message("a", "Fail", default));
            first.Send(RuntimeFixture.Message("a", 1));
            second.Send(RuntimeFixture.Message("b", 2));
        }
        finally { release.Set(); }
        await blocked;
        await second.Enqueue(() => { });
        Assert.Equal(StoppedHostPhase.Instance, first.State);
        Assert.Equal(("b", 2), Assert.Single(fixture.Seen));
        Assert.Empty(fixture.Errors.Handled);
    }

    [Fact]
    public async Task StopThread_Removes_It_From_Routing_And_Ends_Its_Task()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter())
        {
            RuntimeFixture.Register("Messages.Command.Fail", _ => new CallbackCommand(() => throw new IOException("failed")));
            new RegisterIoCDependencyErrorPolicy(new Dictionary<Type, (ErrorAction, int)> { [typeof(IOException)] = (ErrorAction.StopThread, 0) }).Execute();
        }
        var thread = ((Server)fixture.Runtime.Server).Threads.Single();
        fixture.Runtime.Start("a").Send(new Message("a", "Fail", default));
        await thread.Completion!.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(0, fixture.Resolve<IConsistentHashRing<IServerThread>>(RoutingDependencies.Ring).Count);
        // HardStop already completed this thread; Server.Stop would otherwise enqueue to a closed inbox.
        Assert.Equal(StoppedHostPhase.Instance, ((ManagedGameHost)fixture.Runtime.Find("a")).State);
    }
}
