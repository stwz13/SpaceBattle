using App;
using App.Scopes;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ProjectileCompensationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Compensation_Removes_Only_New_Objects_Even_If_The_Shot_Throws(bool fails)
    {
        var storage = new GameItemStorage();
        var existing = Item("old");
        var shot = Item("shot");
        storage.Add("old", existing);
        Action? rollback = null;
        var journal = new Mock<ITransactionUndo>();
        journal.Setup(value => value.Record(It.IsAny<Action>())).Callback<Action>(undo => rollback = undo);
        var failure = new InvalidOperationException("shot interrupted");
        using var scope = OpenScope(storage);
        var command = new ProjectileInsertionEffect().Decorate([], new CallbackCommand(() =>
        {
            storage.Add("shot", shot);
            if (fails) throw failure;
        }), journal.Object);

        if (fails) Assert.Same(failure, Assert.Throws<InvalidOperationException>(command.Execute));
        else command.Execute();
        Assert.Same(shot, storage.Get("shot"));
        Assert.IsType<Action>(rollback)();

        Assert.Same(existing, Assert.Single(storage.GetSnapshot()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Compensation_Reports_Replaced_Objects_And_Refused_Removals(bool replaced)
    {
        var shot = Item("shot");
        var storage = new Mock<IGameItemStorage>(MockBehavior.Strict);
        storage.SetupSequence(value => value.GetSnapshot()).Returns(Array.Empty<IGameItem>()).Returns(new[] { shot });
        storage.Setup(value => value.Get("shot")).Returns(replaced ? Item("shot") : shot);
        storage.Setup(value => value.Remove("shot")).Returns(false);
        Action? rollback = null;
        var journal = new Mock<ITransactionUndo>();
        journal.Setup(value => value.Record(It.IsAny<Action>())).Callback<Action>(undo => rollback = undo);
        using var scope = OpenScope(storage.Object);
        var command = new ProjectileInsertionEffect().Decorate([], new CallbackCommand(() => { }), journal.Object);

        command.Execute();

        var error = Assert.Throws<InvalidOperationException>(Assert.IsType<Action>(rollback));
        Assert.Contains("shot", error.Message);
        storage.Verify(value => value.Remove("shot"), replaced ? Times.Never() : Times.Once());
    }

    private static IGameItem Item(string id) => new GameItem(new Dictionary<string, object> { ["Id"] = id });

    private static IDisposable OpenScope(IGameItemStorage storage)
    {
        new InitCommand().Execute();
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        var shooter = Mock.Of<IShooting>(value => value.Storage == storage);
        RuntimeFixture.Register(GeneratedNames.AdapterDependency(typeof(IShooting)), _ => shooter);
        return scope;
    }
}
