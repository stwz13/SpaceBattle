using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Plugins.ObjectPooling;

namespace SpaceBattle.Tests;

public sealed class ObjectPoolStorageTests
{
    [Fact]
    public void Pool_Wrappers_Require_Their_Delegates()
    {
        Assert.Throws<ArgumentNullException>("inner", () => new ReturningGameItemStorage(null!));
        Assert.Throws<ArgumentNullException>("provider", () => new ObjectPoolExtension(null!));
    }

    [Fact]
    public void Removal_Returns_False_If_Another_Operation_Already_Removed_The_Item()
    {
        var storage = new Mock<IGameItemStorage>(MockBehavior.Strict);
        storage.Setup(value => value.Get("item")).Returns(Mock.Of<IGameItem>());
        storage.Setup(value => value.Remove("item")).Returns(false);
        var wrapper = new ReturningGameItemStorage(storage.Object);

        Assert.False(wrapper.Remove("item"));
        storage.Verify(value => value.Remove("item"), Times.Once);
    }
}
