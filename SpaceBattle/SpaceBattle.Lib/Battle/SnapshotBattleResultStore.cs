using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class SnapshotBattleResultStore(ISnapshotStore records) : IBattleResultStore
{
    private readonly ISnapshotStore _records = records ?? throw new ArgumentNullException(nameof(records));

    public BattleOutcome? Find(string gameId)
    {
        try
        {
            return JsonSerializer.Deserialize<BattleOutcome>(_records.Load(gameId))
                ?? throw new FormatException("Invalid archived battle result.");
        }
        catch (KeyNotFoundException) { return null; }
    }

    public void Save(string gameId, BattleOutcome result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameId);
        ArgumentNullException.ThrowIfNull(result);
        if (!result.IsFinished) throw new ArgumentException("Only finished battles can be archived.", nameof(result));
        _records.Save(gameId, JsonSerializer.Serialize(result));
    }
}
