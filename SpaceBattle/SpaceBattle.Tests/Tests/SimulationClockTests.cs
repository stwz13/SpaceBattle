using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class SimulationClockTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("null")]
    [InlineData("1.5")]
    [InlineData("2147483648")]
    [InlineData("\"2\"")]
    public void Invalid_Round_Size_Is_Rejected(string json) =>
        Assert.Throws<ArgumentException>(() => SimulationRule.Definition.Validate(JsonSerializer.Deserialize<JsonElement>(json)));

    [Fact]
    public void Waiting_Pausing_And_Restoring_Do_Not_Open_Another_Turn()
    {
        var clock = new BattleRounds(true, 3);
        clock.Begin(true);
        Assert.False(clock.IsOpen);
        Assert.Equal((0L, 0L, 0), (clock.Number, clock.Tick, clock.TickInRound));
        clock.Release();
        clock.Begin(true);
        clock.Begin(false);
        Assert.False(clock.IsOpen);
        Assert.Equal((1L, 1L, 1), (clock.Number, clock.Tick, clock.TickInRound));
        var restored = new BattleRounds(true, 3);
        BattleRoundSnapshot.Restore(restored, JsonNode.Parse(BattleRoundSnapshot.Save(clock).ToJsonString())!);
        restored.Release();
        restored.Begin(true);
        Assert.Equal((1L, 2L, 2), (restored.Number, restored.Tick, restored.TickInRound));
        restored.Begin(true);
        Assert.True(restored.AtBoundary);
        restored.Begin(true);
        Assert.False(restored.IsOpen);
        Assert.Equal(3, restored.Tick);
        restored.Release();
        restored.Begin(true);
        Assert.Equal((2L, 4L, 1), (restored.Number, restored.Tick, restored.TickInRound));
    }

    [Fact]
    public void One_Tick_Rounds_Require_Structured_Snapshots()
    {
        var clock = new BattleRounds(false, 1);
        Assert.Throws<FormatException>(() => BattleRoundSnapshot.Restore(clock, JsonNode.Parse("17")!));
        clock.Restore(17);
        clock.Begin(true);
        Assert.Equal(18, BattleRoundSnapshot.Save(clock)["tick"]!.GetValue<long>());
        Assert.Equal(18, clock.Number);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Restore(-1));
        Assert.Equal(18, clock.Tick);
    }

    [Theory]
    [InlineData("4")]
    [InlineData("{}")]
    [InlineData("{\"ticksPerRound\":false}")]
    [InlineData("{\"ticksPerRound\":3,\"tick\":2}")]
    [InlineData("{\"ticksPerRound\":2}")]
    [InlineData("{\"ticksPerRound\":2,\"tick\":1.5}")]
    public void Bad_Snapshot_Leaves_The_Clock_Intact(string json)
    {
        var clock = new BattleRounds(false, 2);
        clock.Begin(true);
        Assert.Throws<FormatException>(() => BattleRoundSnapshot.Restore(clock, JsonNode.Parse(json)!));
        Assert.Equal(1, clock.Tick);
    }
}
