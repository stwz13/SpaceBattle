using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed record FirstSelector() : CollisionSelector("First", contact => [contact]);
