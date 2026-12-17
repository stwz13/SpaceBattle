namespace SpaceBattle.Lib;

public interface ICollisionIndex
{
    bool Contains(IEnumerable<int> path);
}
