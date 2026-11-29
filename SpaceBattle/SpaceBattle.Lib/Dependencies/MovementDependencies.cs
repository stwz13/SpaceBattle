namespace SpaceBattle.Lib;

public static class MovementDependencies
{
    public const string CreateOperation = "Movement.CreateOperation";
    internal const string OperationControl = "Movement.OperationControl";

    public static Dependency ComputedVelocity { get; } = new Dependency(
        typeof(IMoving),
        nameof(IMoving.Velocity),
        ComputedVelocityDependencies.Velocity);
}
