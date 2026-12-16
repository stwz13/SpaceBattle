using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

public interface IMeteorTrajectory
{
    int NextX(IGameItem item, int x, int speed, long timestamp);
}
