namespace SpaceBattle.Plugins.BattlePlayback;

public sealed record BattleEvent(string GameId, long Tick, int Sequence, bool Finished);
