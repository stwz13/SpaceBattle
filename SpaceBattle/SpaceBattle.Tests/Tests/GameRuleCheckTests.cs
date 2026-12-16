using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameRuleCheckTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Each_Limit_Allows_The_Boundary_And_Rejects_Excess(int count)
    {
        var names = Enumerable.Range(1, count).Select(i => $"item{i}").ToArray();
        var limits = new GameRuleLimits(2, 2, 2, 2);
        GameActionRules[] samples = [
            new(new Dictionary<string, string[]>(), plugins: names),
            new(names.ToDictionary(name => name, _ => new[] { "step" })),
            new(new Dictionary<string, string[]>(), availableActions: names),
            new(new Dictionary<string, string[]> { ["act"] = names })
        ];
        foreach (var rules in samples)
            if (count > 2) Assert.Throws<ArgumentException>(() => limits.Validate(rules));
            else limits.Validate(rules);
    }

    [Fact]
    public void Custom_Check_Stops_The_Chain_Before_Plugin_Loading()
    {
        var first = new Mock<IGameRuleCheck>();
        var next = new Mock<IGameRuleCheck>(MockBehavior.Strict);
        var catalog = new Mock<IGamePluginCatalog>(MockBehavior.Strict);
        var rules = new GameActionRules(new Dictionary<string, string[]>(), plugins: ["sample"]);
        first.Setup(c => c.Validate(rules)).Throws(new ArgumentException("blocked"));
        var library = new GameRuleLibrary(catalog.Object, new GameRuleLimits(), [first.Object, next.Object]);
        Assert.Equal("blocked", Assert.Throws<ArgumentException>(() => library.Prepare(rules)).Message);
        next.VerifyNoOtherCalls();
        catalog.VerifyNoOtherCalls();
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameRuleLimits(Steps: 0).Checked());
    }
}
