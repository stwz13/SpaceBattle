using App.Scopes;
using Moq;
using SpaceBattle.Lib;
using Ioc = App.Ioc;

namespace SpaceBattle.Tests;

public sealed class ScopedCommandFactoryTests
{
    [Fact]
    public void Factory_receives_original_context_and_preserves_action_order_without_container()
    {
        var context = new object();
        var observed = new List<string>();
        var strategy = new ActionCompositionStrategy((name, args) =>
        {
            Assert.Same(context, Assert.Single(args));
            var command = new Mock<ICommand>();
            command.Setup(c => c.Execute()).Callback(() => observed.Add(name));
            return command.Object;
        }, commands => new MacroCommand(commands));
        var message = Mock.Of<IMessage>();
        var interpreter = new IoCMessageInterpreter(input =>
        {
            Assert.Same(message, input);
            return strategy.Compose(["first", "second"], context);
        });
        var action = interpreter.Interpret(message);
        Assert.Empty(observed);
        action.Execute();
        Assert.Equal(["first", "second"], observed);
    }

    [Fact]
    public void Missing_required_factories_fail_during_composition()
    {
        Assert.Throws<ArgumentNullException>(() => new IoCMessageInterpreter(null!));
        Assert.Throws<ArgumentNullException>(() => new ActionCompositionStrategy(null!, null!));
        Assert.Throws<ArgumentNullException>(() => new ActionCompositionStrategy((_, _) => Mock.Of<ICommand>(), null!));
    }

    [Fact]
    public void Interpreter_resolves_the_same_key_in_the_current_game_scope()
    {
        new InitCommand().Execute();
        var interpreter = new IoCMessageInterpreter();
        var message = Mock.Of<IMessage>(m => m.Command == "Probe");
        var first = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create"));
        var second = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create"));
        var a = Mock.Of<ICommand>();
        var b = Mock.Of<ICommand>();
        using (first.Enter()) Register(a);
        using (second.Enter()) Register(b);
        using (first.Enter()) Assert.Same(a, interpreter.Interpret(message));
        using (second.Enter()) Assert.Same(b, interpreter.Interpret(message));

        static void Register(ICommand command) =>
            Ioc.Resolve<App.ICommand>("IoC.Register", MessageDependencies.CommandKey("Probe"),
                (object[] _) => command).Execute();
    }
}
