using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal interface IMeteorObjects
{
    void Spawn(TimeSpan elapsed, long index);
    void Remove(IGameItem item);
}
