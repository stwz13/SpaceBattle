using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed class ElapsedMeteorTrajectory(int width) : IMeteorTrajectory
{
    public int NextX(IGameItem item, int x, int speed, long timestamp)
    {
        var spawnX = (int)item.GetProperty(Meteor.SpawnX);
        var age = TimeSpan.FromTicks(timestamp) - TimeSpan.FromTicks((long)item.GetProperty(Meteor.SpawnTicks));
        var seconds = Math.Max(0, age.TotalSeconds);
        var distance = (int)Math.Min(width, Math.Floor(Math.Abs((long)speed) * seconds));
        return spawnX + Math.Sign(speed) * distance;
    }

}
