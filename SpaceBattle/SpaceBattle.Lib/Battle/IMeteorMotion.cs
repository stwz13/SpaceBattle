namespace SpaceBattle.Lib;

internal interface IMeteorMotion
{
    void Move(IGameItem item, TimeSpan elapsed);
    bool HasExited(IGameItem item);
}
