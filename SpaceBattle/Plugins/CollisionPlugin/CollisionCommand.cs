namespace SpaceBattle.Lib;

public class CollisionCommand : ICommand
{
    private readonly ICollisionIndex _index;
    private readonly Func<Vector> _offset;
    private readonly ICommand _onCollision;

    public CollisionCommand(CollisionTree tree, Func<Vector> offset, ICommand onCollision)
        : this((ICollisionIndex)tree, offset, onCollision) { }

    public CollisionCommand(ICollisionIndex index, Func<Vector> offset, ICommand onCollision)
    {
        _index = index ?? throw new ArgumentNullException(nameof(index));
        _offset = offset;
        _onCollision = onCollision;
    }

    public void Execute()
    {
        if (_index.Contains(_offset().Coordinates))
        {
            _onCollision.Execute();
        }
    }
}
