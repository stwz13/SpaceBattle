namespace SpaceBattle.Lib;

internal sealed record SavedMovement(string ItemId, int StartX, int StartY, int EndX, int EndY)
{
    public static SavedMovement From(IGameItem item, MovementSegment path) =>
        new((string)item.GetProperty(SerializationDependencies.IdProperty), path.StartX, path.StartY, path.EndX, path.EndY);
}
