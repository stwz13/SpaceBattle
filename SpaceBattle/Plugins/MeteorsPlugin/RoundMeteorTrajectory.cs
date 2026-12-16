using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

public sealed class RoundMeteorTrajectory : IMeteorTrajectory
{
    public int NextX(IGameItem item, int x, int speed, long timestamp) =>
        (int)Math.Clamp((long)x + speed, int.MinValue, int.MaxValue);
}
