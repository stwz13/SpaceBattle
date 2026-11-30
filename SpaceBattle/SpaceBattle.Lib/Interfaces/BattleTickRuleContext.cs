namespace SpaceBattle.Lib;

public sealed record BattleTickRuleContext(IGameItemStorage Storage, WorldMovementSegments Segments,
    IBattleShipClassifier Ships, IProjectileCollisionDetector CollisionDetector);
