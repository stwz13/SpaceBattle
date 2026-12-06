using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class GeneratedContactTree(CollisionBounds bounds, GeneratedContactTree? left, GeneratedContactTree? right)
{
    public CollisionBounds Bounds { get; } = bounds;

    public static GeneratedContactTree Read(JsonElement node, int depth = 0)
    {
        if (depth > 10 || node.ValueKind != JsonValueKind.Array || node.GetArrayLength() is not (4 or 6))
            throw new FormatException("Invalid generated collision tree node.");
        var bounds = new CollisionBounds(node[0].GetInt32(), node[1].GetInt32(), node[2].GetInt32(), node[3].GetInt32());
        if (bounds.MinX > bounds.MaxX || bounds.MinY > bounds.MaxY)
            throw new FormatException("Invalid generated collision tree bounds.");
        return node.GetArrayLength() == 4 ? new(bounds, null, null)
            : new(bounds, Read(node[4], depth + 1), Read(node[5], depth + 1));
    }

    public decimal? FirstContact(RelativeSegment segment, decimal start = 0, decimal end = 1)
    {
        if (!Clip(segment.X, segment.DeltaX, Bounds.MinX, Bounds.MaxX, ref start, ref end) ||
            !Clip(segment.Y, segment.DeltaY, Bounds.MinY, Bounds.MaxY, ref start, ref end))
            return null;

        if (left is null) return start;
        var first = left.FirstContact(segment, start, end);
        return right!.FirstContact(segment, start, first ?? end) ?? first;
    }

    private static bool Clip(long position, long delta, long min, long max, ref decimal start, ref decimal end)
    {
        if (delta == 0) return position >= min && position <= max;
        var entry = (decimal)(min - position) / delta;
        var exit = (decimal)(max - position) / delta;
        start = Math.Max(start, Math.Min(entry, exit));
        end = Math.Min(end, Math.Max(entry, exit));
        return start <= end;
    }

    internal readonly record struct RelativeSegment(long X, long Y, long DeltaX, long DeltaY)
    {
        public static RelativeSegment Between(MovementSegment first, MovementSegment second) => new(
            2L * ((long)second.StartX - first.StartX), 2L * ((long)second.StartY - first.StartY),
            2L * (second.DeltaX - first.DeltaX), 2L * (second.DeltaY - first.DeltaY));
    }
}
