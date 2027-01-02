using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed record DifferentOwnersCondition() : CollisionCondition("DifferentOwners", (first, second) =>
    !Equals(BattleItemProperties.Read(first, "Owner"), BattleItemProperties.Read(second, "Owner")));
