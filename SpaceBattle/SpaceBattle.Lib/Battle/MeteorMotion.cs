namespace SpaceBattle.Lib;

internal sealed class MeteorMotion(MeteorRegion region, Action<IGameItem, Vector, Vector> record) : IMeteorMotion
{
    private readonly MeteorRegion _region = region ?? throw new ArgumentNullException(nameof(region));
    private readonly Action<IGameItem, Vector, Vector> _record = record ?? throw new ArgumentNullException(nameof(record));

    public void Move(IGameItem item, TimeSpan elapsed)
    {
        var position = (Vector)item.GetProperty(nameof(IMoving.Position));
        var velocity = (Vector)item.GetProperty(nameof(IMoving.Velocity));
        var spawnX = (int)item.GetProperty(Meteor.SpawnX);
        var age = elapsed - TimeSpan.FromTicks((long)item.GetProperty(Meteor.SpawnTicks));
        var seconds = Math.Max(0, age.TotalSeconds);
        var distance = (int)Math.Min(_region.Width, Math.Floor(Math.Abs(velocity.Coordinates[0]) * seconds));
        var endX = spawnX + Math.Sign(velocity.Coordinates[0]) * distance;
        if (endX == position.Coordinates[0]) return;
        var moving = new MeteorMovementAdapter(item, new Vector(endX - position.Coordinates[0], 0));
        new MoveCommand(moving).Execute();
        _record(item, position, moving.Position);
    }

    public bool HasExited(IGameItem item)
    {
        var x = ((Vector)item.GetProperty(nameof(IMoving.Position))).Coordinates[0];
        var velocity = ((Vector)item.GetProperty(nameof(IMoving.Velocity))).Coordinates[0];
        return velocity > 0 ? x >= _region.RightX : x <= _region.LeftX;
    }
}
