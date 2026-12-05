namespace SpaceBattle.Lib;

internal readonly record struct CollisionPath(IGameItem Item, MovementSegment Segment)
{
    public bool Moves => Segment.StartX != Segment.EndX || Segment.StartY != Segment.EndY;

    public long MaximumDisplacement => Math.Max(Math.Abs(Segment.DeltaX), Math.Abs(Segment.DeltaY));
}
