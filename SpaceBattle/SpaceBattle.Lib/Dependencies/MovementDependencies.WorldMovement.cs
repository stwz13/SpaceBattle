namespace SpaceBattle.Lib;

public static partial class MovementDependencies
{
    public const string Start = "Movement.Start";
    public const string Stop = "Movement.Stop";
    public const string Advance = "World.AdvanceMovement";
    public static GamePluginService<IMovementBatch> Batch { get; } = new("Movement.Batch");
}
