using System.Text.Json;
using SpaceBattle.Contracts;
using SpaceBattle.Modules;

namespace SpaceBattle.PluginTests;

public sealed class ScheduleTests
{
    private readonly IMatchSchedules _schedules = new MatchSchedules();

    [Fact]
    public void Turns_only_advance_after_a_successful_move()
    {
        var game = _schedules.Schedule(new Rules(), _schedules.Turns);
        Assert.Throws<ArgumentException>(() => game.Create(["a", "a"]));
        var state = game.Create(["a", "b"]);
        Assert.Throws<UnauthorizedAccessException>(() => game.Apply(state, "c", "ok"));
        Assert.Throws<InvalidOperationException>(() => game.Apply(state, "b", "ok"));
        Assert.Throws<ArgumentException>(() => game.Apply(state, "a", "bad"));
        Assert.Equal(0, state.Step.Number);
        game.Apply(state, "a", "ok");
        var restored = JsonSerializer.Deserialize<ScheduledState<List<string>>>(JsonSerializer.Serialize(state))!;
        Assert.Throws<InvalidOperationException>(() => game.Apply(restored, "a", "ok"));
        game.Apply(restored, "b", "ok");
        Assert.Equal("ab", game.View(restored, "a"));
        Assert.Equal("done", game.Result(restored));
    }

    [Fact]
    public void Round_keeps_submissions_across_restore()
    {
        var game = _schedules.Schedule(new Rules(), _schedules.Rounds);
        var state = game.Create(["a", "b"]);
        game.Apply(state, "b", "ok");
        state = JsonSerializer.Deserialize<ScheduledState<List<string>>>(JsonSerializer.Serialize(state))!;
        Assert.Throws<InvalidOperationException>(() => game.Apply(state, "b", "ok"));
        game.Apply(state, "a", "ok");
        Assert.Equal(1, state.Step.Number);
        Assert.Empty(state.Step.Submitted);
    }

    [Fact]
    public void Ordered_events_use_logical_time_then_sequence()
    {
        var policy = _schedules.Events<(long Time, long Seq)>(e => e.Time, e => e.Seq);
        var step = policy.Next(new(0, -1, []), ["a"], "a", (0, 0));
        Assert.Throws<InvalidOperationException>(() => policy.Next(step, ["a"], "a", (0, 0)));
        Assert.Throws<InvalidOperationException>(() => policy.Next(step, ["a"], "a", (-1, 2)));
        Assert.Equal(1, policy.Next(step, ["a"], "a", (0, 1)).Sequence);
    }

    private sealed class Rules : IMatchRules<List<string>, string, string, string>
    {
        public List<string> Create(IReadOnlyList<string> players) => [];
        public void Apply(List<string> state, string player, string move)
        {
            if (move == "bad") throw new ArgumentException();
            state.Add(player);
        }
        public string View(List<string> state, string player) => string.Concat(state);
        public string? Result(List<string> state) => state.Count == 2 ? "done" : null;
    }
}
