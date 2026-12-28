namespace SpaceBattle.Lib;

public static class CollisionOffset
{
    public const string PositionProperty = "Position";
    public const string VelocityProperty = "Velocity";

    public static Vector Between(IGameItem first, IGameItem second) =>
        new Vector(RelativeCoordinates(first, second).Select(value => checked((int)value)).ToArray());

    internal static bool Matches(ICollisionIndex index, IGameItem first, IGameItem second)
    {
        var coordinates = RelativeCoordinates(first, second).ToArray();
        return coordinates.All(value => value is >= int.MinValue and <= int.MaxValue)
            && index.Contains(coordinates.Select(value => (int)value));
    }

    private static IEnumerable<long> RelativeCoordinates(IGameItem first, IGameItem second) =>
        Difference(first, second, PositionProperty).Concat(Difference(first, second, VelocityProperty));

    internal static Vector Between(MovementSegment first, MovementSegment second) => new Vector(
        checked(second.StartX - first.StartX),
        checked(second.StartY - first.StartY),
        checked((int)(second.DeltaX - first.DeltaX)),
        checked((int)(second.DeltaY - first.DeltaY)));

    private static IEnumerable<long> Difference(IGameItem first, IGameItem second, string property) =>
        ((Vector)second.GetProperty(property)).Coordinates
            .Zip(((Vector)first.GetProperty(property)).Coordinates, (b, a) => (long)b - a);
}
