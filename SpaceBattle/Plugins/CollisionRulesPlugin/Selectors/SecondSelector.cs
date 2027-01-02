using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed record SecondSelector() : CollisionSelector("Second", contact => [contact.Reverse()]);
