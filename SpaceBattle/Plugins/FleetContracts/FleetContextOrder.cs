namespace SpaceBattle.Lib;

public sealed class FleetContextOrder(string action, string actorRole, IEnumerable<string> otherRoles)
    : GameContextOrder(action, actorRole, otherRoles);
