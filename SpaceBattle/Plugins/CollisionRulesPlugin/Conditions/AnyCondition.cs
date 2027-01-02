using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed record AnyCondition() : CollisionCondition("Any", (_, _) => true);
