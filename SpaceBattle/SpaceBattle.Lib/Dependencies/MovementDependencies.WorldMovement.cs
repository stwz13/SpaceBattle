namespace SpaceBattle.Lib;

public static partial class MovementDependencies
{
    public const string Start = "Movement.Start";
    public const string Stop = "Movement.Stop";
    public const string StartCommand = "World.Movement.Start";
    public const string StopCommand = "World.Movement.Stop";
    public const string Advance = "World.AdvanceMovement";
    public const string WritePosition = "World.Movement.WritePosition";
    public const string RecordPath = "World.Movement.RecordPath";
    public static GamePluginService<Func<IGameItem, bool>> HasPendingPath { get; } = new("World.State.HasPendingPath");
}
