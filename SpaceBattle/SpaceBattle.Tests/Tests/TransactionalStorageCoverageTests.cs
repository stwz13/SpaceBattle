using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class TransactionalStorageCoverageTests
{
    [Fact]
    public void Insertion_tracking_requires_the_same_active_journal()
    {
        var active = Mock.Of<ITransactionUndo>();
        var tracking = Assert.IsAssignableFrom<IInsertionJournal>(Wrap(new GameItemStorage(), active));
        Assert.False(tracking.RecordsInsertionsFor(null!));
        Assert.False(tracking.RecordsInsertionsFor(Mock.Of<ITransactionUndo>()));
        Assert.True(tracking.RecordsInsertionsFor(active));
    }

    [Fact]
    public void Rolling_Back_An_Insertion_Preserves_The_Replacement_With_The_Same_Id()
    {
        var inner = new GameItemStorage();
        var original = Mock.Of<IGameItem>();
        var replacement = Mock.Of<IGameItem>();
        Action? undo = null;
        var journal = new Mock<ITransactionUndo>();
        journal.Setup(value => value.Record(It.IsAny<Action>())).Callback<Action>(value => undo = value);
        var storage = Wrap(inner, journal.Object);
        storage.Add("item", original);
        inner.Remove("item");
        inner.Add("item", replacement);

        var action = Assert.IsAssignableFrom<Action>(undo);
        Assert.Throws<InvalidOperationException>(action);
        Assert.Same(replacement, storage.Get("item"));
        journal.Verify(value => value.Record(It.IsAny<Action>()), Times.Once());
    }

    [Fact]
    public void Rolling_Back_An_Insertion_Reports_A_Storage_Refusal_To_Remove_The_Item()
    {
        var item = Mock.Of<IGameItem>();
        var inner = new Mock<IGameItemStorage>(MockBehavior.Strict);
        inner.Setup(value => value.Add("item", item));
        inner.Setup(value => value.Get("item")).Returns(item);
        inner.Setup(value => value.Remove("item")).Returns(false);
        Action? undo = null;
        var journal = new Mock<ITransactionUndo>();
        journal.Setup(value => value.Record(It.IsAny<Action>())).Callback<Action>(value => undo = value);
        var storage = Wrap(inner.Object, journal.Object);
        storage.Add("item", item);

        var error = Assert.Throws<InvalidOperationException>(Assert.IsAssignableFrom<Action>(undo));

        Assert.Contains("item", error.Message);
        inner.Verify(value => value.Remove("item"), Times.Once());
    }

    private static IGameItemStorage Wrap(IGameItemStorage inner, ITransactionUndo journal) =>
        Assert.IsAssignableFrom<IGameItemStorage>(ExtensionDependencyBranchTests.CreateLib("TransactionalGameItemStorage",
            [inner, (Func<ITransactionUndo?>)(() => journal)]));
}
