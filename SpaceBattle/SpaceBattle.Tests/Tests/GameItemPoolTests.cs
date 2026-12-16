using Microsoft.Extensions.ObjectPool;
using SpaceBattle.Lib;
using SpaceBattle.Plugins.ObjectPooling;

namespace SpaceBattle.Tests;

public sealed class GameItemPoolTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Storage_And_Factory_Preserve_Identity_And_Properties_After_Removal(bool pooled)
    {
        IGameItemFactory factory = pooled ? new GameItemPool(new DefaultObjectPoolProvider()) : new GameItemFactory();
        IGameItemStorage storage = pooled ? new ReturningGameItemStorage(new GameItemStorage()) : new GameItemStorage();
        var input = new Dictionary<string, object> { ["Value"] = 1, ["value"] = 2 };
        var first = factory.Create(input);
        input.Clear();
        storage.Add("id", first);
        var snapshot = storage.GetSnapshot();
        Assert.Same(first, storage.Get("id"));
        Assert.Throws<ArgumentException>(() => storage.Add("id", factory.Create()));
        Assert.True(storage.Remove("id"));
        Assert.False(storage.Remove("id"));
        var next = factory.Create();
        storage.Add("id", next);
        Assert.Same(first, Assert.Single(snapshot));
        Assert.NotSame(first, next);
        Assert.Equal(1, first.GetProperty("Value"));
        Assert.Equal(2, first.GetProperty("value"));
        Assert.Throws<KeyNotFoundException>(() => first.GetProperty("missing"));
        Assert.Throws<ArgumentNullException>(() => first.GetProperty(null!));
        first.SetProperty("Value", 3);
        Assert.Equal(3, first.GetProperty("Value"));
        Assert.Throws<KeyNotFoundException>(() => next.GetProperty("Value"));
        Assert.Throws<ArgumentNullException>(() => factory.Create(null!));
    }

    [Fact]
    public void Only_Free_Items_Are_Reused_And_The_Limit_Applies_To_Idle_Items()
    {
        var provider = new TrackingPoolProvider();
        var factory = new GameItemPool(provider);
        var storage = new ReturningGameItemStorage(new GameItemStorage());
        var first = factory.Create();
        first.SetProperty("Custom", new object());
        storage.Add("a", first);
        storage.Add("b", factory.Create());
        Assert.True(storage.Remove("a"));
        Assert.True(storage.Remove("b"));
        Assert.False(storage.Remove("a"));
        storage.Add("old", first);
        Assert.True(storage.Remove("old"));
        storage.Add("external", new GameItemFactory().Create());
        Assert.True(storage.Remove("external"));
        Assert.Equal(2, provider.Returns.Count);
        var third = factory.Create();
        Assert.Throws<KeyNotFoundException>(() => third.GetProperty("Custom"));
        factory.Create();
        var rentals = provider.Rentals.ToArray();
        Assert.NotSame(rentals[0], rentals[1]);
        Assert.Same(rentals[0], rentals[2]);
        Assert.NotSame(rentals[1], rentals[3]);
        Assert.NotSame(rentals[2], rentals[3]);
    }

    [Fact]
    public void Failed_Initialization_Cleans_The_Partially_Filled_Item_Before_Retry()
    {
        var provider = new TrackingPoolProvider();
        var factory = new GameItemPool(provider);
        var property = KeyValuePair.Create("Owner", (object)"old");
        Assert.Throws<ArgumentException>(() => factory.Create([property, property]));
        Assert.Single(provider.Returns);
        var retry = factory.Create();
        Assert.Throws<KeyNotFoundException>(() => retry.GetProperty("Owner"));
        Assert.Same(provider.Rentals.First(), provider.Rentals.Last());
    }

    [Fact]
    public void Failed_Removal_Leaves_The_Item_In_Use()
    {
        var provider = new TrackingPoolProvider();
        var item = new GameItemPool(provider).Create();
        var inner = new Moq.Mock<IGameItemStorage>();
        inner.Setup(storage => storage.Get("item")).Returns(item);
        inner.SetupSequence(storage => storage.Remove("item")).Returns(false).Returns(true);
        var storage = new ReturningGameItemStorage(inner.Object);
        Assert.False(storage.Remove("item"));
        Assert.Empty(provider.Returns);
        Assert.True(storage.Remove("item"));
        Assert.Single(provider.Returns);
    }
}
