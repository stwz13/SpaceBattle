namespace SpaceBattle.Lib;

internal interface IMeteorObjects
{
    void Spawn(TimeSpan elapsed, long index);
    void Remove(IGameItem item);
}
