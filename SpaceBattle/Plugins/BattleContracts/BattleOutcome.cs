using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed record BattleOutcome(bool HasStarted, bool IsFinished, string? Winner)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Failed { get; init; }

    internal static BattleOutcome From(BattleProgress progress, bool failed) =>
        new(progress.HasStarted, progress.IsFinished, progress.Winner) { Failed = failed };
}
