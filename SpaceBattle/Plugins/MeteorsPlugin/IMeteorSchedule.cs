namespace SpaceBattle.Meteors;

internal interface IMeteorSchedule
{
    long Now { get; }
    long NextAfter(long current);
    MeteorFieldSnapshot Save(long next, long index);
    long ReadNext(MeteorFieldSnapshot snapshot);
}
