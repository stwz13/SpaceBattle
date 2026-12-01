namespace SpaceBattle.Lib;

internal sealed record BattleTimingSnapshot(TimeSpan Elapsed, IReadOnlyDictionary<string, TimeSpan> LaunchedAt);
