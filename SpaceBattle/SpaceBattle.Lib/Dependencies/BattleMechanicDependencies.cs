namespace SpaceBattle.Lib;

public static class BattleMechanicDependencies
{
    public const string BeforeMovement = "Battle.BeforeMovement";
    public const string CollisionFrame = "Battle.CollisionFrame";
    public const string AfterCollisions = "Battle.AfterCollisions";
    public const string ResolveDraw = "Battle.ResolveDraw";
    public static GamePluginMacro BeforeMovementMacro { get; } = new(BeforeMovement, typeof(IReadOnlyCollection<IGameItem>));
    public static GamePluginMacro CollisionFrameMacro { get; } = new(CollisionFrame, typeof(WorldCollisionFrame));
    public static GamePluginMacro AfterCollisionsMacro { get; } = new(AfterCollisions, typeof(IReadOnlyCollection<IGameItem>));
    public static GamePluginMacro ResolveDrawMacro { get; } = new(ResolveDraw);
    public static GamePluginService<IBattleElapsed> Clock { get; } = new("World.State.BattleClock");
    public const string Draw = "World.Battle.Draw";
    public const string ProjectileLifecycle = "World.State.ProjectileLifecycle";
    public const string Ships = "World.State.ShipClassifier";
    public const string CollisionDetector = "World.State.ProjectileCollisionDetector";
}
