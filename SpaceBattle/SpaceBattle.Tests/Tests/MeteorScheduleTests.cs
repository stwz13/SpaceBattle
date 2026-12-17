using System.Text.Json;
using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Meteors;

namespace SpaceBattle.Tests;

public sealed class MeteorScheduleTests
{
    [Fact]
    public void Next_round_and_spawn_index_survive_serialization()
    {
        var schedule = new RoundMeteorSchedule(Mock.Of<IBattleRounds>(r => r.Number == 4), 2);
        var saved = JsonSerializer.Deserialize<MeteorFieldSnapshot>(
            JsonSerializer.Serialize(schedule.Save(schedule.NextAfter(schedule.Now), 7)))!;
        Assert.Equal(7, saved.SpawnIndex);
        Assert.Equal(6, schedule.ReadNext(saved));
        Assert.Throws<FormatException>(() => schedule.ReadNext(new(-1, 0)));
        Assert.Throws<OverflowException>(() => schedule.NextAfter(long.MaxValue));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<MeteorFieldSnapshot>(
            """{"NextSpawn":"00:00:06","SpawnIndex":1}"""));
    }

    [Fact]
    public void A_Long_Round_Counter_Does_Not_Convert_To_Elapsed_Time()
    {
        var schedule = new RoundMeteorSchedule(Mock.Of<IBattleRounds>(r => r.Number == 10_000_000_000_000L), 3);
        var snapshot = schedule.Save(schedule.NextAfter(schedule.Now), 0);
        Assert.Equal(10_000_000_000_003L, snapshot.NextRound);
    }
}
