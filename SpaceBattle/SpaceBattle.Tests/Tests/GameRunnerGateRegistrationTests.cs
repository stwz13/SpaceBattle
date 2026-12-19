using App;
using App.Scopes;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameRunnerGateRegistrationTests
{
    [Fact]
    public void Registered_Runner_Resumes_Queued_Work_When_The_Provided_Gate_Opens()
    {
        new InitCommand().Execute();
        using var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        new RegisterIoCDependencyGameRunner().Execute();
        var thread = new Mock<IServerThread>();
        var game = new Mock<IGame>();
        var command = new DelegateStep(() => { });
        var ready = false;
        game.SetupGet(value => value.HasCommands).Returns(true);

        var runner = Ioc.Resolve<IGameRunner>(GameDependencies.Runner, game.Object, thread.Object,
            (Func<bool>)(() => ready));
        runner.Post(command);

        game.Verify(value => value.Post(command), Times.Once);
        thread.Verify(value => value.Schedule(runner), Times.Never);

        ready = true;
        runner.Wake();
        runner.Wake();

        thread.Verify(value => value.Schedule(runner), Times.Once);
    }
}
