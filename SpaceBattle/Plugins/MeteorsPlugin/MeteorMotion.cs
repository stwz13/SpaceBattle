using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed class MeteorMotion(MeteorRegion region, Action<IGameItem, Vector> writePosition, bool roundBased) : IMeteorMotion
{
    private readonly MeteorRegion _region = region ?? throw new ArgumentNullException(nameof(region));
    private readonly Action<IGameItem, Vector> _writePosition = writePosition ?? throw new ArgumentNullException(nameof(writePosition));

    public MeteorMotion(MeteorRegion region, Action<IGameItem, Vector> writePosition) : this(region, writePosition, false) { }

    public void Move(IGameItem item, long timestamp)
    {
        var position = (Vector)item.GetProperty(nameof(IMoving.Position));
        var velocity = (Vector)item.GetProperty(nameof(IMoving.Velocity));
        var endX = roundBased ? (int)Math.Clamp((long)position.Coordinates[0] + velocity.Coordinates[0], _region.LeftX, _region.RightX)
            : PositionAtElapsedTime(item, velocity, timestamp);
        if (endX == position.Coordinates[0]) return;
        _writePosition(item, new Vector(endX, position.Coordinates[1]));
    }

    private int PositionAtElapsedTime(IGameItem item, Vector velocity, long timestamp)
    {
        var spawnX = (int)item.GetProperty(Meteor.SpawnX);
        var age = TimeSpan.FromTicks(timestamp) - TimeSpan.FromTicks((long)item.GetProperty(Meteor.SpawnTicks));
        var seconds = Math.Max(0, age.TotalSeconds);
        var distance = (int)Math.Min(_region.Width, Math.Floor(Math.Abs(velocity.Coordinates[0]) * seconds));
        return spawnX + Math.Sign(velocity.Coordinates[0]) * distance;
    }

    public bool HasExited(IGameItem item)
    {
        var x = ((Vector)item.GetProperty(nameof(IMoving.Position))).Coordinates[0];
        var velocity = ((Vector)item.GetProperty(nameof(IMoving.Velocity))).Coordinates[0];
        return velocity > 0 ? x >= _region.RightX : x <= _region.LeftX;
    }
}
