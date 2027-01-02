using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed record BothSelector() : CollisionSelector("Both", contact => [contact, contact.Reverse()]);
