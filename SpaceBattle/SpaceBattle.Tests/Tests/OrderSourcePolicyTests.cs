using System.Text.Json;
using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class OrderSourcePolicyTests
{
    private static IRegisteredOrderSource Source(string name) =>
        Mock.Of<IRegisteredOrderSource>(source => source.Name == name);

    [Fact]
    public void Named_sources_reject_collisions_and_missing_factories()
    {
        var policy = new DuelRosterPolicy();
        foreach (var reserved in new[] { "human", "bot", " " })
            Assert.Throws<ArgumentException>(() => new ProgramSourcesRule(false, policy, [Source(reserved)]));
        Assert.Throws<ArgumentException>(() => new ProgramSourcesRule(false, policy, [Source("ai"), Source("ai")]));
        var rule = new ProgramSourcesRule(false, policy, []);
        Assert.Empty(rule.External(null));
        Assert.Empty(rule.External(new GameActionRules(new Dictionary<string, string[]>())));
        Assert.Throws<ArgumentException>(() => rule.Validate(JsonSerializer.SerializeToElement(new { a = "ai", b = "bot" })));
    }

    [Fact]
    public void External_players_use_their_provider_and_do_not_require_uploaded_programs()
    {
        string[] players = ["a", "b", "c"];
        var source = Source("replay");
        var policy = new Mock<IAutomaticRosterPolicy>();
        var rule = new ProgramSourcesRule(true, policy.Object, [source]);
        var assignments = JsonSerializer.SerializeToElement(new { a = "replay", b = "bot", c = "replay" });
        rule.ValidateRoster(assignments, players);
        var rules = new GameActionRules(new Dictionary<string, string[]>(),
            new Dictionary<string, JsonElement> { [ProgramSourcesRule.Parameter] = assignments });
        var fallback = Mock.Of<IOrderSource>();
        var orders = new RoundOrderSources(new HumanRoundOrders([]), fallback, rule.External(rules));
        Assert.Same(source, orders.For(new PlayerIdentity("a", "g", false)));
        Assert.Same(fallback, orders.For(new PlayerIdentity("b", "g", false)));
        Assert.False(orders.RequiresUpload("c"));
        Assert.True(orders.RequiresUpload("b"));
        Assert.Equal("b", Assert.Single(ProgramSourcesRule.Uploads(rules, players)));
        Assert.Equal(players, ProgramSourcesRule.Uploads(null, players));
        new AutomaticProgramBattleRule(Mock.Of<IPlayerProgramStore>(), policy.Object).ValidateRoster(default, players);
        policy.Verify(value => value.Validate(It.IsAny<IReadOnlyCollection<string>>()), Times.AtLeast(2));
        Assert.Throws<ArgumentException>(() => new DuelRosterPolicy().Validate(players));
    }
}
