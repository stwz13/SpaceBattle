using SpaceBattle.Lib;

namespace Platform.Tests;

public sealed class ServerThreadLoopTests
{
    private sealed class Receiver : ICommandReceiver
    {
        public void Receive(ICommand command) => command.Execute();
    }

    private sealed record Command(Action Run) : ICommand
    {
        public void Execute() => Run();
    }

    [Fact]
    public void Executor_is_required() =>
        Assert.Equal("executor", Assert.Throws<ArgumentNullException>(() =>
            new ServerThreadLoop(new BlockingCommandQueue(), new QueueScheduler(), null!)).ParamName);

    [Fact]
    public void Worker_prioritizes_new_input_and_drains_scheduled_commands_before_stopping()
    {
        var inbox = new BlockingCommandQueue();
        var scheduler = new QueueScheduler();
        var worker = new ServerThreadLoop(inbox, scheduler, new Receiver());
        var executed = new List<string>();
        inbox.Add(new Command(() => executed.Add("incoming")));
        scheduler.Add(new Command(() => executed.Add("scheduled")));
        scheduler.Add(new Command(() => executed.Add("drained")));
        worker.Step();
        Assert.Equal(["incoming", "scheduled"], executed);

        worker.SwitchToDrain();
        worker.Step();
        Assert.True(worker.IsRunning);
        Assert.Equal(["incoming", "scheduled", "drained"], executed);
        worker.Step();
        Assert.False(worker.IsRunning);
    }

    [Fact]
    public void Worker_executes_inbox_input_when_the_scheduler_is_empty()
    {
        var inbox = new BlockingCommandQueue();
        var worker = new ServerThreadLoop(inbox, new QueueScheduler(), new Receiver());
        var received = 0;
        inbox.Add(new Command(() => received++));
        worker.Step();
        Assert.Equal(1, received);
    }

    [Fact]
    public void Stopped_worker_ignores_input_and_exits_a_completed_inbox()
    {
        var inbox = new BlockingCommandQueue();
        var worker = new ServerThreadLoop(inbox, new QueueScheduler(), new Receiver());
        var received = 0;
        inbox.Add(new Command(() => received++));
        worker.StopImmediately();
        worker.Step();
        Assert.Equal(0, received);
        Assert.Equal(0, inbox.Count);
        inbox.CompleteAdding();
        worker.Step();
        Assert.False(worker.IsRunning);
    }

    [Fact]
    public void Running_worker_propagates_unexpected_inbox_completion()
    {
        var inbox = new BlockingCommandQueue();
        inbox.CompleteAdding();
        var worker = new ServerThreadLoop(inbox, new QueueScheduler(), new Receiver());
        Assert.Throws<InvalidOperationException>(worker.Step);
    }
}
