using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    [Fact]
    public async Task Custom_Receipt_Classification_Extends_The_Standard_Statuses()
    {
        var unrelated = new Mock<IOrderFailureClassifier>();
        var firstMatch = new Mock<IOrderFailureClassifier>();
        firstMatch.Setup(classifier => classifier.Classify(It.IsAny<UnauthorizedAccessException>()))
            .Returns(new OrderFailure(true, "outside_player_fleet"));
        var laterMatch = new Mock<IOrderFailureClassifier>();
        laterMatch.Setup(classifier => classifier.Classify(It.IsAny<UnauthorizedAccessException>()))
            .Returns(new OrderFailure(false, "second_classifier"));
        await using var factory = new Factory { Classifiers = [unrelated.Object, firstMatch.Object, laterMatch.Object] };
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await Start(factory, first, second);

        var rejected = await Settled(first, await Order(first, new { id = "s2", action = "Rotation" }));
        Assert.Equal(OrderExecutionStatus.Rejected, rejected.Status);
        Assert.Equal("outside_player_fleet", rejected.Reason);
        var standard = await Settled(first, await Order(first, new { id = "s1", action = "" }));
        Assert.Equal("invalid_order", standard.Reason);
        var success = await Settled(first, await Order(first, new { id = "s1", action = "Rotation" }));
        Assert.Equal(OrderExecutionStatus.Executed, success.Status);
        Assert.Null(success.Reason);
        laterMatch.Verify(classifier => classifier.Classify(It.IsAny<UnauthorizedAccessException>()), Times.Never);
    }
}
