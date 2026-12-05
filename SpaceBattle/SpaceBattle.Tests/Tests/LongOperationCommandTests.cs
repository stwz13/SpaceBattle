using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class LongOperationCommandTests
{
    [Fact]
    public void The_Injectable_Command_Executes_The_Last_Injected_Command()
    {
        var command = new CommandInjectableCommand();
        ICommandInjectable target = command;
        var result = 0;
        target.Inject(new CallbackCommand(() => result += 1));
        command.Execute();
        target.Inject(new CallbackCommand(() => result += 10));
        command.Execute();

        Assert.Equal(11, result);
    }

    [Fact]
    public void The_Injectable_Command_Rejects_Execution_Before_Injection()
    {
        var command = new CommandInjectableCommand();

        Assert.Throws<InvalidOperationException>(command.Execute);
        Assert.Throws<ArgumentNullException>(() => command.Inject(null!));
    }

    [Fact]
    public void Send_Passes_The_Same_Command_To_The_Receiver()
    {
        var command = new EmptyCommand();
        var received = new List<ICommand>();
        var send = new SendCommand(command, new CommandReceiver(received.Add));

        send.Execute();

        Assert.Same(command, Assert.Single(received));
    }

    [Fact]
    public void Send_Propagates_A_Receiver_Failure()
    {
        var error = new InvalidOperationException("The receiver cannot accept the command.");
        var send = new SendCommand(new EmptyCommand(), new CommandReceiver(_ => throw error));

        Assert.Same(error, Assert.Throws<InvalidOperationException>(send.Execute));
    }
}
