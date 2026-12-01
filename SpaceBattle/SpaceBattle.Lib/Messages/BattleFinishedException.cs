using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class BattleFinishedException() : InvalidOperationException("The battle has already finished.");
