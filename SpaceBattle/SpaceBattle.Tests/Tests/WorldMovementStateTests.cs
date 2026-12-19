using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class WorldMovementStateTests
{
    [Fact]
    public void Undo_restores_the_previous_movement_and_records_only_real_changes()
    {
        var item = Mock.Of<IGameItem>();
        var moves = new List<string>();
        var movement = new WorldMovement([], (action, _) => new CallbackCommand(() => moves.Add(action)), run => run());
        var history = new Stack<Action>();
        var undo = new Mock<ITransactionUndo>();
        undo.Setup(u => u.Record(It.IsAny<Action>())).Callback<Action>(history.Push);
        movement.SetActive(item, true, undo.Object);
        movement.SetActive(item, true, undo.Object);
        movement.Advance([item], _ => false);
        Assert.Equal("Movement", Assert.Single(moves));
        movement.SetActive(item, false, undo.Object);
        Assert.False(movement.IsActive(item));
        history.Pop()();
        Assert.True(movement.IsActive(item));
        history.Pop()();
        Assert.False(movement.IsActive(item));
        Assert.Empty(history);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Recovered_failure_stops_movement_and_notifies_only_the_selected_rule(bool automatic, bool notify)
    {
        var item = Mock.Of<IGameItem>();
        var failures = new List<IGameItem>();
        var rule = new WorldMovementRule("drift", _ => automatic, notify ? failures.Add : null);
        var movement = new WorldMovement([rule], (_, _) => new CallbackCommand(() => throw new IOException()), run =>
        {
            Assert.Throws<IOException>(run);
        });
        movement.SetActive(item, true, null);
        movement.Advance([item], _ => false);
        Assert.False(movement.IsActive(item));
        if (notify) Assert.Same(item, Assert.Single(failures));
        else Assert.Empty(failures);
    }
}
