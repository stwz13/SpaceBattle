using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed record BattleModuleContext(IBattleContext Battle,
    IReadOnlyDictionary<string, JsonElement> Parameters, Action<IGameItem, Vector, Vector> RecordMovement);
