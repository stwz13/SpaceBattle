namespace SpaceBattle.Lib;

public readonly record struct MovementSegment
{
    public MovementSegment(Vector start, Vector end)
    {
        RequireTwoDimensions(start);
        RequireTwoDimensions(end);

        StartX = start.Coordinates[0];
        StartY = start.Coordinates[1];
        EndX = end.Coordinates[0];
        EndY = end.Coordinates[1];
    }

    private MovementSegment(int startX, int startY, int endX, int endY)
    {
        StartX = startX;
        StartY = startY;
        EndX = endX;
        EndY = endY;
    }

    internal MovementSegment WithEnd(Vector end)
    {
        RequireTwoDimensions(end);
        return new MovementSegment(StartX, StartY, end.Coordinates[0], end.Coordinates[1]);
    }

    internal MovementSegment AtEnd() => new(EndX, EndY, EndX, EndY);

    private static void RequireTwoDimensions(Vector position)
    {
        ArgumentNullException.ThrowIfNull(position);
        if (position.Dim != 2)
            throw new ArgumentException("A movement segment requires two-dimensional positions.");
    }

    public int StartX { get; }
    public int StartY { get; }
    public int EndX { get; }
    public int EndY { get; }

    public long DeltaX => (long)EndX - StartX;
    public long DeltaY => (long)EndY - StartY;
}
