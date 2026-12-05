namespace SpaceBattle.Lib;

internal readonly record struct CollisionBounds(long MinX, long MinY, long MaxX, long MaxY)
{
    public static CollisionBounds Swept(MovementSegment segment) => new(
        Math.Min(segment.StartX, segment.EndX), Math.Min(segment.StartY, segment.EndY),
        Math.Max(segment.StartX, segment.EndX), Math.Max(segment.StartY, segment.EndY));

    public CollisionBounds Expand((long X, long Y) padding) =>
        new(MinX - padding.X, MinY - padding.Y, MaxX + padding.X, MaxY + padding.Y);

    public bool Overlaps(CollisionBounds other) =>
        MinX <= other.MaxX && MaxX >= other.MinX && MinY <= other.MaxY && MaxY >= other.MinY;
}
