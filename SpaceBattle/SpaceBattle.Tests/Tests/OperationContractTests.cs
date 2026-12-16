using App.Scopes;
using Moq;
using SpaceBattle.Lib;
using Ioc = App.Ioc;

namespace SpaceBattle.Tests;

public sealed class OperationContractTests
{
    [Fact]
    public void Cached_Commands_Use_The_Journal_Of_Each_Execution()
    {
        new InitCommand().Execute();
        using var root = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        RuntimeFixture.Register("Transactions.Undo", _ => (Func<ITransactionUndo?>)(() => null));
        var active = false;
        var operations = ScopedOperationCommands.Create((next, undo) =>
        {
            var previous = active;
            undo?.Record(() => active = previous);
            active = next;
        });
        Assert.Throws<ArgumentNullException>(() => ScopedOperationCommands.Create(null!));

        foreach (var next in new[] { true, false })
        {
            var journal = new Mock<ITransactionUndo>();
            Action? rollback = null;
            journal.Setup(j => j.Record(It.IsAny<Action>())).Callback<Action>(undo => rollback = undo);
            using (new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter())
            {
                RuntimeFixture.Register("Transactions.Undo", _ => (Func<ITransactionUndo?>)(() => journal.Object));
                if (next) operations.Start.Execute();
                else operations.Stop.Execute();
                Assert.Equal(next, active);
                Assert.IsType<Action>(rollback)();
                Assert.Equal(!next, active);
            }
            operations.Start.Execute();
            journal.Verify(j => j.Record(It.IsAny<Action>()), Times.Once);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Only_The_Current_Insertion_Journal_Replaces_The_Compensation(bool sameJournal)
    {
        new InitCommand().Execute();
        using var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        var journal = new Mock<ITransactionUndo>();
        var storage = new Mock<IGameItemStorage>();
        storage.Setup(s => s.GetSnapshot()).Returns(Array.Empty<IGameItem>());
        var writer = storage.As<IInsertionJournal>();
        var active = sameJournal ? journal.Object : Mock.Of<ITransactionUndo>();
        writer.Setup(w => w.RecordsInsertionsFor(It.IsAny<ITransactionUndo>()))
            .Returns((ITransactionUndo candidate) => ReferenceEquals(candidate, active));
        var shooter = Mock.Of<IShooting>(value => value.Storage == storage.Object);
        RuntimeFixture.Register(GeneratedNames.AdapterDependency(typeof(IShooting)), _ => shooter);
        var executions = 0;
        var command = new CallbackCommand(() => executions++);
        var decorated = new ProjectileInsertionEffect().Decorate([], command, journal.Object);
        decorated.Execute();
        Assert.Equal(1, executions);
        journal.Verify(j => j.Record(It.IsAny<Action>()), sameJournal ? Times.Never() : Times.Once());
        storage.Verify(s => s.GetSnapshot(), sameJournal ? Times.Never() : Times.Exactly(2));
    }

    [Fact]
    public void Lifecycle_And_Transient_Legacy_Names_Cannot_Change_Lifetime()
    {
        Assert.Throws<ArgumentException>(() =>
            GamePluginService<object>.DeclareTransient(BattleMechanicDependencies.ProjectileLifecycle));
        Assert.Throws<ArgumentException>(() => GamePluginService<object>.Declare(BattleMechanicDependencies.Ships));
    }
}
