using System.Text.Json.Nodes;
using SpaceBattle.Lib;
namespace SpaceBattle.Plugins.BattlePlayback;

public sealed class BattleEventCursor(string gameId, ISimulationClock clock, Func<BattleOutcome?> outcome,
    BattleEventStream stream) : ICommittedTickListener
{
    private long _tick = -1;
    private bool _finished;

    public void OnCommittedTick()
    {
        var tick = clock.Tick;
        var finished = outcome()?.IsFinished == true;
        if (_finished || tick == _tick && !finished) return;
        if (tick != _tick) stream.Publish(new BattleEvent(gameId, tick, 0, false));
        _tick = tick;
        _finished = finished;
        if (finished) stream.Publish(new BattleEvent(gameId, tick, 1, true));
    }

    public JsonObject Save() => new() { ["tick"] = _tick, ["finished"] = _finished };

    public void Restore(JsonNode node)
    {
        if (node is not JsonObject saved || saved["tick"] is not JsonValue counter ||
            !counter.TryGetValue<long>(out var tick) || tick < -1 ||
            saved["finished"] is not JsonValue status || !status.TryGetValue<bool>(out var finished))
            throw new FormatException("Invalid event cursor.");
        _tick = tick;
        _finished = finished;
    }
}
