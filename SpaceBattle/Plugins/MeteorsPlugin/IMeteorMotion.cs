using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal interface IMeteorMotion
{
    void Move(IGameItem item, long timestamp);
    bool HasExited(IGameItem item);
}
