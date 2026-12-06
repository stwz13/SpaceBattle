namespace SpaceBattle.Lib;

public readonly record struct FrameCollisionContact(IGameItem Source, IGameItem Target, decimal Time);

public interface IFrameCollisionDetector
{
    IEnumerable<FrameCollisionContact> FindContacts(WorldCollisionFrame frame,
        Func<IGameItem, bool> isSource, Func<IGameItem, bool> isTarget, Func<IGameItem, IGameItem, bool> canContact);
}
