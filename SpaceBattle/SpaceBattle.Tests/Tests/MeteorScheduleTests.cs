using System.Text.Json;
using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Meteors;

namespace SpaceBattle.Tests;

public sealed class MeteorScheduleTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Schedule_Roundtrips_The_Next_Slot_And_Index(bool useRounds)
    {
        IMeteorSchedule schedule = useRounds
            ? new RoundMeteorSchedule(Mock.Of<IBattleRounds>(r => r.Number == 4), 2)
            : new ElapsedMeteorSchedule(Mock.Of<IBattleElapsed>(c => c.Elapsed == TimeSpan.FromSeconds(4)), 2);
        var next = schedule.NextAfter(schedule.Now);
        var json = JsonSerializer.Serialize(schedule.Save(next, 7));
        var saved = JsonSerializer.Deserialize<MeteorFieldSnapshot>(json)!;
        Assert.Equal(7, saved.SpawnIndex);
        Assert.Equal(useRounds ? 6L : TimeSpan.FromSeconds(6).Ticks, next);
        Assert.Equal(next, schedule.ReadNext(saved));
        Assert.Equal(next, schedule.ReadNext(saved with { RoundBased = !useRounds }));
        Assert.Throws<FormatException>(() => schedule.ReadNext(new(null, 7, useRounds)));
        Assert.Throws<OverflowException>(() => schedule.NextAfter(long.MaxValue));
    }

    [Fact]
    public void Legacy_Round_Snapshots_Require_A_Whole_Round()
    {
        var schedule = new RoundMeteorSchedule(Mock.Of<IBattleRounds>(), 2);
        var old = JsonSerializer.Deserialize<MeteorFieldSnapshot>(
            """{"NextSpawn":"00:00:06","SpawnIndex":1,"RoundBased":true}""")!;
        Assert.Equal(6, schedule.ReadNext(old));
        Assert.Throws<FormatException>(() => schedule.ReadNext(old with { NextSpawn = TimeSpan.FromTicks(1) }));
        Assert.Throws<FormatException>(() => schedule.ReadNext(old with { NextRound = 7 }));
        Assert.Throws<FormatException>(() => schedule.ReadNext(new(null, 0, true, -1)));
    }

    [Fact]
    public void A_Long_Round_Counter_Does_Not_Convert_To_Elapsed_Time()
    {
        var schedule = new RoundMeteorSchedule(Mock.Of<IBattleRounds>(r => r.Number == 10_000_000_000_000L), 3);
        var snapshot = schedule.Save(schedule.NextAfter(schedule.Now), 0);
        Assert.Null(snapshot.NextSpawn);
        Assert.Equal(10_000_000_000_003L, snapshot.NextRound);
    }
}
