using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed class MeteorMotion(MeteorRegion region, Action<IGameItem, Vector> writePosition, bool roundBased) : IMeteorMotion
{
    private readonly MeteorRegion _region = region ?? throw new ArgumentNullException(nameof(region));
    private readonly Action<IGameItem, Vector> _writePosition = writePosition ?? throw new ArgumentNullException(nameof(writePosition));

    public IMeteorTrajectory Trajectory { private get; init; } = roundBased ? new RoundMeteorTrajectory() :
        new ElapsedMeteorTrajectory((region ?? throw new ArgumentNullException(nameof(region))).Width);

    public MeteorMotion(MeteorRegion region, Action<IGameItem, Vector> writePosition) : this(region, writePosition, false) { }

    public void Move(IGameItem item, long timestamp)
    {
        var position = (Vector)item.GetProperty(nameof(IMoving.Position));
        var velocity = (Vector)item.GetProperty(nameof(IMoving.Velocity));
        var endX = Math.Clamp(Trajectory.NextX(item, position.Coordinates[0], velocity.Coordinates[0], timestamp),
            _region.LeftX, _region.RightX);
        if (endX == position.Coordinates[0]) return;
        _writePosition(item, new Vector(endX, position.Coordinates[1]));
    }

    public bool HasExited(IGameItem item)
    {
        var x = ((Vector)item.GetProperty(nameof(IMoving.Position))).Coordinates[0];
        var velocity = ((Vector)item.GetProperty(nameof(IMoving.Velocity))).Coordinates[0];
        return velocity > 0 ? x >= _region.RightX : x <= _region.LeftX;
    }
}
