namespace SpaceBattle.Lib;

public class CollisionCommand : ICommand
{
    private readonly ICollisionIndex _index;
    private readonly Func<ICollisionIndex, bool> _matches;
    private readonly ICommand _onCollision;

    public CollisionCommand(CollisionTree tree, Func<Vector> offset, ICommand onCollision)
        : this((ICollisionIndex)tree, offset, onCollision) { }

    public CollisionCommand(ICollisionIndex index, Func<Vector> offset, ICommand onCollision)
        : this(index, table => table.Contains(offset().Coordinates), onCollision) { }

    internal CollisionCommand(ICollisionIndex index, IGameItem first, IGameItem second, ICommand onCollision)
        : this(index, table => CollisionOffset.Matches(table, first, second), onCollision) { }

    private CollisionCommand(ICollisionIndex index, Func<ICollisionIndex, bool> matches, ICommand onCollision)
    {
        _index = index ?? throw new ArgumentNullException(nameof(index));
        _matches = matches;
        _onCollision = onCollision;
    }

    public void Execute()
    {
        if (_matches(_index))
        {
            _onCollision.Execute();
        }
    }
}
