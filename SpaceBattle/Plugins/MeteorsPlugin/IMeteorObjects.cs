using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal interface IMeteorObjects
{
    void Spawn(long timestamp, long index);
    void Remove(IGameItem item);
}
