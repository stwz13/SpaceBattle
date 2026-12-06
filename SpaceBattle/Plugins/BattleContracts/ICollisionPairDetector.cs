namespace SpaceBattle.Lib;

public interface ICollisionPairDetector
{
    decimal? FirstContact(IGameItem first, MovementSegment firstPath, IGameItem second, MovementSegment secondPath);
}
