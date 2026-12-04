using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal interface IMeteorMotion
{
    void Move(IGameItem item, TimeSpan elapsed);
    bool HasExited(IGameItem item);
}
