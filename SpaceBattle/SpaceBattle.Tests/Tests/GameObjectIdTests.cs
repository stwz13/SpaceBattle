using System.Text.Json.Nodes;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameObjectIdTests
{
    [Fact]
    public void Restore_And_Rollback_Preserve_The_Sequence_And_Skip_Legacy_Ids()
    {
        var storage = new GameItemStorage();
        var journal = new Mock<ITransactionUndo>();
        var callbacks = new Stack<Action>();
        journal.Setup(j => j.Record(It.IsAny<Action>())).Callback<Action>(callbacks.Push);
        IGameObjectIds Sequence() => new GameObjectIds(1, storage, () => journal.Object);
        var ids = Sequence();
        var occupied = ids.Next();
        var item = new GameItemFactory().Create(new Dictionary<string, object> { ["Id"] = occupied });
        storage.Add(occupied, item);
        var expected = ids.Next();
        Assert.NotEqual(occupied, expected);
        Assert.Equal(expected, Sequence().Next());
        var saved = ids.Save();
        var third = ids.Next();
        callbacks.Pop()();
        Assert.Equal(third, ids.Next());
        var restored = Sequence();
        restored.Restore(JsonNode.Parse(saved.ToJsonString())!);
        Assert.Throws<FormatException>(() => restored.Restore(new JsonObject { ["version"] = 2 }));
        Assert.Equal(third, restored.Next());
        Assert.NotEqual(occupied, new GameObjectIds(2, storage, () => null).Next());
    }
}
