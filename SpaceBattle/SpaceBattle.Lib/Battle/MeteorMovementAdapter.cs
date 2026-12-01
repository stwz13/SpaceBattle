namespace SpaceBattle.Lib;

internal sealed class MeteorMovementAdapter(IGameItem item, Vector displacement) : IMoving
{
    private readonly IGameItem _item = item ?? throw new ArgumentNullException(nameof(item));
    public Vector Position
    {
        get => (Vector)_item.GetProperty(nameof(Position));
        set => _item.SetProperty(nameof(Position), value);
    }
    public Vector Velocity { get; } = displacement ?? throw new ArgumentNullException(nameof(displacement));
}
